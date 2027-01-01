"""Check the private Windows COM:ON configuration. No environment, DNS or network access.

This only understands the two single-environment TOML layouts supplied here.
Do not pass credentials. All diagnostic text is static, even for malformed input.
"""
import json
from pathlib import Path
import re
import sys
import tomllib


# Public voiceRevision(), also pinned in BossTalkConfig. Check against the actual
# generator in the test so an actor/profile change cannot silently diverge.
REVISION = 'c4239eb2502dc1a1b622782d8ca1fc7a53cdf5878701e351ac4b7313251609fc'
RESERVES = {'gemini-2.5-flash-lite': 3000, 'gemini-3.1-flash-lite': 3000, 'gemini-3.5-flash-lite': 4000}
FLAGS = ('BOSS_ENABLED', 'BOSS_CREDITS_ONLY', 'BOSS_TALK_ENABLED', 'BOSS_TTS_ENABLED',
         'OVERAGE_DISABLED', 'LIVE_ENABLED')
LIMITS = {'BOSS_DAILY_CALLS': 10000, 'BOSS_MONTHLY_CALLS': 100000,
          'BOSS_MONTHLY_MICRO_USD': 10000000, 'MONTHLY_CHARACTERS': 1000000}
PUBLIC = {'ALLOWED_BUILDS', 'ALLOWED_ORIGINS', 'ALLOWED_PLATFORMS', 'BOSS_ENGLISH_ONLY',
          'BOSS_MODEL', 'BOSS_PROOF_BUILD', 'BOSS_TALK_BUILDS', *FLAGS, *LIMITS}
RESERVED = ('invalid', 'example', 'test', 'local', 'localhost', 'internal', 'home.arpa',
            'example.com', 'example.org', 'example.net')
HOST = r'(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}'


def read(path, limit):
    file = Path(path)
    if not file.is_file():
        raise ValueError
    with file.open('rb') as stream:
        data = stream.read(limit + 1)
    if len(data) > limit:
        raise ValueError
    return data.decode('utf-8')


def profile(path):
    # Match config.mjs and Unity's strict wire text, including key order.
    text = read(path, 1024).rstrip('\r\n')
    match = re.fullmatch(r'\{"endpoint":"https://(' + HOST +
                         r')/v1/boss","build":"([A-Za-z0-9_.-]{1,48})","revision":"' + REVISION + r'"\}', text)
    if not match:
        raise ValueError
    host, build = match.groups()
    if len(host) > 253 or any(host == s or host.endswith('.' + s) for s in RESERVED):
        raise ValueError
    return build


def table(d, key):
    value = d.get(key)
    return value if isinstance(value, dict) else {}


def binding(config, group, key, name):
    fields = config.get(group)
    if isinstance(fields, list):
        matches = [x for x in fields if isinstance(x, dict) and x.get(key) == name]
        if len(matches) == 1:
            return matches[0]
    return {}


def items(value):
    return [s.strip() for s in value.split(',')] if isinstance(value, str) else []


def number(raw, limit):
    if isinstance(raw, str) and re.fullmatch(r'[1-9][0-9]{0,7}', raw) and int(raw) <= limit:
        return int(raw)
    return 0


def inspect(game, voice, build, proof):
    problems = []

    def check(ok, reason):
        if not ok:
            problems.append(reason)

    env = table(game, 'vars')
    for cfg, label in ((game, 'game'), (voice, 'voice')):
        check(cfg.get('workers_dev') is False and cfg.get('preview_urls') is False,
              label + '.public-preview')
        check('env' not in cfg and 'triggers' not in cfg, label + '.unsupported-layout')
        check(not any(k.upper().endswith(('_KEY', '_TOKEN', '_SECRET')) for k in cfg), label + '.unexpected-field')
        check('vars' not in cfg or isinstance(cfg['vars'], dict), label + '.vars')
    check(not set(env).difference(PUBLIC) and not table(voice, 'vars'), 'remove-unexpected-vars')
    check('route' not in voice and 'routes' not in voice, 'voice.binding-only')
    check(game.get('main') == 'src/index.mjs' and voice.get('main') == 'server.mjs', 'entrypoint')
    name = voice.get('name')
    service = binding(game, 'services', 'binding', 'CARTESIA_TTS')
    check(isinstance(name, str) and name and game.get('name') and name != game['name']
          and service == {'binding': 'CARTESIA_TTS', 'service': name}, 'CARTESIA_TTS')
    kv = binding(game, 'kv_namespaces', 'binding', 'VOICE_KV')
    check(isinstance(kv.get('id'), str) and re.fullmatch('[a-fA-F0-9]{32}', kv['id']), 'VOICE_KV')
    ledger = binding(table(game, 'durable_objects'), 'bindings', 'name', 'VOICE_LIMIT')
    check(ledger == {'name': 'VOICE_LIMIT', 'class_name': 'VoiceLimit'}, 'VOICE_LIMIT')
    rate = binding(voice, 'ratelimits', 'name', 'TTS_LIMIT')
    simple = table(rate, 'simple')
    check(isinstance(rate.get('namespace_id'), str) and re.fullmatch('[1-9][0-9]*', rate['namespace_id'])
          and simple.get('period') in (10, 60)
          and type(simple.get('limit')) is int and simple['limit'] > 0, 'TTS_LIMIT')
    check(env.get('BOSS_ENGLISH_ONLY') == '1', 'BOSS_ENGLISH_ONLY')
    check('windows' in items(env.get('ALLOWED_PLATFORMS')), 'windows')
    if build:
        for key in ('ALLOWED_BUILDS', 'BOSS_TALK_BUILDS'):
            check(build in items(env.get(key)), key)
    check(env.get('BOSS_PROOF_BUILD', '') == (build if proof else ''), 'BOSS_PROOF_BUILD')
    for key in FLAGS:
        check(env.get(key) == '1', key)
    model = env.get('BOSS_MODEL')
    reserve = RESERVES.get(model) if isinstance(model, str) else None
    check(reserve, 'BOSS_MODEL')
    caps = {key: number(env.get(key), bound) for key, bound in LIMITS.items()}
    for key, value in caps.items():
        check(value, key)
    # A positive budget below one reservation still denies the very first turn.
    if reserve and caps['BOSS_MONTHLY_MICRO_USD']:
        check(caps['BOSS_MONTHLY_MICRO_USD'] >= reserve, 'one-turn-reservation')
    # spokenReply permits up to 60 plain English characters. A lower cap may
    # work for a short response but cannot cover every permitted first reply.
    if caps['MONTHLY_CHARACTERS']:
        check(caps['MONTHLY_CHARACTERS'] >= 60, 'one-full-reply')
    return problems


def main(args):
    if len(args) not in (3, 4) or (len(args) == 4 and args[3] != '--proof'):
        print('Use Python 3.11+ check_connection.py GAME.toml ENGLISH.toml BossTalk.json [--proof]',
              file=sys.stderr)
        return 2
    problems = []
    try:
        build = profile(args[2])
    except (OSError, ValueError):
        build = None
        problems.append('BossTalk.json')
    try:
        game, voice = (tomllib.loads(read(p, 65536)) for p in args[:2])
        problems.extend(inspect(game, voice, build, len(args) == 4))
    except (OSError, ValueError, OverflowError, RecursionError):
        problems.append('unreadable-worker-config')
    print(json.dumps(dict(status='BLOCKED' if problems else 'CONFIG_ONLY', checks=problems,
                          proofMode=len(args) == 4, networkCalls=0, providerVerified=False)))
    return 1 if problems else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
