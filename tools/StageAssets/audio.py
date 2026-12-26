"""Prepare the owner's 24 original 48 kHz WAV files for Unity. Run with a local source folder."""
import argparse
from pathlib import Path
import wave

import numpy as np
from scipy.signal import butter, resample_poly, sosfilt


# Start and end in milliseconds, strongest 50 ms RMS target and peak ceiling in dBFS.
# Leave a short tail for the balance clicks. Nothing loops except room ambiences.
CUTS = {
    'bag_search': (1180, 1890, -17, -5),
    'cash_count': (215, 1100, -17, -6),
    'coin_drop': (0, 251, -17, -7),
    'contraband_alert': (0, 920, -16, -6),
    'crowd_murmur_loop': (0, 3000, -16, -4),
    'deal_accept': (20, 1170, -15, -5),
    'deal_reject': (0, 870, -16, -5),
    'drawer_close': (552, 870, -17, -6),
    'drawer_open': (515, 900, -17, -6),
    'drill_whir': (386, 1240, -18, -6),
    'fail_buzzer': (0, 750, -20, -8),
    'gold_bar_thud': (49, 429, -15, -4),
    'heartbeat_tension_loop': (484, 988, -14, -4),
    'inspector_whistle': (0, 800, -24, -12),
    'magnet_click': (70, 320, -16, -5),
    'market_ambience_loop': (0, 3000, -16, -4),
    'mouse_squeak': (0, 413, -22, -9),
    'paper_slide': (604, 955, -19, -6),
    'polish_rub': (830, 1900, -18, -5),
    'scale_balance_click': (0, 380, -15, -5),
    'scale_tilt_creak': (1212, 1770, -17, -5),
    'stamp_hit': (0, 620, -13, -2),
    'success_chime': (0, 1350, -17, -6),
    'true_ending_fanfare': (0, 3000, -14, -4),
}
RATE = 24000
STEREO = {'true_ending_fanfare', 'crowd_murmur_loop', 'market_ambience_loop'}


def convert(name, src, dest):
    a, b, loud, peak = CUTS[name]
    with wave.open(str(src / (name + '.wav')), 'rb') as f:
        if (f.getnchannels(), f.getsampwidth(), f.getframerate()) != (2, 2, 48000):
            raise ValueError('Unexpected input format for ' + name)
        data = np.frombuffer(f.readframes(f.getnframes()), '<i2').reshape(-1, 2) / 32768.
    if not 0 <= a < b <= len(data) // 48:
        raise ValueError('Incomplete source for ' + name)
    x = data if name in STEREO else data.mean(axis=1, keepdims=True)
    x = sosfilt(butter(2, 22, 'highpass', fs=48000, output='sos'), x, axis=0)
    x = resample_poly(x[a * 48:b * 48], 1, 2, axis=0)
    if name.endswith('_loop') and name in STEREO:
        # Crossfade in the middle of continuous audio. The heartbeat is a
        # single beat triggered at the existing countdown step, never a timer.
        n = int(RATE * .16)
        r = np.linspace(0, np.pi / 2, n)[:, None]
        x = np.vstack((x[n:-n], x[-n:] * np.cos(r) + x[:n] * np.sin(r)))
    else:
        n = int(RATE * .001)
        x[:n] *= np.linspace(0, 1, n)[:, None]
        n = int(RATE * (.06 if b - a > 450 else .025))
        x[-n:] *= np.linspace(1, 0, n)[:, None] ** 2
    w = RATE // 20
    power = np.cumsum(np.r_[0., (x ** 2).mean(1)])
    rms = np.sqrt((power[w:] - power[:-w]).max() / w)
    if rms < 1e-6:
        raise ValueError('Silent ' + name)
    x *= min(10 ** (peak / 20) / np.abs(x).max(), 10 ** (loud / 20) / rms)
    with wave.open(str(dest / (name + '.wav')), 'wb') as f:
        f.setparams((x.shape[1], 2, RATE, len(x), 'NONE', ''))
        f.writeframes(np.rint(x * 32767).astype('<i2').tobytes())
    print(f'{name:25} {len(x) / RATE:5.3f}s  {20 * np.log10(np.abs(x).max()):5.1f} dBFS')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    opts = parser.parse_args()
    target = Path(__file__).resolve().parents[2] / 'Assets/RiggedScale/Resources/Counter'
    target.mkdir(parents=True, exist_ok=True)
    for cue in CUTS:
        convert(cue, opts.source, target)
