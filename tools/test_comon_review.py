"""Private proof checker tests. Fabricated records and non-speech never ship as evidence."""
from hashlib import sha256
from pathlib import Path
import subprocess
import tempfile
import unittest
import wave

from check_comon_review import bind, check, locate, media, numpy, SOURCE
from test_talk_play import PAID
from check_talk_play import ENGLISH_REVISION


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


if __name__ == '__main__':
    unittest.main()
