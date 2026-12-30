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
from check_voice_play import verify as check_play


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

    def test_cast_uses_supported_sonic_emotions_before_recording(self):
        path = self.temp / 'selected.json'
        for emotion in ('serious', 'hostile', 'calm ', 'CALM', None, 8, []):
            cast = dict(self.approved, lender=dict(self.approved['lender'], emotion=emotion))
            path.write_text(json.dumps(cast), encoding='utf8')
            with self.assertRaisesRegex(ValueError, 'emotion'):
                voice.profiles(path, True)
        for emotion in ('determined', 'skeptical', 'content'):
            cast = dict(self.approved, lender=dict(self.approved['lender'], emotion=emotion))
            path.write_text(json.dumps(cast), encoding='utf8')
            self.assertEqual(cast, voice.profiles(path, True))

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

    def test_cannot_reuse_a_recording_for_two_different_lines(self):
        self.wav(self.short)
        self.wav(self.bark)
        with self.assertRaisesRegex(ValueError, 'Same recording'):
            self.pack([self.short, self.bark])
        self.assertFalse(self.out.exists())

    def test_valid_vorbis_delivery_does_not_get_another_lossy_encode(self):
        self.wav(self.short)
        self.pack([self.short])
        first = self.out / self.short['file']
        self.assertEqual((24000, 1), voice.recording_format(first))
        second = self.temp / 'repacked'
        with redirect_stdout(io.StringIO()):
            voice.build([self.short], self.cast, self.out, second, True, 1)
        other = second / self.short['file']
        args = ['-f', 's16le', 'pipe:1']
        self.assertEqual(voice.media(first, args), voice.media(other, args))

    def test_audition_and_browser_handoff_share_no_private_mapping(self):
        picks = voice.samples(self.rows, self.approved)
        self.assertEqual(len(picks), 18)
        reviewed = self.temp / 'room'
        voice.review(self.rows, self.approved, reviewed, voice.digest(voice.SOURCE.read_bytes()))
        html = (reviewed / 'Listening-Room.html').read_text(encoding='utf8')
        self.assertNotIn('voice_id', html)
        self.assertNotIn(self.approved['lender']['voice_id'], html)
        self.assertIn(self.short['line_id'], html)
        self.assertNotIn('/*CATALOG*/null', html)
        voice.requests(picks, self.approved, 'sonic-3', self.out)
        self.assertEqual(18, len((self.out / 'navi.jsonl').read_text(encoding='utf8').splitlines()))

    def test_live_metadata_contains_only_public_fields(self):
        from argparse import Namespace
        class Defaults:
            model = 'sonic-3'
            build = 'qa-ko'
        spec = voice.reaction_spec(voice.SPEAKERS)
        cast = voice.cast_hash(self.approved)
        for bad in ['http://voice.invalid/v1/voice', 'https://user@voice.invalid/v1/voice',
                    'https://127.0.0.1/v1/voice', 'https://voice-.invalid/v1/voice',
                    'https://voice.invalid/v1/voice?key=unexpected']:
            args = Namespace(model=Defaults.model, build=Defaults.build, out=self.out, endpoint=bad)
            with self.assertRaisesRegex(ValueError, 'Use https'):
                voice.private_profile(spec, self.approved, cast, args)
        args.endpoint = 'https://voice.invalid/v1/voice'
        with redirect_stdout(io.StringIO()):
            voice.private_profile(spec, self.approved, cast, args)
        profile = json.loads((self.out / 'VoiceLive.json').read_text(encoding='utf8'))
        self.assertEqual(list(profile), ['endpoint', 'build', 'revision', 'cast', 'templates'])
        self.assertEqual(profile['cast'], cast)
        self.assertEqual(profile['templates'], spec['revision'])
        self.assertNotIn('voice_id', json.dumps(profile))
        worker = json.loads((self.out / 'worker-profile.json').read_text(encoding='utf8'))
        self.assertEqual(worker['speakers']['lender']['voice_id'], self.approved['lender']['voice_id'])
        args.command = 'talk-config'
        args.out = self.out / 'contest'
        with self.assertRaisesRegex(ValueError, 'Use https'):
            voice.private_profile(spec, self.approved, cast, args)
        args.endpoint = 'https://voice.invalid/v1/boss'
        with redirect_stdout(io.StringIO()):
            voice.private_profile(spec, self.approved, cast, args)
        public = json.loads((args.out / 'BossTalk.json').read_text(encoding='utf8'))
        self.assertEqual(list(public), ['endpoint', 'build', 'revision'])
        self.assertEqual(public['revision'], profile['revision'])
        self.assertFalse((args.out / 'VoiceLive.json').exists())
        self.assertEqual(json.loads((args.out / 'worker-profile.json').read_text(encoding='utf8')), worker)

    def test_sweep_requires_every_verdict_voice_not_just_an_ending(self):
        lines = ['VOICE|pack|qa|installed|' + voice.digest(voice.SOURCE.read_bytes())]
        for deal in range(1, 21):
            boss = voice.SPEAKERS[(deal - 1) // 4]
            for phase, cue in [('DealIntro', boss + '_intro_first'),
                               ('CollapseJudge', boss + '_judge_success')]:
                serial = len(lines)
                row = f'{serial}|{deal}|{phase}|Running|{serial}|{cue}'
                lines.extend([f'VOICE|caption|{row}', f'VOICE|play|{row}|installed|24000|24000|True'])
            lines.append(f'RS|CollapseJudge,{serial},1600,900,1,{deal},Open,Success,None,0,0,0,Running,0,0,0,0,0')
        serial = len(lines)
        row = f'{serial}|20|ActSettlement|Running|{serial}|narrator_ending_paid'
        lines.extend([f'VOICE|caption|{row}', f'VOICE|play|{row}|installed|24000|24000|True',
                      f'RS|ActSettlement,{serial},1600,900,1,20,Open,Success,Paid,0,0,0,Running,0,0,0,0,0'])
        self.assertEqual(check_play(lines, sweep=True)[0]['play_count'], 41)
        with self.assertRaisesRegex(ValueError, 'all 20 judge'):
            check_play([s for s in lines if not (s.startswith('VOICE|play') and
                        '|20|CollapseJudge|' in s)], sweep=True)
        with self.assertRaisesRegex(ValueError, 'twenty successes'):
            check_play([s.replace('20,Open,Success,', '20,Open,Forfeit,') for s in lines], sweep=True)

    def test_log_checker_catches_bell_races_and_rejects_mock_jury_evidence(self):
        header = 'VOICE|pack|qa|installed|' + voice.digest(voice.SOURCE.read_bytes())
        caption = 'VOICE|caption|1|1|Placement|Inspection|1|narrator_tutorial_ready'
        play = 'VOICE|play|2|1|Placement|Inspection|1|narrator_tutorial_ready|installed|48000|24000|True'
        bell = 'VOICE|caption|2|1|Countdown|Inspection|3|lender_inspect_cloth'
        trace = [header, caption, play]
        self.assertEqual(check_play(trace)[0]['play_count'], 1)
        for rows in [trace + [bell], [header, play], trace + [play], trace + [
                'VOICE|live|2|1|start-origin|2501|1'], [header, caption, play.replace('True', 'False')]]:
            with self.assertRaises(ValueError):
                check_play(rows)
        with self.assertRaisesRegex(ValueError, 'Jury'):
            check_play(trace, jury=True)
        safe = [header, caption, bell, 'VOICE|play|3|1|Countdown|Inspection|3|lender_inspect_cloth|installed|18720|24000|True']
        self.assertEqual(check_play(safe)[0]['play_count'], 1)
        with self.assertRaisesRegex(ValueError, 'Duration'):
            check_play(safe[:-1] + [safe[-1].replace('18720', '18721')])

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
