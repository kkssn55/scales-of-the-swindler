"""Check the artwork and sounds packed in our own extracted Unity 6 players.

Usage and dependency versions are in docs/04-counter-production.md.
Do not open arbitrary third-party bundles. This only handles the project's
uncompressed WebGL.data and standalone RiggedScale_Data layouts.
"""
import argparse
import csv
import hashlib
import math
from pathlib import Path
import struct
import wave

import numpy as np
from PIL import Image, ImageChops, ImageStat
import UnityPy
from UnityPy.enums.TextureFormat import TextureFormat
from UnityPy.helpers.MeshHelper import MeshHandler


RESOURCES = Path(__file__).resolve().parents[2] / 'Assets/RiggedScale/Resources'
ART = RESOURCES / 'Showcase'
BANK = RESOURCES / 'Counter'


def require(valid, subject):
    if not valid:
        raise ValueError(str(subject))


def player_files(folder, web):
    if not web:
        return UnityPy.load(str(folder / 'RiggedScale_Data/resources.assets'))
    data = folder / 'Build/WebGL.data'
    with data.open('rb') as f:
        require(f.read(16) == b'UnityWebData1.0\0', data)
        end, = struct.unpack('<I', f.read(4))
        require(end <= data.stat().st_size, data)
        while f.tell() < end:
            pos, size, length = struct.unpack('<III', f.read(12))
            require(length <= end - f.tell(), data)
            if f.read(length) == b'data.unity3d':
                require(end <= pos and pos + size <= data.stat().st_size, data)
                f.seek(pos)
                return UnityPy.load(f.read(size))
    raise ValueError(f'Missing data.unity3d in {data}')


def surface(vertices, faces):
    """Ignore vertex and face order, retain winding, normals and UV seams."""
    points = np.array(vertices, dtype='<f4', order='C')
    require(np.isfinite(points).all(), 'Non-finite vertex')
    points[points == 0] = 0.0  # Normalize negative zero.
    values, inverse = np.unique(points.view('V32').ravel(), return_inverse=True)
    require(faces.min() >= 0 and faces.max() < len(points), 'Index outside mesh')
    triangles = np.asarray(inverse[faces], dtype='<u4')
    for shift in (1, 2):
        alt = np.roll(triangles, -shift, axis=1)
        lower = ((alt[:, 0] < triangles[:, 0]) |
                 ((alt[:, 0] == triangles[:, 0]) & (alt[:, 1] < triangles[:, 1])))
        triangles[lower] = alt[lower]
    rows = np.ascontiguousarray(triangles).view('V12').ravel()
    rows.sort()
    return hashlib.sha256(values.tobytes() + rows.tobytes()).digest()


def geometry(name, packed):
    data = (ART / (name + '.rsprop')).read_bytes()
    magic, count, n = struct.unpack('<4sII', data[:12])
    require(magic == b'RSP2' and 12 + 32 * count + 4 * n == len(data), name)
    vertices = np.frombuffer(data, '<f4', count * 8, 12).reshape(count, 8)
    faces = np.frombuffer(data, '<u4', n, 12 + 32 * count).reshape(-1, 3)
    handler = MeshHandler(packed)
    handler.process()
    actual = np.column_stack([handler.m_Vertices, handler.m_Normals, handler.m_UV0]).astype('<f4')
    indices = np.asarray(handler.get_triangles()[0], dtype='<i4').reshape(-1, 3)
    require(len(packed.m_SubMeshes) == 1 and actual.shape == vertices.shape and
            indices.shape == faces.shape, f'{name} mesh size')
    if np.array_equal(vertices, actual) and np.array_equal(indices, faces):
        message = '정점·삼각형 순서까지 일치'
    else:
        require(surface(vertices, faces) == surface(actual, indices), f'{name} geometry or UVs')
        message = '정점과 삼각형 순서를 제외하고 일치'
    return ['메시', name, '간소화' if name.endswith('Far') else '원형',
            count, n // 3, '', '', '', '', '', '', message]


def texture(name, packed, web):
    color = name.endswith('Map')
    size = (1024 if web else 2048) // (1 if color else 2)
    require(packed.m_Width == packed.m_Height == size, f'{name} texture size')
    require(packed.m_MipCount == int(math.log2(size)) + 1, f'{name} mip chain')
    require(packed.m_ColorSpace == int(color), f'{name} color space')
    with Image.open(ART / (name + '.jpg')) as source:
        ref = source.convert('RGB')
    if web:
        ref = ref.resize((size, size), Image.Resampling.LANCZOS)
    actual = packed.image.convert('RGB')
    # Diagnostic comparison of the decoded top mip. Compression and the
    # WebGL resize kernel are allowed to differ from the reference.
    diff = ImageStat.Stat(ImageChops.difference(ref, actual))
    mae = sum(diff.mean) / 3
    rms = math.sqrt(sum(x * x for x in diff.rms) / 3)
    psnr = 20 * math.log10(255 / max(rms, 1e-6))
    return ['텍스처', name, 'sRGB' if color else '선형', '', '', size, packed.m_MipCount,
            TextureFormat(packed.m_TextureFormat).name, round(mae, 3), round(psnr, 2),
            '', '색상' if color else '표면']


def sound(name, clip, web_bank, web):
    source = BANK / (name + '.wav')
    with wave.open(str(source), 'rb') as f:
        rate, channels = f.getframerate(), f.getnchannels()
        length = f.getnframes() / rate
        require(rate == 24000 and f.getsampwidth() == 2, source)
    if web:
        # The runtime uses this bank instead of the browser's AAC fallback.
        raw = web_bank[name].m_Script
        if isinstance(raw, str):
            raw = raw.encode('utf-8', 'surrogateescape')
        require(raw == source.read_bytes(), f'{name} WebCounter PCM')
        note = 'WebCounter와 준비한 WAV 바이트 일치'
    else:
        require(clip.m_Frequency == rate and clip.m_CompressionFormat == 0 and
                clip.m_Channels == channels and abs(clip.m_Length - length) < 0.0001, name)
        note = 'PCM 주파수·채널·길이 일치'
    return ['소리', name, f'{channels}채널', '', '', '', '', 'PCM16', '', '', rate, note]


def inspect(folder, web):
    env = player_files(folder, web)
    objects = {kind: {} for kind in ('Mesh', 'Texture2D', 'AudioClip', 'TextAsset')}
    for entry in env.objects:
        if entry.assets_file.name != 'resources.assets' or entry.type.name not in objects:
            continue
        obj = entry.read()
        objects[entry.type.name][obj.m_Name] = obj
    meshes = {p.stem for p in ART.glob('*.rsprop')}
    maps = {p.stem for p in ART.glob('*.jpg')}
    clips = {p.stem for p in BANK.glob('*.wav')}
    require((len(meshes), len(maps), len(clips)) == (9, 16, 24), 'Check the source asset list')
    rows = [geometry(n, objects['Mesh'][n]) for n in sorted(meshes)]
    require(sum(row[4] for row in rows if row[2] == '원형') == 309854, 'Detail mesh count')
    rows += [texture(n, objects['Texture2D'][n], web) for n in sorted(maps)]
    rows += [sound(n, objects['AudioClip'][n], objects['TextAsset'], web) for n in sorted(clips)]
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for platform in ['windows', 'linux', 'web']:
        parser.add_argument('--' + platform, type=Path, metavar='PLAYER_FOLDER')
    parser.add_argument('--csv', type=Path, metavar='NEW_FILE')
    args = parser.parse_args()
    rows = [['플랫폼', '분류', '리소스', '종류', '정점 수', '삼각형 수', '가로와 세로 픽셀',
             '밉맵 단계 수', '포맷', 'RGB 평균 절대 차이 (0~255)', 'PSNR (dB)', 'Hz', '대조 결과']]
    for platform in ['windows', 'linux', 'web']:
        folder = getattr(args, platform)
        if folder is None:
            continue
        data = inspect(folder, platform == 'web')
        rows += [[platform] + row for row in data]
        print(platform, 'resources checked:', len(data))
    if len(rows) == 1:
        parser.error('Specify at least one extracted player')
    if args.csv:
        with args.csv.open('x', newline='', encoding='utf-8-sig') as f:
            csv.writer(f).writerows(rows)


if __name__ == '__main__':
    main()
