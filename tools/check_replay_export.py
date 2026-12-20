#!/usr/bin/env python3
"""내보낸 리플레이 폴더(그림 450장, audio.wav, README.txt)를 확인하고 README.txt에 적힌 ffmpeg 한 줄로 실제로 묶어 본다.

쓰는 법: python3 tools/check_replay_export.py <내보낸 폴더> [결과를 둘 폴더]

보는 것
  1. frame_0001.jpg부터 frame_0450.jpg까지 빠짐없이 있고, 모두 JPEG이며 크기가 같다.
  2. README.txt에 적힌 ffmpeg 명령을 그대로 돌리면 replay.mp4가 나온다.
  3. replay.mp4: H.264 450프레임 30 fps 15초, AAC 소리 15초.
  4. 화면이 검지 않고, 구간마다 움직임이 있다 (160x90 흑백으로 줄여 프레임 사이 차이를 잰다).
  5. 묶인 소리가 audio.wav와 같은 자리에서 크다 (0.1초 단위 크기 비교).
결과를 둘 폴더를 주면 replay.mp4, 30칸짜리 미리보기 그림(sheet.jpg), 숫자 표(report.txt)를 거기 남긴다.
ffmpeg와 ffprobe가 PATH에 있어야 한다. 파이썬 표준 라이브러리만 쓴다.
"""
import json
import math
import os
import shlex
import shutil
import struct
import subprocess
import sys
import wave

FRAMES = 450
FPS = 30
TOTAL_SEC = 15.0
PARTS = [("배치", 0.0, 3.0), ("카운트다운", 3.0, 6.0), ("도장", 6.0, 6.5),
         ("붕괴", 6.5, 9.0), ("돈", 9.0, 12.0), ("로고", 12.0, 15.0)]

problems = []
lines = []


def say(text):
    print(text)
    lines.append(text)


def bad(text):
    problems.append(text)
    say("문제: " + text)


def run(cmd, cwd=None, binary=False):
    r = subprocess.run(cmd, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.PIPE)
    out = r.stdout if binary else r.stdout.decode("utf-8", "replace")
    return r.returncode, out, r.stderr.decode("utf-8", "replace")


def jpeg_size(path):
    """JPEG의 가로세로. JPEG이 아니면 None."""
    with open(path, "rb") as f:
        data = f.read()
    if len(data) < 4 or data[:2] != b"\xff\xd8" or data[-2:] != b"\xff\xd9":
        return None
    i = 2
    while i + 9 < len(data):
        if data[i] != 0xFF:
            return None
        marker = data[i + 1]
        if marker in (0xC0, 0xC1, 0xC2):
            h, w = struct.unpack(">HH", data[i + 5:i + 9])
            return w, h
        i += 2 + struct.unpack(">H", data[i + 2:i + 4])[0]
    return None


def rms_per_tenth(samples, rate):
    step = rate // 10
    out = []
    for i in range(0, len(samples) - step + 1, step):
        chunk = samples[i:i + step]
        out.append(math.sqrt(sum(v * v for v in chunk) / len(chunk)) / 32768.0)
    return out


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    src = os.path.abspath(sys.argv[1])
    out = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else None
    if out:
        os.makedirs(out, exist_ok=True)

    # 1. 그림
    names = sorted(n for n in os.listdir(src) if n.startswith("frame_") and n.endswith(".jpg"))
    expected = ["frame_%04d.jpg" % (i + 1) for i in range(FRAMES)]
    if names != expected:
        missing = sorted(set(expected) - set(names))
        extra = sorted(set(names) - set(expected))
        bad("그림 파일이 %d장이다 (기대 %d). 없는 것 %s, 남는 것 %s" % (len(names), FRAMES, missing[:5], extra[:5]))
    sizes = {}
    total_bytes = 0
    for n in names:
        p = os.path.join(src, n)
        total_bytes += os.path.getsize(p)
        s = jpeg_size(p)
        if s is None:
            bad(n + ": JPEG이 아니다")
        else:
            sizes[s] = sizes.get(s, 0) + 1
    if len(sizes) != 1:
        bad("그림 크기가 한 가지가 아니다: %s" % sizes)
    size = next(iter(sizes)) if sizes else (0, 0)
    say("그림: %d장, %dx%d, 합계 %.1f MB" % (len(names), size[0], size[1], total_bytes / 1e6))

    # audio.wav
    wav_path = os.path.join(src, "audio.wav")
    wav_rms = []
    if not os.path.isfile(wav_path):
        bad("audio.wav가 없다")
    else:
        with wave.open(wav_path) as w:
            rate, ch, width, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
            raw = w.readframes(n)
        say("audio.wav: %d Hz, %d채널, %d비트, %.3f초" % (rate, ch, width * 8, n / float(rate)))
        if (rate, ch, width) != (44100, 1, 2) or abs(n / float(rate) - TOTAL_SEC) > 0.01:
            bad("audio.wav가 모노 44.1 kHz 16비트 15초가 아니다")
        samples = struct.unpack("<%dh" % (len(raw) // 2), raw)
        peak = max(abs(v) for v in samples) / 32768.0
        clipped = sum(1 for v in samples if abs(v) >= 32767)
        say("audio.wav: 최대 %.3f, 포화 샘플 %d개" % (peak, clipped))
        if clipped:
            bad("audio.wav에 포화된 샘플이 있다")
        wav_rms = rms_per_tenth(samples, rate)

    # 2. README.txt의 ffmpeg 한 줄을 그대로 돌린다
    note = os.path.join(src, "README.txt")
    command = None
    if os.path.isfile(note):
        with open(note, encoding="utf-8") as f:
            for line in f:
                if line.startswith("ffmpeg "):
                    command = line.strip()
    if not command:
        bad("README.txt에 ffmpeg 명령이 없다")
        return finish(out)
    say("README.txt의 명령: " + command)
    movie = os.path.join(src, "replay.mp4")
    if os.path.exists(movie):
        os.remove(movie)
    args = shlex.split(command)
    code, _, err = run(args[:1] + ["-hide_banner", "-loglevel", "error", "-y"] + args[1:], cwd=src)
    if code != 0 or not os.path.isfile(movie):
        bad("ffmpeg가 실패했다 (종료 코드 %d): %s" % (code, err.strip()[-400:]))
        return finish(out)
    say("replay.mp4: %.2f MB" % (os.path.getsize(movie) / 1e6))

    # 3. 영상의 숫자
    code, text, err = run(["ffprobe", "-v", "error", "-count_frames", "-show_streams", "-show_format", "-of", "json", movie])
    info = json.loads(text) if code == 0 else {"streams": []}
    video = [s for s in info["streams"] if s.get("codec_type") == "video"]
    audio = [s for s in info["streams"] if s.get("codec_type") == "audio"]
    if len(video) != 1 or len(audio) != 1:
        bad("영상 한 줄과 소리 한 줄이 아니다: 영상 %d, 소리 %d" % (len(video), len(audio)))
        return finish(out)
    v, a = video[0], audio[0]
    frames = int(v.get("nb_read_frames", v.get("nb_frames", 0)))
    vdur, adur = float(v.get("duration", 0)), float(a.get("duration", 0))
    say("영상: %s %sx%s, %s fps, %d프레임, %.3f초, 화소 형식 %s, 색 범위 %s" % (v.get("codec_name"), v.get("width"), v.get("height"),
                                                                    v.get("r_frame_rate"), frames, vdur, v.get("pix_fmt"),
                                                                    v.get("color_range", "표기 없음")))
    say("소리: %s %s Hz %s채널, %.3f초" % (a.get("codec_name"), a.get("sample_rate"), a.get("channels"), adur))
    if v.get("codec_name") != "h264" or v.get("pix_fmt") != "yuv420p":
        bad("영상이 H.264 yuv420p가 아니다")
    if v.get("color_range", "tv") != "tv":
        bad("영상의 색 범위가 표준 범위(tv)가 아니다")
    if frames != FRAMES or v.get("r_frame_rate") != "%d/1" % FPS or abs(vdur - TOTAL_SEC) > 0.05:
        bad("영상이 450프레임 30 fps 15초가 아니다")
    if a.get("codec_name") != "aac" or abs(adur - TOTAL_SEC) > 0.1:
        bad("소리가 AAC 15초가 아니다")
    if int(v.get("width", 0)) % 2 or int(v.get("height", 0)) % 2:
        bad("영상 크기가 홀수다")

    # 4. 화면: 160x90 흑백으로 줄여 밝기와 프레임 사이 차이를 잰다.
    # 움직인 프레임 = 앞 프레임과 16단계 넘게 달라진 화소가 하나라도 있는 프레임 (압축 잡음은 그보다 작다)
    wide, tall = 160, 90
    code, raw, err = run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", movie, "-vf", "scale=%d:%d,format=gray" % (wide, tall),
                          "-f", "rawvideo", "-"], binary=True)
    per = wide * tall
    count = len(raw) // per
    if code != 0 or count != FRAMES:
        bad("영상을 다시 풀지 못했다: %d프레임" % count)
    else:
        mean = [sum(raw[i * per:(i + 1) * per]) / float(per) for i in range(count)]
        changed = [0]
        for i in range(1, count):
            a, b = raw[(i - 1) * per:i * per], raw[i * per:(i + 1) * per]
            changed.append(sum(1 for x, y in zip(a, b) if abs(x - y) > 16))
        say("구간 | 평균 밝기(0~255) | 움직인 프레임 | 가장 많이 달라진 프레임의 화소 수(%d 중)" % per)
        for name, t0, t1 in PARTS:
            f0, f1 = int(t0 * FPS), int(t1 * FPS)
            m = sum(mean[f0:f1]) / (f1 - f0)
            moved = sum(1 for x in changed[f0 + 1:f1] if x > 0)
            say("%s %.1f~%.1f초 | %.1f | %d/%d | %d" % (name, t0, t1, m, moved, f1 - f0 - 1, max(changed[f0 + 1:f1])))
            if m < 3.0:
                bad(name + " 구간이 거의 검다")
            # 돈과 로고 구간은 작은 글자만 바뀌어서 이 크기에서는 안 잡힐 수 있다. 숫자만 적고 문제로 치지 않는다
            if moved == 0 and name in ("배치", "카운트다운", "도장", "붕괴"):
                bad(name + " 구간에 움직임이 없다")
        if max(changed) == 0:
            bad("450장이 모두 같은 그림이다")

    # 5. 소리: 묶인 소리와 audio.wav의 0.1초 단위 크기
    code, raw, err = run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-i", movie, "-vn", "-ac", "1", "-ar", "44100",
                          "-f", "s16le", "-"], binary=True)
    if code != 0 or len(raw) < 44100 * 2 * 14:
        bad("묶인 소리를 다시 풀지 못했다")
    elif wav_rms:
        mp4_rms = rms_per_tenth(struct.unpack("<%dh" % (len(raw) // 2), raw[:len(raw) // 2 * 2]), 44100)
        n = min(len(wav_rms), len(mp4_rms))
        worst = max(abs(wav_rms[i] - mp4_rms[i]) for i in range(n))
        loud_wav = sorted(range(n), key=lambda i: -wav_rms[i])[:5]
        loud_mp4 = sorted(range(n), key=lambda i: -mp4_rms[i])[:5]
        say("소리 크기(0.1초 단위): audio.wav와 묶인 소리의 가장 큰 차이 %.4f" % worst)
        say("가장 큰 곳(초): audio.wav %s, 묶인 소리 %s" % (sorted(i / 10.0 for i in loud_wav), sorted(i / 10.0 for i in loud_mp4)))
        say("구간 | audio.wav 평균 크기 | 묶인 소리 평균 크기")
        for name, t0, t1 in PARTS:
            i0, i1 = int(t0 * 10), min(n, int(t1 * 10))
            say("%s | %.4f | %.4f" % (name, sum(wav_rms[i0:i1]) / (i1 - i0), sum(mp4_rms[i0:i1]) / (i1 - i0)))
        if worst > 0.03:
            bad("묶인 소리가 audio.wav와 다르다 (차이 %.4f)" % worst)
        if max(wav_rms[60:66]) < 0.02:
            bad("도장 자리(6.0~6.6초)에 소리가 없다")

    if out:
        shutil.copyfile(movie, os.path.join(out, "replay.mp4"))
        run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", movie, "-vf", "fps=2,scale=320:-2,tile=6x5",
             "-frames:v", "1", "-q:v", "4", os.path.join(out, "sheet.jpg")])
    return finish(out)


def finish(out):
    say("결과: " + ("문제 없음" if not problems else "문제 %d건" % len(problems)))
    if out:
        with open(os.path.join(out, "report.txt"), "w", encoding="utf-8") as f:
            f.write("\n".join(lines) + "\n")
    return 0 if not problems else 1


if __name__ == "__main__":
    sys.exit(main())
