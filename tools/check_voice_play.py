"""Check opt-in Voice/Observer log events for one desktop run. This is not an audibility test."""
from collections import Counter
from pathlib import Path
import argparse
import csv
import json
import sys

from voice import SOURCE, SPEAKERS, catalog, digest, require


def verify(lines, full=False, jury=False, sweep=False):
    cues = {x['line_id']: x for x in catalog()}
    captions, plays, current = {}, {}, None
    starts, states, outcomes, endings = {}, {}, {}, set()
    failed = []
    pack = None
    live = {}
    missing = 0
    for n, raw in enumerate(lines, 1):
        if raw.startswith('RS|'):
            fields = raw.split('|')[1].split(',')
            require(len(fields) >= 18, f'Bad observer record at {n}')
            screen, frame, deal = fields[0], int(fields[1]), int(fields[5])
            states[frame] = (screen, deal, fields[12])
            missing = max(missing, int(fields[17]))
            if screen == 'CollapseJudge' and fields[7] != 'None':
                outcomes[deal] = fields[7]
            if fields[8] != 'None':
                endings.add(fields[8])
            continue
        if not raw.startswith('VOICE|'):
            continue
        p = raw.strip().split('|')
        event = p[1]
        if event == 'pack':
            require(pack is None, 'Use a separate log for each player session')
            require(len(p) == 5 and p[4] == digest(SOURCE.read_bytes()), 'Missing or stale catalog metadata')
            pack = p[2:4]
            if jury:
                require(pack == ['navi', 'resources'], 'Jury build requires the approved Resources pack')
        elif event == 'caption':
            require(len(p) == 8 and p[7] in cues, f'Invalid cue at {n}')
            serial = int(p[6])
            require(serial not in captions, 'Use a log from a single run')
            captions[serial] = current = p
            if p[4] == 'DealIntro':
                require(cues[p[7]]['speaker'] == SPEAKERS[(int(p[3])-1)//4], f'Wrong boss at {n}')
                starts[int(p[3])] = p[7]
        elif event == 'live':
            require(not jury, 'Unexpected live request or cache lookup in the file-only check')
            require(len(p) == 7, f'Invalid numeric event at {n}')
            serial, ms, status = int(p[6]), int(p[5]), p[4]
            if status.startswith('caption-'):
                require(current and int(current[6]) == serial and current[4] in ('CollapseJudge', 'ActSettlement'),
                        f'Live caption outside a verdict or settlement at {n}')
                require(int(p[3]) not in live, f'Repeated numeric reaction at {n}')
                live[int(p[3])] = status[8:]
            if status.startswith('start-'):
                require(0 <= ms <= 2500, f'Late numeric playback at {n}')
        elif event == 'play':
            require(len(p) == 12 and p[7] in cues and p[-1] == 'True', f'Failed playback at {n}')
            serial = int(p[6])
            require(current and current[6:8] == p[6:8] and current[3] == p[3] and
                    int(current[2]) <= int(p[2]), f'No preceding caption for {p[7]} at {n}')
            require(serial not in plays, f'Repeated playback for {p[7]}')
            if jury:
                require(p[8] == 'resources', 'Jury playback must use embedded audio')
            row = cues[p[7]]
            samples, rate = int(p[9]), int(p[10])
            limit = int(row['max_ms']) or 20000
            require(samples > 0 and rate > 0 and samples * 1000 <= limit * rate, f'Duration violation at {n}')
            if p[4] == 'Countdown':
                allowed = {'Inspection': 'inspect', 'Running': 'bark'}.get(p[5])
                require(row['category'] == allowed, f'Wrong countdown line at {n}')
            plays[serial] = p
    require(pack and captions and plays, 'Need -rs-voice-log with at least one caption and playback')
    require(missing == 0, 'Missing HUD glyph')
    bells = {(row[2], row[3]) for row in captions.values() if row[4] == 'Countdown'}
    for p in plays.values():
        state = states.get(int(p[2]))
        if p[4] == 'Placement' and ((p[2], p[3]) in bells or (state and state[0] == 'Countdown')):
            failed.append(p[7] + ' played on the bell frame ' + p[2])
    if full or jury or sweep:
        require(states and min(states.values(), key=lambda s: s[1])[1] == 1, 'Need -rs-observe from the beginning')
        require(set(starts) == set(range(1, 21)), 'Expected all 20 introductions')
        require(set(outcomes) == set(range(1, 21)), 'Expected all 20 judgment screens')
        require(bool(endings & {'Paid', 'Free', 'Defaulted', 'Caught'}), 'Missing final outcome')
        require(any(p[3] == '20' and cues[p[7]]['category'] == 'ending' for p in plays.values()), 'Missing ending audio')
        for boss in SPEAKERS[:5]:
            for category in ('intro', 'judge'):
                require(any(cues[p[7]]['speaker'] == boss and cues[p[7]]['category'] == category
                            for p in plays.values()), f'Missing {boss} {category} playback')
    if sweep:
        require(endings == {'Paid'} and all(value == 'Success' for value in outcomes.values()),
                'Sweep needs twenty successes and a paid ending')
        for category in ('intro', 'judge'):
            spoken = {int(p[3]) for p in plays.values() if cues[p[7]]['category'] == category and
                      cues[p[7]]['speaker'] == SPEAKERS[(int(p[3]) - 1) // 4]}
            require(spoken == set(range(1, 21)), f'Expected the right boss to play at all 20 {category} cues')
    require(not failed, ', '.join(failed))
    summary = dict(pack=pack, caption_count=len(captions), play_count=len(plays),
                   intro_count=len(starts), outcomes=outcomes, endings=sorted(endings), numeric=live,
                   categories=dict(Counter(cues[p[7]]['category'] for p in plays.values())),
                   sources=dict(Counter(p[8] for p in plays.values())), observed_frames=len(states),
                   missing=missing if states else None)
    table = [['deal', 'line_id', 'caption_frame', 'play_frame', 'state', 'phase', 'source', 'samples', 'hz']]
    for serial, row in captions.items():
        play = plays.get(serial)
        table.append([row[3], row[7], row[2], play[2] if play else '', *(play or row)[4:6],
                      *(play[8:11] if play else ['', '', ''])])
    return summary, table


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('log', type=Path)
    parser.add_argument('--full', action='store_true', help='Require 20 deals, the five bosses and a final outcome')
    parser.add_argument('--jury', action='store_true', help='Require a full offline run with approved Resources audio')
    parser.add_argument('--sweep', action='store_true', help='Require all 20 successful judgments, intros, verdict voices and a paid ending')
    parser.add_argument('--csv', type=Path)
    args = parser.parse_args()
    with args.log.open(encoding='utf-8-sig', errors='replace') as f:
        summary, table = verify(f, args.full, args.jury, args.sweep)
    if args.csv:
        with args.csv.open('x', encoding='utf-8-sig', newline='') as f:
            csv.writer(f).writerows(table)
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    print('Log assertions passed. Check actual output and subtitle timing in the recording.', file=sys.stderr)


if __name__ == '__main__':
    try:
        main()
    except (ValueError, OSError, KeyError, IndexError) as exc:
        raise SystemExit('Voice trace check failed: ' + str(exc))
