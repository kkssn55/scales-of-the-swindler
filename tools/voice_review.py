"""Standalone casting sheet and listening log. No network calls and no provider integration."""
import csv
import json
from pathlib import Path
from collections import Counter

AUDITION = Path(__file__).resolve().parents[1] / 'Voice' / 'audition.txt'


def samples(rows, speakers):
    index = {x['line_id']: x for x in rows}
    picks = [index[line] for line in AUDITION.read_text(encoding='utf8').splitlines()]
    counts = Counter((p['speaker'], p['category'] == 'bark') for p in picks)
    if counts != Counter({(s, b): 1 for s in speakers for b in (True, False)}):
        raise ValueError('Audition requires one sentence and one bark per speaker')
    return picks


def review(rows, cast, out, table_hash):
    audition = samples(rows, cast)
    out.mkdir(parents=True, exist_ok=False)
    for filename, data in [('Lines-212.csv', rows), ('Audition-18.csv', audition)]:
        with (out / filename).open('x', encoding='utf-8-sig', newline='') as f:
            writer = csv.writer(f, lineterminator='\n')
            fields = 'line_id speaker name language category cue text max_ms file'.split()
            writer.writerow(fields)
            for row in data:
                record = dict(row, name=cast[row['speaker']]['name'], max_ms=row['max_ms'] if row['max_ms'] != '0' else '')
                writer.writerow(record[k] for k in fields)
    public_cast = {k: {f: v[f] for f in ['name', 'casting', 'audition', 'direction', 'speed']} for k, v in cast.items()}
    data = dict(actors=public_cast, lines=rows, samples=[x['line_id'] for x in audition], hash=table_hash)
    template = Path(__file__).with_name('voice-review.html').read_text(encoding='utf8')
    html = template.replace('/*CATALOG*/null', json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c'))
    (out / 'Listening-Room.html').write_text(html, encoding='utf8')
