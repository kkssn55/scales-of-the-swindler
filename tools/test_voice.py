"""No credentials or network. ffmpeg is required for conversion tests."""
import io
import json
import struct
import tempfile
import unittest
import wave
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

import voice


class Recordings(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.rows = voice.catalog()
        cls.cast = voice.profiles(voice.VOICE / 'speakers.json')
        cls.approved = {k: dict(v, voice_id=f'12345678-1234-4123-8123-{n:012x}')
                        for n, (k, v) in enumerate(cls.cast.items())}
        cls.bark = next(x for x in cls.rows if x['category'] == 'bark')
        cls.short = next(x for x in cls.rows if x['category'] == 'inspect')

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.temp = Path(folder.name)
        self.input = self.temp / 'in'
        self.out = self.temp / 'pack'
        self.input.mkdir()

    def wav(self, line, ms=350, silence=False):
        path = (self.input / line['file']).with_suffix('.wav')
        path.parent.mkdir(parents=True, exist_ok=True)
        with wave.open(str(path), 'wb') as w:
            w.setparams((1, 2, 24000, 0, 'NONE', 'not compressed'))
            # A short bipolar test pulse train, never a voice asset.
            block = [0] * 24 if silence else [7000] * 12 + [-7000] * 12
            w.writeframes(struct.pack('<24h', *block) * ms)
        return path

    def test_catalog(self):
        voice.generate(self.rows, self.cast, False)
        self.assertEqual((212, 7252, 9), (len(self.rows), sum(len(r['text']) for r in self.rows), len(self.cast)))
        self.assertTrue(all(x['voice_id'] is None for x in self.cast.values()))

    def test_approved_cast_stays_private(self):
        with self.assertRaisesRegex(ValueError, 'Unconfirmed'):
            voice.profiles(voice.VOICE / 'speakers.json', True)
        with self.assertRaisesRegex(ValueError, 'outside Assets'):
            voice.requests(self.rows, self.approved, 'sonic-3', voice.ROOT / 'Assets/private-batch-test')
        voice.requests(self.rows, self.approved, 'sonic-3', self.out)
        cast = voice.profiles(self.out / 'speakers.json', True)
        self.assertEqual(self.approved, cast)
        self.assertEqual(voice.cast_hash(cast), voice.cast_hash(dict(reversed(list(cast.items())))))
        rows = [json.loads(s) for s in (self.out / 'navi.jsonl').read_text(encoding='utf8').splitlines()]
        self.assertEqual(len(self.rows), len(rows))
        for row, req in zip(self.rows, rows):
            body = req['body']
            self.assertEqual(row['text'], body['transcript'])
            self.assertEqual(row['file'][:-4] + '.wav', req['file'])
            self.assertEqual(cast[row['speaker']]['voice_id'], body['voice']['id'])
            self.assertEqual('ko', body['language'])
            self.assertEqual(24000, body['output_format']['sample_rate'])

    def test_reject_long_and_silent_audio(self):
        for line in (self.bark, self.short):
            limit = int(line['max_ms'])
            self.assertEqual(limit, voice.listen(self.wav(line, limit), line)[0])
            with self.assertRaisesRegex(ValueError, 'allowed'):
                voice.listen(self.wav(line, limit + 1), line)
        with self.assertRaisesRegex(ValueError, 'Silence'):
            voice.listen(self.wav(self.short, silence=True), self.short)
        invalid = self.wav(self.short)
        invalid.write_bytes(b'\\x00not-a-wave')
        with self.assertRaisesRegex(ValueError, 'Format'):
            voice.listen(invalid, self.short)

    def pack(self, rows):
        with redirect_stdout(io.StringIO()):
            voice.build(rows, self.cast, self.input, self.out, True, 1)

    def test_pack_is_atomic(self):
        self.wav(self.bark)
        with self.assertRaisesRegex(ValueError, 'Missing 211'):
            self.pack(self.rows)
        self.wav(self.short, 1204)
        with self.assertRaisesRegex(ValueError, 'allowed'):
            self.pack([self.bark, self.short])
        self.assertFalse(self.out.exists())
        self.assertEqual([self.input], list(self.temp.iterdir()))
        self.out.mkdir()
        with self.assertRaisesRegex(ValueError, 'Existing pack'):
            self.pack(self.rows)

    def test_names_duplicates_and_symlinks(self):
        wav = self.wav(self.bark)
        wav.with_suffix('.ogg').write_bytes(b'junk')
        with self.assertRaisesRegex(ValueError, 'Duplicate'):
            self.pack(self.rows)
        incoming = self.temp / 'incoming'
        incoming.mkdir()
        (incoming / 'arbitrary.mp3').write_bytes(b'junk')
        with self.assertRaisesRegex(ValueError, 'Unknown'):
            voice.build(self.rows, self.cast, incoming, self.out, True, 1)
        aliases = self.temp / 'aliases'
        aliases.mkdir()
        (aliases / 'alias').symlink_to(wav)
        with self.assertRaisesRegex(ValueError, 'Unexpected link'):
            voice.build(self.rows, self.cast, aliases, self.out, True, 1)

    def test_qa_never_ships(self):
        self.wav(self.short)
        with patch.object(voice, 'ROOT', self.temp):
            with self.assertRaisesRegex(ValueError, 'QA speech'):
                voice.build([self.short], self.cast, self.input, self.temp / 'Assets/test', True, 1)
        self.pack([self.short])
        with redirect_stdout(io.StringIO()):
            voice.inspect_pack([self.short], self.cast, self.out, True, 1)
        with self.assertRaisesRegex(ValueError, 'Pack type'):
            voice.inspect_pack([self.short], self.cast, self.out, False, 1)
        with self.assertRaisesRegex(ValueError, 'Pack type'):
            voice.inspect_pack([self.short], self.approved, self.out, True, 1)
        (self.out / self.short['file']).write_bytes(b'OggSbroken')
        with self.assertRaisesRegex(ValueError, 'Bad voice'):
            voice.inspect_pack([self.short], self.cast, self.out, True, 1)


if __name__ == '__main__':
    unittest.main()
