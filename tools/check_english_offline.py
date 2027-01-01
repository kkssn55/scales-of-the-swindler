"""Match an offline COM:ON run to the local, reviewed English recording set.

Assesses starts and game events, not speaker identity, audibility or network
isolation. Use the desktop player from the title to a paid ending. Run with
-rs-observe -rs-boss-log -rs-voice-log. Do not submit the diagnostic files.
"""
import argparse
from collections import Counter
import json
from pathlib import Path
import subprocess

from check_comon_review import need
from check_english_opening import trace
from check_voice_play import verify
from voice import SPEAKERS, catalog

TOOL = Path(__file__).resolve().parent / 'voice-worker/english/pack-boss.mjs'
DEALS = list(range(1, 21))


def recordings(folder, selection):
    # Reuse the same format, script, cast, size and SHA-256 checks as the
    # hand-off utility. Only read metadata from a successfully verified tree.
    path = folder / 'EnglishBoss/manifest.json'
    need(not folder.is_symlink() and path.is_file() and not path.is_symlink() and path.stat().st_size <= 32768,
         'Expected the folder containing EnglishOpening and EnglishBoss')
    before = path.read_bytes()
    out = subprocess.run(['node', str(TOOL), '--check', str(folder.resolve())] +
                         (['--selection'] if selection else []),
                         stdin=subprocess.DEVNULL, capture_output=True, timeout=120, check=False)
    need(out.returncode == 0 and before == path.read_bytes(),
         'Invalid or incomplete English pack. Run pack-boss.mjs --check with Node 24.')
    return {t['id']: t['samples'] for t in json.loads(before)['entries']}


def audit(lines, entries, selection=False):
    opening = trace(lines)
    need(opening['installedTakes'] == len(entries) and
         f'VOICE|english-index|{len(entries)}|navi-approved' in lines,
         'Run and recording manifest do not describe the same English pack')
    need(not any(s.startswith(('QA_ERROR', 'VOICE|live|')) or
                 (s.startswith('TALK|') and s.split('|')[3] in ('sent', 'accepted', 'audio-start'))
                 for s in lines), 'Use a separate offline run with live dialogue switched off')
    summary, table = verify(lines, sweep=not selection)
    need(summary['intro_count'] == 20 and summary['endings'] == ['Paid'] and
         summary['outcomes'] == dict.fromkeys(DEALS, 'Success'), 'Need twenty successes and the paid ending')
    receipts = [s.split('|') for s in lines if s.startswith('TALK-RECEIPT|')]
    need([r[2:7] for r in receipts] == [[str(d), 'Success', 'none', '0', 'none'] for d in DEALS],
         'Expected one unmodified, committed receipt per deal, in order')

    cues = {c['line_id']: c for c in catalog()}
    coverage = Counter()
    silent = Counter()
    spoken = set()
    for deal, cue, _, play, screen, _, _, samples, _ in table[1:]:
        row = cues[cue]
        category = row['category']
        if not play:
            if cue in entries:
                silent[category] += 1
            continue
        need(entries.get(cue) == int(samples), 'Playback is absent from the selected pack or has a different length')
        expected = {'intro': 'DealIntro', 'ending': 'ActSettlement',
                    'inspect': 'Countdown', 'bark': 'Countdown'}
        need(category not in expected or screen == expected[category], 'Playback in the wrong game phase')
        need(row['speaker'] == SPEAKERS[(int(deal)-1)//4], 'Wrong boss for this act')
        coverage[category] += 1
        spoken.add((deal, cue))

    # An interrupted verdict can be recalled with a fresh serial. Count by
    # deal and id. Do not make countdown preload misses block live gameplay.
    for deal, cue, *_ in table[1:]:
        if cue in entries and cues[cue]['category'] in ('intro', 'judge', 'ending'):
            need((deal, cue) in spoken, f'Installed line did not start on deal {deal} ({cue})')
    if 'devil_ending_release' in entries:
        need(('20', 'devil_ending_release') in spoken, 'The paid ending must return the key')
    if not selection:
        need(coverage['inspect'] and coverage['bark'], 'No short English inspection or countdown recording started')

    return dict(mode='selection' if selection else 'complete', installedTakes=len(entries),
                clickFrame=opening['frame'], successfulReceipts=len(receipts), ending='Paid',
                played=dict(coverage), captionsWithoutStartForInstalledTake=dict(silent),
                manualReview='Confirm network isolation, audible English, correct roles and Korean subtitle timing.')


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--log', type=Path, required=True)
    cli.add_argument('--pack', type=Path, required=True)
    cli.add_argument('--selection', action='store_true', help='Check a partial reviewed set. Not full coverage.')
    args = cli.parse_args()
    need(args.log.is_file() and args.log.stat().st_size <= 128 * 1024 * 1024, 'Missing or oversized player log')
    rows = args.log.read_text(encoding='utf-8-sig', errors='replace').splitlines()
    print(json.dumps(audit(rows, recordings(args.pack, args.selection), args.selection), indent=2))


if __name__ == '__main__':
    try:
        main()
    except (ValueError, OSError, KeyError, IndexError, subprocess.SubprocessError) as exc:
        raise SystemExit('Offline voice check failed. ' + str(exc))
