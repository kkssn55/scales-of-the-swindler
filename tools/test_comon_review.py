"""Private proof checker tests. Fabricated records and non-speech never ship as evidence."""
from hashlib import sha256
from pathlib import Path
import subprocess
import tempfile
import unittest
import wave

from check_comon_review import bind, check, locate, media, numpy, SOURCE
from test_talk_play import PAID
from check_english_offline import audit as offline_audit
from voice import SPEAKERS, catalog
from check_talk_play import ENGLISH_REVISION
from check_english_opening import trace as opening_trace, timing as opening_timing, check as check_opening


def sample(sha='a'*64):
    # Deliberately small bookkeeping fixtures, not a provider or a recording.
    link, rev, cap = '2'*32, ENGLISH_REVISION, '4'*64
    pack = 'VOICE|pack|subtitles|resources|' + sha256(SOURCE.read_bytes()).hexdigest()
    marker = '|'.join(['TALK-TAKE','1','contest','19',link,rev,cap,sha])
    player = [pack,'VOICE|speech|en|'+rev] + PAID.replace('|fixture','|contest').replace('TALK|208', marker+'\nTALK|208').splitlines()
    worker = [
        f'RS-REVIEW|1|provider|turn|{link}|gemini-3.1-flash-lite|demon|19|raise_stake|2|{rev}|{cap}',
        f'RS-REVIEW|1|provider|voice|{link}|sonic-3.6|devil|miss|24000|{rev}|{cap}|{sha}']
    return player,worker


class JuryProof(unittest.TestCase):
    def test_ruling_and_fresh_voice_must_belong_to_the_same_heard_turn(self):
        p,w=sample()
        result,_,_=bind(p,w,19)
        self.assertEqual((result['deal'],result['paidG'],result['actor']),(19,1584,'devil'))
        for old,new in [('provider','fixture'),('devil','captain'),('sonic-3.6','sonic-3'),('miss','hit'),('24000','22050'),
                        ('demon','loan_shark'),('raise_stake|2','raise_stake|1'),('gemini-3.1','gemini-wrong'),
                        ('2'*32,'1'*32),('4'*64,'1'*64),('a'*64,'b'*64)]:
            with self.subTest(old=old),self.assertRaises(ValueError):
                bind(p,[s.replace(old,new) for s in w],19)
        for wrong in (w[:1],[],w+w):
            with self.assertRaises(ValueError):
                bind(p,wrong,19)

    def test_not_a_practice_pack_replay_or_two_unrelated_takes(self):
        p,w=sample()
        take=next(s for s in p if s.startswith('TALK-TAKE'))
        for bad in ([s for s in p if s!=take],p+[take],[s for s in p if s!=take]+[take],
                    [s.replace('|contest','|fixture') for s in p],
                    [s.replace('subtitles','navi') for s in p],
                    [s.replace('|resources|','|installed|') for s in p],
                    [s.replace('24000|24000','23001|24000') for s in p]):
            with self.assertRaises(ValueError):
                bind(bad,w,19)

    def test_triggered_watch_and_paid_stake_are_concrete_examples(self):
        p,w=sample()
        lost=[s.replace('raise_stake|2|none','watch_tag|1|ice').replace('1584','1320') for s in p]
        rows=[s.replace('raise_stake|2','watch_tag|1') for s in w]
        with self.assertRaises(ValueError):
            bind(lost,rows,19)
        hit=[s.replace('watch=0|steps=300|baseG=1320','watch=10|steps=300|baseG=1320') for s in lost]
        self.assertEqual(bind(hit,rows,19)[0]['watch'],10)

    def test_contracted_time_alone_cannot_prove_the_scale_ran_to_the_stamp(self):
        for kind,steps,gold in (('shorten_countdown',270,1320),('extend_countdown',330,1254)):
            p,w=sample()
            rows=[s.replace('raise_stake|2',kind+'|1') for s in w]
            for outcome in ('Forfeit','BarShortage','Voided','Collapse','Unlevel','Success'):
                paid=gold if outcome=='Success' else 0
                lines=[s.replace('raise_stake|2',kind+'|1')
                        .replace('|20|Success|','|20|'+outcome+'|')
                        .replace('steps=300|baseG=1584',f'steps={steps}|baseG={gold}')
                        .replace('nextG=1584',f'nextG={gold}').replace('paidG=1584',f'paidG={paid}')
                        for s in p]
                with self.subTest(kind=kind,outcome=outcome):
                    if outcome in ('Success','Unlevel'):
                        self.assertEqual(bind(lines,rows,19)[0]['steps'],steps)
                    else:
                        with self.assertRaisesRegex(ValueError,'played countdown'):
                            bind(lines,rows,19)

    def test_aac_mixed_video_across_fft_block_boundary_and_original_digest(self):
        np=numpy()
        rng=np.random.default_rng(73)
        # The temporary envelope is noise. Exercise exact alignment through
        # downmix and AAC compression, then prove that unrelated SFX fail.
        raw=(rng.normal(0,2800,24000)*np.hanning(24000)**.25).astype('<i2')
        raw_bytes=raw.tobytes()
        mix=rng.normal(0,750,315000).astype('<i2')
        i=256127
        mix[i:i+len(raw)]+=raw
        p,w=sample(sha256(raw_bytes).hexdigest())
        with tempfile.TemporaryDirectory() as td:
            root=Path(td)
            (root/'player').write_text('\n'.join(p),encoding='utf8')
            (root/'operator').write_text('\n'.join(w),encoding='utf8')
            wavpath=root/('contest-'+'2'*32+'.wav')
            with wave.open(str(wavpath),'wb') as output:
                output.setparams((1,2,24000,0,'NONE',''))
                output.writeframes(raw_bytes)
            path=root/'video.mp4'
            subprocess.run(['ffmpeg','-v','error','-f','lavfi','-i','color=c=black:s=64x48:r=5:d=13',
                            '-f','s16le','-ar','24000','-ac','1','-i','pipe:0','-c:a','aac','-b:a','112k',
                            '-c:v','mpeg4','-threads','1','-shortest',str(path)],input=mix.tobytes(),check=True)
            out=check(root/'player',root/'operator',root,path,19)
            self.assertAlmostEqual(out['audioOffsetSeconds'],i/24000,places=2)
            self.assertNotIn('2'*32,str(out))
            self.assertNotIn('4'*64,str(out))
            wavpath.write_bytes(wavpath.read_bytes()[:-2]+b'\x39\x4a')
            with self.assertRaises(ValueError):
                check(root/'player',root/'operator',root,path,19)
            with self.assertRaises(ValueError):
                media(wavpath)

    def test_silence_lab_tone_unrelated_track_and_cut_reply_are_not_play_evidence(self):
        np=numpy()
        rng=np.random.default_rng(17)
        n=24000
        silent=bytes(n*2)
        tone=(np.sin(np.arange(n)*np.pi/10)*8800).astype('<i2').tobytes()
        reply=rng.normal(0,2000,n).astype('<i2').tobytes()
        other=rng.normal(0,2000,n).astype('<i2').tobytes()
        for src,mix in ((silent,silent),(tone,tone),(reply,silent),(reply,other),
                        (reply,reply[:n]+silent[:n]),(reply,reply[:n])):
            with self.assertRaises(ValueError):
                locate(src,mix)


class OpeningProof(unittest.TestCase):
    # Synthetic unit fixtures are never treated as player evidence.
    def logs(self, samples=24000):
        def state(name, frame):
            return f'RS|{name},{frame},960,540,1,1,Open,None,None,300,0,0,Inspection,0,1,0,1,0|'
        return [
            'VOICE|pack|subtitles|resources|' + sha256(SOURCE.read_bytes()).hexdigest(),
            'VOICE|english-index|124|navi-approved',
            'VOICE|opening|ready', 'TALK-RUN|1|contest',
            state('Cover', 7), 'VOICE|counter-click|8|1',
            'VOICE|caption|8|1|DealIntro|Inspection|1|lender_intro_first',
            f'VOICE|play|8|1|DealIntro|Inspection|1|lender_intro_first|english-intro|{samples}|24000|True',
            state('DealIntro', 8)]

    def test_only_an_approved_same_frame_english_first_click_counts(self):
        lines = self.logs()
        self.assertEqual(opening_trace(lines)['frame'],8)
        for a,b in [('navi-approved','qa-signal'), ('|contest','|fixture'), ('|contest','|practice'),
                    ('|ready','|caption-only'), ('|play|8|','|play|9|'), ('|caption|8|','|caption|7|'),
                    ('english-intro','resources'), ('|True','|False'), ('Cover','Placement'), ('counter-click|8','counter-click|9'), ('counter-click','unused'),
                    ('lender_intro_first','lender_intro_second')]:
            with self.subTest(item=a), self.assertRaises(ValueError):
                opening_trace([line.replace(a,b) for line in lines])
        with self.assertRaises(ValueError):
            opening_trace(lines[:2]+lines[3:5]+[lines[2]]+lines[5:])
        with self.assertRaises(ValueError):
            opening_trace(lines+lines)

    def test_countdown_uses_only_warmed_barks_for_the_right_boss(self):
        lines = self.logs()+[
            'VOICE|caption|35|1|Countdown|Running|2|lender_bark_safe',
            'VOICE|play|35|1|Countdown|Running|2|lender_bark_safe|english-bark|23040|24000|True']
        self.assertEqual(opening_trace(lines)['englishStarts'],2)
        for a,b in [('23040','24001'), ('english-bark','english-file'), ('|play|35','|play|36'),
                    ('lender_bark_safe','devil_bark_safe'), ('|Running|','|Inspection|')]:
            with self.subTest(item=a), self.assertRaises(ValueError):
                opening_trace([line.replace(a,b) for line in lines])

    def test_timing_accounts_for_silence_video_start_and_delayed_replay(self):
        np=numpy()
        noise=np.random.default_rng(372).normal(0,3600,24000*5).astype('<i2')
        noise[:1200]=0
        mix=bytes(2*24000)+noise.tobytes()+bytes(2*48000)
        self.assertEqual(opening_timing(noise.tobytes(), mix, 1000, 125)['onsetDelayMs'],175)
        with self.assertRaises(ValueError):  # live replies still have the stricter 4 s cap
            locate(noise.tobytes(),mix)
        for click,offset in [(500,0),(2150,0),(1000,251),(1000,None),(-1,0)]:
            with self.subTest(click=click,offset=offset), self.assertRaises(ValueError):
                opening_timing(noise.tobytes(),mix,click,offset)
        noise[:2500]=0
        with self.assertRaises(ValueError):
            opening_timing(noise.tobytes(),mix,1000,0)

    def test_read_the_mixed_track_and_reject_late_or_unrelated_opening(self):
        np=numpy()
        rng=np.random.default_rng(1173)
        raw=rng.normal(0,2700,24000).astype('<i2')
        mix=rng.normal(0,390,72000).astype('<i2')
        mix[25200:49200]+=raw
        with tempfile.TemporaryDirectory() as td:
            folder=Path(td)
            log=folder/'player'
            log.write_text('\n'.join(self.logs()),encoding='utf8')
            path=folder/'lender_intro_first.bytes'
            with wave.open(str(path),'wb') as w:
                w.setparams((1,2,24000,0,'NONE',''))
                w.writeframes(raw.tobytes())
            video=folder/'test.mp4'
            subprocess.run(['ffmpeg','-v','error','-f','lavfi','-i','color=c=black:s=64x48:r=10:d=3',
                            '-f','s16le','-ar','24000','-ac','1','-i','pipe:0','-c:a','aac','-b:a','112k',
                            '-c:v','mpeg4','-threads','1','-shortest',str(video)],input=mix.tobytes(),check=True)
            self.assertAlmostEqual(check_opening(log,path,video,1000)['onsetDelayMs'],50,delta=3)
            with self.assertRaises(ValueError):
                check_opening(log,path,video,500)
            path.write_bytes(path.read_bytes()[:44]+rng.normal(0,3200,24000).astype('<i2').tobytes())
            with self.assertRaises(ValueError):
                check_opening(log,path,video,1000)


class OfflineProof(unittest.TestCase):
    # Only an in-memory event fixture. No audio or production manifest is generated.
    def session(self, partial=False):
        entries = {c['line_id']: 12000 for c in catalog() if c['speaker'] in SPEAKERS[:5]}
        if partial:
            entries = {'lender_intro_first': 12000}
        lines = [
            'VOICE|pack|subtitles|resources|' + sha256(SOURCE.read_bytes()).hexdigest(),
            f'VOICE|english-index|{len(entries)}|navi-approved', 'VOICE|opening|ready',
            'TALK-RUN|1|contest', 'RS|Cover,1,960,540,1,1,Open,None,None,300,0,0,Inspection,0,1,0,1,0|',
            'VOICE|counter-click|10|1']
        for d in range(1,21):
            boss = SPEAKERS[(d-1)//4]
            intro = ('first','second','third','last')[(d-1)%4]
            shots = [('DealIntro','Inspection',boss+'_intro_'+intro),
                     ('Countdown','Inspection',boss+'_inspect_cloth'),
                     ('Countdown','Running',boss+'_bark_safe'),
                     ('CollapseJudge','Running',boss+'_judge_success')]
            if d == 20:
                shots.append(('ActSettlement','Running','narrator_ending_paid' if partial else 'devil_ending_release'))
            for i,(screen,phase,cue) in enumerate(shots):
                frame = 10*d+i
                item = f'{frame}|{d}|{screen}|{phase}|{frame}|{cue}'
                lines.append('VOICE|caption|'+item)
                if cue in entries:
                    source = 'english-intro' if frame == 10 else 'english-bark' if i in (1,2) else 'english-file'
                    lines.append(f'VOICE|play|{item}|{source}|12000|24000|True')
                result = 'Success' if i >= 3 else 'None'
                end = 'Paid' if i == 4 else 'None'
                lines.append(f'RS|{screen},{frame},960,540,1,{d},Open,{result},{end},300,0,0,{phase},0,1,0,1,0|')
                if i == 3:
                    lines.append(f'TALK-RECEIPT|{frame}|{d}|Success|none|0|none|watch=0|steps=300|'
                                 'baseG=220|sleightG=0|paidG=220|risk=0')
        return lines,entries

    def test_english_sweep_and_an_explicit_partial_run_are_distinct(self):
        lines,entries = self.session()
        verified = offline_audit(lines,entries)
        self.assertEqual(verified['played'],dict(ending=1,intro=20,inspect=20,judge=20,bark=20))
        self.assertEqual(verified['successfulReceipts'],20)
        lines,entries = self.session(partial=True)
        self.assertEqual(offline_audit(lines,entries,True)['played'],dict(intro=1))
        with self.assertRaises(ValueError):
            offline_audit(lines,entries)

    def test_reject_wrong_pack_fixtures_and_live_dialogue(self):
        lines,entries = self.session()
        for a,b in [('12000|24000','12001|24000'), ('navi-approved','qa-signal'),
                    ('1|contest','1|practice'), ('1|contest','1|fixture'),
                    ('|124|','|123|'), ('|Success|none|','|Success|raise_stake|'),
                    ('devil_ending_release','devil_ending_collect')]:
            with self.subTest(a=a,b=b), self.assertRaises(ValueError):
                offline_audit([s.replace(a,b) for s in lines],entries)
        for more in ['TALK|34|3|sent|0','TALK|35|3|accepted|none|0|none|1',
                     'TALK|35|3|audio-start|12345|24000|6', 'QA_ERROR']:
            with self.subTest(more=more), self.assertRaises(ValueError):
                offline_audit(lines+[more],entries)

    def test_missing_receipt_missing_playback_or_mismatched_file_are_not_an_offline_sweep(self):
        lines,entries = self.session()
        for prefix in ['TALK-RECEIPT|93|9|', 'VOICE|play|120|12|', 'VOICE|play|204|20|']:
            with self.subTest(prefix=prefix), self.assertRaises(ValueError):
                offline_audit([s for s in lines if not s.startswith(prefix)],entries)
        entries['lender_intro_first'] += 1
        with self.assertRaisesRegex(ValueError,'different length'):
            offline_audit(lines,entries)


if __name__ == '__main__':
    unittest.main()
