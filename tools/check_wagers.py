#!/usr/bin/env python3
"""Check a Unity -rs-duel capture directory or its original Actions ZIP."""
import sys
import zipfile
from collections import Counter
from pathlib import Path


def require(valid, reason):
    if not valid:
        raise ValueError(reason)


def verify(root, entry_count=None):
    rows = [s.split("\t") for s in (root / "timeline.tsv").read_text(encoding="utf-8").splitlines()]
    require(rows and rows[-1][1:] == ["shot", "complete"], "incomplete wager film")
    count = int(rows[-1][0])
    require(24 * 30 <= count <= 24 * 60, f"bad film length ({count} frames)")
    if entry_count is not None:
        require(entry_count == count + 2, "expected one JPEG per frame plus two log files")
    marks = Counter(r[2] for r in rows if r[1] == "shot")
    require((marks["Again"], marks["Bell"], marks["Distract"]) == (2, 7, 6), "missing wager or retry")
    sounds = [r[2] for r in rows if r[1] == "sound"]
    require({"collection-gun", "collection-chain"} <= set(sounds), "missing defeat sound")

    frames = [r for r in rows if r[1] == "frame"]
    mix = [r for r in rows if r[1] == "mix"]
    require(len(frames) == len(mix) == count, "missing frame or mix row")
    for n, (image, audio) in enumerate(zip(frames, mix)):
        require(len(image) == 9 and len(audio) == 13, f"unexpected column count at frame {n}")
        require(int(image[0]) == int(audio[0]) == n, f"missing or out-of-order sample at {n}")
        # CaptureDirector.Duel writes State to frame[3] and mix[5].
        # mix[6] is the independent countdown phase (e.g. DealIntro / Inspection).
        require(image[3] == audio[5], f"deal state mismatch at frame {n}")
    require(any(int(r[11]) > 0 for r in mix), "no cloth lifted")
    require(any(int(r[12]) > 0 for r in mix), "no second inspection")
    require({r[2] for r in frames} >= set("12345"), "missing rival")
    falls = Counter(r[7] for r in frames)
    for shot in ("Muzzle", "Abyss"):
        require(falls[shot] >= 80, f"short defeat sequence ({shot})")

    quality = [s.split("[필름 화질]")[-1].split() for s in
               (root / "player.log").read_text(encoding="utf-8", errors="replace").splitlines()
               if "[필름 화질]" in s]
    expected = [[str(n), "1280x720", "단계", "0", "MSAA", "4"] for n in range(0, count, 24)]
    require(quality == expected, "quality or resolution changed")
    for n, r in enumerate(frames):
        data = (root / f"{n:04d}.jpg").read_bytes()
        require(data.startswith(b"\xff\xd8") and data.endswith(b"\xff\xd9"), f"bad JPEG at {n}")
        # During the fade to black only the caption and skip prompt remain.
        require(len(data) > (12000 if r[7] != "None" else 30000), f"short JPEG at {n}")
    print(f"{count} frames at 24 fps, {len(sounds)} sound events, "
          f"Muzzle {falls['Muzzle']}, Abyss {falls['Abyss']}, 1280x720 MSAA 4")


def main(source):
    if source.is_dir():
        verify(source)
        return
    with zipfile.ZipFile(source) as archive:
        entries = archive.infolist()
        require(len(entries) == len(set(archive.namelist())) <= 1442, "unexpected ZIP entries")
        require(sum(e.file_size for e in entries) <= 900_000_000 and
                all(e.file_size <= 8_000_000 for e in entries), "oversized ZIP contents")
        # Read only the known names. No files from the artifact are extracted or run.
        verify(zipfile.Path(archive), len(entries))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit("Usage: python3 tools/check_wagers.py <capture folder or ZIP>")
    main(Path(sys.argv[1]))
