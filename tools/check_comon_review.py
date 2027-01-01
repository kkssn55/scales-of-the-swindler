"""Private COM:ON evidence check. No requests, no uploads, no transcript or provider ID output."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import subprocess
import sys
import wave

from check_talk_play import ENGLISH_REVISION, verify as check_session
from voice import SOURCE, SPEAKERS

ID = r'[0-9a-f]{32}'
HASH = r'[0-9a-f]{64}'
TAKE = re.compile(fr'TALK-TAKE\|1\|contest\|([1-9]|1[0-9])\|({ID})\|({HASH})\|({HASH})\|({HASH})')
MODEL = re.compile(r'gemini-(?:2\.5|3\.1|3\.5)-flash-lite')
LIMIT = 1_000_000_000
RATE = 24000


def need(ok, message):
    if not ok:
        raise ValueError(message)


def one(rows, message):
    need(len(rows) == 1, message)
    return rows[0]


def bind(player, worker, deal):
    """Join two private operator records to a played, consequential in-game exchange."""
    run = check_session(player, review=True)
    pack = 'VOICE|pack|subtitles|resources|' + hashlib.sha256(SOURCE.read_bytes()).hexdigest()
    need([s for s in player if s.startswith('VOICE|pack|')] == [pack], 'Missing or stale Korean subtitle catalog')
    need(deal in run['playedDeals'] and deal + 1 in run['changedReceipts'],
         'Select a played reply that changed the next receipt')
    turn = next(row for row in run['exchanges'] if row['deal'] == deal)
    receipt = next(row for row in run['receipts'] if row['deal'] == deal + 1)
    need(turn['drawnMs'] <= 2500, 'The caption missed the turn deadline')
    takes = []
    for idx, row in enumerate(player):
        if row.startswith('TALK-TAKE|'):
            fields = TAKE.fullmatch(row)
            need(fields, 'Malformed or non-contest recording marker')
            if int(fields[1]) == deal:
                takes.append((idx,*fields.groups()[1:]))
    i, link, revision, caption, audio = one(takes, 'Need one original recording for this turn')
    need(revision == ENGLISH_REVISION, 'Wrong English voice profile in recording')
    previous = next((s for s in reversed(player[:i]) if s.startswith('TALK|')), '')
    need(re.fullmatch(fr'TALK\|[0-9]+\|{deal}\|audio-progress\|[0-9]+\|[0-9]+', previous),
         'The reference was not taken from the original moving playhead')
    rows = [s.split('|') for s in worker if s.startswith('RS-REVIEW|')]
    linked = [p for p in rows if len(p) >= 5 and p[4] == link]
    need(len(linked) == 2 and all(p[1:3] == ['1','provider'] for p in linked),
         'Need matching, non-fixture Gemini and Cartesia operator receipts')
    model = one([p for p in linked if p[3] == 'turn'], 'Missing Gemini turn')
    sound = one([p for p in linked if p[3] == 'voice'], 'Missing Cartesia clip')
    action, n, _, _ = turn['contract']
    need(len(model) == 12 and MODEL.fullmatch(model[5]) and
         model[6:] == [turn['boss'],str(deal),action,str(n),revision,caption], 'Gemini turn and displayed ruling differ')
    actor = SPEAKERS[(deal-1)//4]
    need(len(sound) == 12 and sound[5] == 'sonic-3.6' and
         sound[6:] == [actor,'miss',str(turn['samples']),revision,caption,audio],
         'Need a fresh synthesis of this reply with the matching voice, samples and version')
    # A watch can be dodged and a promised stake can go unpaid. Prefer
    # a clip showing the actual effect over an uneventful next deal.
    # TraceContract logs CountdownSteps even when the player forfeited.
    # Only these two outcomes exclusively originate in JudgeAfterCountdown.
    # The other paths can end before the last physical step.
    played_countdown = (receipt['outcome'] in ('Success','Unlevel') and
                        (action,receipt['steps']) in (('shorten_countdown',270),('extend_countdown',330)))
    applied = ((action in ('raise_stake','lower_stake') and receipt['outcome']=='Success' and receipt['baseG']>0)
               or (action == 'watch_tag' and receipt['watchGained']==10)
               or played_countdown)
    need(applied, 'Choose a paid stake, triggered watch or played countdown change to demonstrate its effect')
    result = dict(deal=deal, actor=actor, model=model[5], synthesizer=sound[5],
                  captionMs=turn['drawnMs'], soundMs=turn['startMs'], goal800ms=turn['startMs']<=800,
                  action=action, nextDeal=deal+1, paidG=receipt['paidG'], watch=receipt['watchGained'],
                  steps=receipt['steps'], samples=turn['samples'])
    return result, link, audio


def reference(takes, link, sha, samples):
    path = takes / ('contest-' + link + '.wav')
    need(not path.is_symlink() and path.is_file() and path.stat().st_size == 44 + 2*samples,
         'Missing or wrong-sized original reply')
    with wave.open(str(path),'rb') as wav:
        need(wav.getparams()[:4] == (1,2,RATE,samples) and wav.getcomptype() == 'NONE',
             'Expected mono 24 kHz 16-bit PCM from the player')
        data = wav.readframes(samples)
    need(hashlib.sha256(data).hexdigest() == sha, 'Reference samples do not match the service and the player')
    return data


def numpy():
    try:
        import numpy as np
    except ImportError:
        raise ValueError('NumPy is needed only on the private video review machine') from None
    return np


def locate(original, mix, *, opening=False):
    """Find this exact reply in a potentially compressed game mix, without exporting audio."""
    np = numpy()
    a = np.frombuffer(original, dtype='<i2').astype('float64') / 32768
    b = np.frombuffer(mix, dtype='<i2')
    n = len(a)
    need(RATE//3 <= n <= RATE*(10 if opening else 4) and len(b)>=n, 'Need a full recording of the cue')
    a -= a.mean()
    energy = a @ a
    need(energy/n >= 1e-6, 'Silent reference')
    # Reject simple lab pulses and steady tones. This is NOT a voice classifier.
    spectrum = np.abs(np.fft.rfft(a*np.hanning(n)))**2
    need(np.partition(spectrum,-12)[-12:].sum() < .70*spectrum.sum(), 'Reference is dominated by a test tone')
    # Normalized cross-correlation, block-wise to bound memory on five-minute files.
    block = 1 << (19 if n > 1 << 17 else 18)
    stride = block - n + 1
    filt = np.fft.rfft(a,n=block).conj()
    best, offset = 0., 0
    for start in range(0,len(b)-n+1,stride):
        x = b[start:start+block].astype('float64') / 32768
        count = len(x)-n+1
        dot = np.fft.irfft(np.fft.rfft(x,n=block)*filt,n=block)[:count]
        acc = np.concatenate(([0.],np.cumsum(x*x)))
        norm = acc[n:] - acc[:-n]
        scores = dot / np.sqrt(np.maximum(norm*energy,1e-18))
        scores[norm/n < 1e-6] = 0
        k = int(np.argmax(scores))
        if scores[k]>best:
            best,offset = float(scores[k]),start+k
    need(best>=.48, 'Approved speech is missing, too quiet, or edited beyond recognition')
    clip = b[offset:offset+n].astype('float64') / 32768
    # A loud first word must not hide a cut or replaced end.
    for u,v in zip(np.array_split(a,4),np.array_split(clip,4)):
        if u @ u > energy*.02:
            need(u @ v > .25 * math.sqrt((u@u)*(v@v)), 'Part of the approved reply was cut or masked')
    return {'audioOffsetSeconds':round(offset/RATE,3),'waveformMatch':round(best,3)}


def media(path):
    need(path.is_file() and 0 < path.stat().st_size <= LIMIT, 'Need one local video, at most 1 GB')
    args = ['-v','error','-protocol_whitelist','file,pipe']
    report = subprocess.run(['ffprobe',*args,'-show_entries','format=duration:stream=codec_type,width,height,duration,start_time',
                             '-of','json',str(path.resolve())],check=True,capture_output=True,timeout=45)
    meta = json.loads(report.stdout)
    seconds = float(meta.get('format',{}).get('duration',0))
    need(0 < seconds <= 300, 'Video must be at most five minutes')
    streams = meta.get('streams',[])
    video = one([s for s in streams if s.get('codec_type')=='video'], 'Expected one gameplay video stream')
    need(video.get('width',0)>0 and video.get('height',0)>0, 'Missing gameplay frames')
    audio = one([s for s in streams if s.get('codec_type')=='audio'], 'Use one mixed audio stream in the review copy')
    # ffmpeg emits raw PCM beginning at the first audio packet. A capture
    # may timestamp its video track earlier, especially with an external mic.
    shift = None
    if 'start_time' in audio and 'start_time' in video:
        delta = float(audio['start_time']) - float(video['start_time'])
        if math.isfinite(delta):
            shift = round(delta * 1000, 3)
    decoded = subprocess.run(['ffmpeg','-nostdin',*args,'-i',str(path.resolve()),'-map','0:a:0','-t','300',
                              '-ac','1','-ar',str(RATE),'-f','s16le','pipe:1'],capture_output=True,timeout=120,check=True)
    return decoded.stdout, dict(durationSeconds=round(seconds,3),bytes=path.stat().st_size,audioTrackOffsetMs=shift)


def check(log, worker, takes, video, deal):
    def read(path):
        need(path.is_file() and path.stat().st_size <= 128*1024*1024,'Missing or oversized private log')
        return path.read_text(encoding='utf-8-sig',errors='replace').splitlines()
    result,link,sha = bind(read(log),read(worker),deal)
    original = reference(takes,link,sha,result['samples'])
    mix,info = media(video)
    proof = locate(original,mix)
    return {**result,**info,**proof,'manualReview':'Required. Listen for clarity, check visible cause and effect, and verify operator provenance.'}


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    for name in ['log','worker','takes','video']:
        cli.add_argument('--'+name,type=Path,required=True)
    cli.add_argument('--deal',type=int,choices=range(1,20),required=True)
    try:
        print(json.dumps(check(**vars(cli.parse_args())),ensure_ascii=False,indent=2))
    except (OSError,subprocess.SubprocessError,wave.Error,EOFError):
        sys.exit('Could not read the private recording, logs or media. Check ffmpeg and ffprobe.')
    except ValueError as exc:
        sys.exit(str(exc))
