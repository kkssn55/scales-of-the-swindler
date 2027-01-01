"""Check the first COM:ON click against the English reference and a private mixed video.

This is a timing and waveform check, not a voice classifier or proof of authorship.
All processing is local. Only numeric results are printed.
"""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import wave

from check_comon_review import RATE, locate, media, need, numpy, one
from check_voice_play import verify
from voice import SPEAKERS, catalog

OPENING = 'lender_intro_first'
DELAY_MS = 300  # Local first-click target, not a contest eligibility rule.


def trace(lines):
    need([s for s in lines if s.startswith('TALK-RUN|')] == ['TALK-RUN|1|contest'],
         'Use one COM:ON player session with -rs-boss-log. No rehearsal or fixture.')
    summary, table = verify(lines)
    need(summary['pack'] == ['subtitles', 'resources'], 'Expected Korean subtitles with the English track')
    cues = {c['line_id']: c for c in catalog() if c['speaker'] in SPEAKERS[:5]}
    indexes = [s.split('|') for s in lines if s.startswith('VOICE|english-index|')]
    index = one(indexes, 'Need the installed English index')
    need(len(index) == 4 and index[2].isdigit() and 1 <= int(index[2]) <= len(cues) and
         (index[3] == 'navi-approved' or index[2:] == ['1','opening-only']),
         'Unapproved or invalid recording source')
    need(not any(s.startswith(('VOICE|opening-error|', 'VOICE|english-error|', 'VOICE|live|')) for s in lines),
         'Loading or language error in the voice track')
    ready = one([i for i,s in enumerate(lines) if s.startswith('VOICE|opening|')], 'Missing preload result')
    need(lines[ready] == 'VOICE|opening|ready', 'The opening was not ready')
    frames = [s.split('|')[1].split(',') for s in lines if s.startswith('RS|')]
    need(frames and frames[0][0] == 'Cover', 'Record from the title with -rs-observe')
    entered = next((f for f in frames if f[0] != 'Cover'), None)
    need(entered and entered[0] == 'DealIntro' and entered[5] == '1', 'Use a fresh first deal')
    first = next((i for i,s in enumerate(lines) if s.startswith('RS|')), -1)
    need(ready < first, 'Audio must be ready before the title appears')
    clicks = [(i, s) for i, s in enumerate(lines) if s.startswith('VOICE|counter-click|')]
    click, marker = one(clicks, 'Need the counter input marker from a single run')
    first_play = next((i for i,s in enumerate(lines) if s.startswith('VOICE|play|')), -1)
    need(first < click < first_play and marker == 'VOICE|counter-click|' + entered[1] + '|1',
         'First input, subtitle and playback must share the same entry frame')
    rows = [row for row in table[1:] if row[3]]
    need(rows and rows[0][0:6] == ['1', OPENING, entered[1], entered[1], 'DealIntro', 'Inspection'] and
         rows[0][6] == 'english-intro', 'The first English playback and subtitle must start on the entry frame')
    for deal, cue, caption, play, screen, phase, source, samples, hz in rows:
        item = cues.get(cue)
        need(item and 1 <= int(deal) <= 20 and item['speaker'] == SPEAKERS[(int(deal)-1)//4],
             'Unknown or mismatched speaker')
        need(int(hz) == RATE and 1680 <= int(samples) <= RATE*10, 'Unexpected audio format')
        if screen == 'Countdown':
            need(source == 'english-bark' and caption == play and int(item['max_ms']) in (780,1000),
                 'Countdown cues must be short, already loaded and on the subtitle frame')
        elif cue == OPENING:
            need(source == 'english-intro', 'Opening must use the preloaded clip')
        else:
            need(source == 'english-file', 'Unexpected voice track')
    return dict(frame=int(entered[1]), samples=int(rows[0][7]), englishStarts=len(rows),
                installedTakes=int(index[2]))


def read_take(path, samples):
    need(path.name == OPENING+'.bytes' and not path.is_symlink() and path.is_file() and
         path.stat().st_size == 44+samples*2, 'Choose the staged, approved English opening file')
    with wave.open(str(path),'rb') as src:
        need((src.getframerate(), src.getnchannels(), src.getsampwidth(), src.getnframes(), src.getcomptype())
             == (RATE,1,2,samples,'NONE'), 'Expected mono 24 kHz PCM16 matching the player log')
        data = src.readframes(samples)
    need(len(data) == samples*2, 'Incomplete opening recording')
    return data


def timing(original, mix, click_ms, shift_ms):
    """Return the first audible sample's time on the video clock, including leading silence."""
    np = numpy()
    need(shift_ms is not None, 'Cannot compare tracks without audio and video timestamps')
    need(0 <= click_ms <= 300000, 'Mark first input in milliseconds from the first visible frame')
    a = np.frombuffer(original,dtype='<i2').astype('int32')
    onset = np.flatnonzero(np.abs(a) >= 80)
    need(len(onset) >= 120 and onset[0]*1000 <= RATE*100, 'Missing speech or excessive leading silence')
    # Search the first click only. A later replay cannot stand in for a missed opening.
    start = max(0, round((click_ms - shift_ms - 250)*RATE/1000))
    end = max(0, round((click_ms - shift_ms + DELAY_MS + 100)*RATE/1000) + len(a))
    hit = locate(original, mix[2*start:2*end], opening=True)
    start_ms = shift_ms + (start + int(onset[0]))*1000/RATE + hit['audioOffsetSeconds']*1000
    delay = round(start_ms - click_ms, 1)
    need(0 <= delay <= DELAY_MS, f'Opening onset {delay} ms outside the 0–{DELAY_MS} ms local target')
    return dict(firstSignalMs=round(start_ms,1), clickMs=click_ms, onsetDelayMs=delay,
                waveformMatch=hit['waveformMatch'])


def check(log, take, video, click_ms):
    need(log.is_file() and log.stat().st_size <= 128*1024*1024, 'Missing or oversized local player log')
    result = trace(log.read_text(encoding='utf-8-sig',errors='replace').splitlines())
    pcm = read_take(take, result['samples'])
    mix, info = media(video)
    need(click_ms <= info['durationSeconds']*1000, 'Click is outside the recording')
    return {**result, **info, **timing(pcm, mix, click_ms, info['audioTrackOffsetMs']),
            'manualReview':'Confirm the click frame, English performance, audible mix and Korean captions.'}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ['log','take','video']:
        parser.add_argument('--'+name, type=Path, required=True)
    parser.add_argument('--click-ms', type=int, required=True, help='Visible first input, relative to video frame zero')
    try:
        print(json.dumps(check(**vars(parser.parse_args())), ensure_ascii=False, indent=2))
    except (OSError, subprocess.SubprocessError, EOFError, wave.Error):
        sys.exit('Cannot read local evidence. Check the files, ffmpeg and ffprobe.')
    except (IndexError, KeyError, ValueError) as exc:
        sys.exit('Opening check failed: '+str(exc))
