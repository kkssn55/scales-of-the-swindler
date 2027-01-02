"""Check a single opt-in Unity session without exporting any text, audio or device IDs."""
import argparse
import json
import re
import sys
from pathlib import Path

ENGLISH_REVISION = 'c4239eb2502dc1a1b622782d8ca1fc7a53cdf5878701e351ac4b7313251609fc'
BOSSES = ('loan_shark', 'blind_appraiser', 'smuggler_captain', 'cultist', 'demon')
TAG = r'(?:none|ice|magnet|forgery|hollow|conceal)'
MOOD = r'(?:calm|mocking|threatening|furious|pleased|suspicious|capped)'
ACTION = r'(?:none|raise_stake|lower_stake|shorten_countdown|extend_countdown|suspicion_pressure|watch_tag|mercy)'
OPEN = re.compile(r'open\|(' + '|'.join(BOSSES) + r')\|(contest|practice)\|(' + TAG +
                  r')\|uses=([0-4])\|prior=(None|Kept|Broken)')
ANSWER = re.compile(r'accepted\|(' + ACTION + r')\|([012])\|(' + TAG + r')\|(' + MOOD +
                    r')\|nextG=(\d{1,7})\|pledge=' + TAG)
RECEIPT = re.compile(r'TALK-RECEIPT\|(\d+)\|(\d+)\|(Success|Forfeit|Voided|Collapse|BarShortage|Unlevel)\|(' +
                     ACTION + r')\|([012])\|(' + TAG + r')\|watch=(0|10)\|steps=(150|270|300|330)'
                     r'\|baseG=(\d{1,7})\|sleightG=(\d{1,7})\|paidG=(\d{1,7})\|risk=(\d{1,3})')
EVENT = re.compile(r'TALK\|(\d+)\|(\d+)\|([A-Za-z0-9=_|+-]+)\|(\d+)')
def require(ok, n, reason):
    # Never copy an unexpected field from a possibly sensitive log to stdout.
    if not ok:
        raise ValueError(f'line {n} — {reason}')


def valid_action(deal, kind, size, tag):
    return (kind == 'none' and size == 0 or
            deal >= 4 and (size == 1 and kind != 'none' or
                           size == 2 and kind in ('raise_stake', 'lower_stake'))) and (
            kind != 'watch_tag' or tag != 'none')


def verify(lines, require_audio=False, require_terms=False, review=False):
    """A review log still needs a real recording and human listening for provider attribution."""
    edition = pack = current = None
    english = False
    pack_count = speech_count = 0
    receipts, turns, matched = {}, {}, []
    frame = n = 0
    for n, raw in enumerate(lines, 1):
        line = raw.rstrip('\r\n')
        if line.startswith('VOICE|pack|'):
            pack_count += 1
            m = re.fullmatch(r'VOICE\|pack\|(navi|subtitles)\|resources\|[a-f0-9]{64}', line)
            pack = m[1] if m else 'other'
            continue
        if line.startswith('VOICE|speech|'):
            speech_count += 1
            english = line == 'VOICE|speech|en|' + ENGLISH_REVISION
            continue
        if not line.startswith(('TALK|', 'TALK-RUN|', 'TALK-RECEIPT|')):
            continue
        if line.startswith('TALK-RUN|'):
            require(edition is None and re.fullmatch(r'TALK-RUN\|1\|(practice|contest|fixture)', line),
                    n, 'missing or repeated edition marker')
            edition = line.split('|')[-1]
            continue
        require(edition, n, 'need a log from a build with TALK-RUN instrumentation')
        if line.startswith('TALK-RECEIPT|'):
            m = RECEIPT.fullmatch(line)
            require(m and current is None, n, 'unknown receipt or trade committed during dialogue')
            f, d, outcome, kind, size, tag, watch, steps, base, extra, paid, risk = m.groups()
            d, size, watch, steps, base, extra, paid, risk = map(int,(d,size,watch,steps,base,extra,paid,risk))
            require(frame <= int(f) and 1 <= d <= 20 and (not receipts or d == max(receipts)+1),
                    n, 'expected consecutive trades in a single run')
            frame = int(f)
            require(valid_action(d,kind,size,tag) and risk <= 100 and (watch == 0 or tag != 'none'),
                    n, 'invalid contract')
            expected = {'shorten_countdown':270, 'extend_countdown':330}.get(kind)
            require(steps == expected if expected else steps in (150,300), n, 'countdown disagrees with contract')
            require(paid == (base + extra if outcome == 'Success' else 0), n, 'payout disagrees with contract')
            receipts[d] = dict(deal=d, outcome=outcome, action=kind, magnitude=size, watched=tag, watchGained=watch,
                               steps=steps, baseG=base, sleightG=extra, paidG=paid, suspicion=risk)
            previous = turns.get(d-1, {})
            if 'contract' in previous:
                require(previous['contract'] == [kind,size,tag,base], n, 'receipt differs from displayed offer')
                if kind != 'none':
                    matched.append(d)
            continue
        m = EVENT.fullmatch(line)
        require(m, n, 'unexpected diagnostic field')
        f, d, what, ms = m.groups()
        f, d, ms = int(f), int(d), int(ms)
        require(f >= frame and d in receipts and d < 20 and receipts[d]['suspicion'] < 100,
                n, 'dialogue outside a confirmed trade')
        frame = f
        if opening := OPEN.fullmatch(what):
            boss, source, tag, uses, prior = opening.groups()
            require(current is None and d == max(receipts) and d not in turns and ms == 0 and
                    boss == BOSSES[(d-1)//4] and (edition == 'fixture' or edition == source),
                    n, 'invalid invitation')
            current = turns[d] = dict(deal=d,boss=boss,prior=prior,tag=tag,uses=int(uses),state='Writing')
            continue
        t = current
        require(t is not None and t['deal'] == d and ms >= t.get('elapsed',0), n, 'orphan or reversed event')
        t['elapsed'] = ms
        if what == 'sent':
            require(t['state']=='Writing', n, 'duplicate send')
            t['state'] = 'Sent'
        elif answer := ANSWER.fullmatch(what):
            kind, size, tag, mood, gold = answer.groups()
            require(t['state']=='Sent' and ms <= 2500 and valid_action(d+1,kind,int(size),tag),
                    n, 'late, duplicate or invalid condition')
            t.update(state='Answered',contract=[kind,int(size),tag,int(gold)],mood=mood,replyMs=ms)
        elif re.fullmatch(r'fallback\|[a-z_0-9]+\|(caption|recording)', what):
            require(t['state']=='Sent' and 'fallback' not in t, n, 'unexpected file fallback')
            t['fallback'] = what.split('|')[-1]
        elif what == 'unavailable':
            require(t['state']=='Sent', n, 'late failure cannot roll back a contract')
            t['state'] = 'Unavailable'
        elif what in ('questions-manual','questions-auto'):
            require(t['state']=='Unavailable' and d<19 and edition!='practice',
                    n, 'can only defer future invitations after a missed answer')
            t['manualOnly'] = what=='questions-manual'
        elif what in ('caption-drawn','fallback-drawn'):
            require(t['state']==('Answered' if what=='caption-drawn' else 'Unavailable') and 'drawnMs' not in t,
                    n, 'invalid first repaint')
            t['drawnMs'] = ms
        elif sound := re.fullmatch(r'audio-start\|(\d+)\|24000', what):
            require(t['state']=='Answered' and t['mood']!='capped' and edition!='practice' and
                    'startMs' not in t and 'audioMiss' not in t and ms<=2500 and 0<int(sound[1])<=96000,
                    n, 'invalid audio start')
            t.update(startMs=ms, samples=int(sound[1]))
        elif play := re.fullmatch(r'audio-progress\|(\d+)', what):
            require('startMs' in t and 'playhead' not in t and 'replays' not in t and 480<=int(play[1])<=t['samples'],
                    n, 'no valid playhead advance')
            t['playhead'] = int(play[1])
        elif what == 'audio-replay':
            require('startMs' in t and 'drawnMs' in t, n, 'no reply to replay')
            t.setdefault('replays',[]).append(dict(startMs=ms))
        elif replay := re.fullmatch(r'audio-replay-progress\|(\d+)', what):
            require('replays' in t and 'playhead' not in t['replays'][-1] and 480<=int(replay[1])<=t['samples'],
                    n, 'no valid replay advance')
            t['replays'][-1]['playhead'] = int(replay[1])
        elif what == 'audio-unavailable':
            require(t['state']=='Answered' and 'startMs' not in t and 'audioMiss' not in t,
                    n, 'inconsistent audio fallback')
            t['audioMiss'] = True
        elif what == 'close|' + t['state']:
            # An immediate cancel is legal even before a first repaint.
            current = None
        else:
            require(False,n,'unknown event or invalid close')
    require(turns and current is None, n, 'need a complete dialogue')
    played = [d for d,t in turns.items() if 'playhead' in t and 'drawnMs' in t]
    if require_audio or review:
        require(played, n, 'no repainted caption with a moving audio playhead')
    if require_terms or review:
        require(matched, n, 'no changed offer traced to the next receipt')
    if review:
        require(edition=='contest' and pack_count == speech_count == 1 and pack=='subtitles' and english,
                n, 'requires a contest build with Korean captions and the current English speech profile')
        require(any(d-1 in played for d in matched), n, 'require caption, playback and receipt in the same exchange')
    return dict(edition=edition, embeddedNavi=pack=='navi', englishProfile=english, playedDeals=played, changedReceipts=matched,
                exchanges=list(turns.values()), receipts=list(receipts.values()))


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('log', type=Path)
    p.add_argument('--audio', action='store_true', help='Require an advanced playhead and a drawn caption')
    p.add_argument('--terms', action='store_true', help='Require one changed offer and matching next receipt')
    p.add_argument('--review', action='store_true', help='Require a contest build with the English speech profile')
    args = p.parse_args()
    try:
        with args.log.open(encoding='utf-8-sig',errors='replace') as f:
            print(json.dumps(verify(f,args.audio,args.terms,args.review),ensure_ascii=False,indent=2))
    except (OSError,ValueError) as exc:
        sys.exit(str(exc))


if __name__ == '__main__':
    main()
