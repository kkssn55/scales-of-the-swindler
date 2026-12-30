import unittest
from check_talk_play import ENGLISH_REVISION, verify

PAID = """TALK-RUN|1|fixture
TALK-RECEIPT|132|19|Success|none|0|none|watch=0|steps=300|baseG=1155|sleightG=0|paidG=1155|risk=76
TALK|133|19|open|demon|contest|ice|uses=3|prior=None|0
TALK|146|19|sent|0
TALK|159|19|accepted|raise_stake|2|none|pleased|nextG=1584|pledge=none|260
TALK|159|19|caption-drawn|312
TALK|161|19|audio-start|24000|24000|448
TALK|162|19|audio-progress|1000|513
TALK|208|19|close|Answered|4892
TALK-RECEIPT|407|20|Success|raise_stake|2|none|watch=0|steps=300|baseG=1584|sleightG=0|paidG=1584|risk=93"""
OFFLINE = """TALK-RUN|1|contest
TALK-RECEIPT|45|1|Success|none|0|none|watch=0|steps=300|baseG=180|sleightG=40|paidG=220|risk=0
TALK|66|1|open|loan_shark|contest|conceal|uses=1|prior=None|0
TALK|120|1|sent|0
TALK|151|1|fallback|lender_judge_success|caption|2520
TALK|151|1|unavailable|2520
TALK|151|1|fallback-drawn|2596
TALK|167|1|close|Unavailable|3491"""


class TalkProof(unittest.TestCase):
    def invalid(self, text, **flags):
        with self.assertRaises(ValueError):
            verify(text.splitlines(), **flags)

    def test_allow_pausing_invitations_only_when_the_boss_did_not_answer(self):
        event = 'TALK|157|1|questions-manual|3139'
        paused = OFFLINE.replace('TALK|167', event+'\nTALK|167')
        self.assertTrue(verify(paused.splitlines())['exchanges'][0]['manualOnly'])
        self.invalid(paused.replace('|unavailable|2520','|questions-auto|2520'))
        self.invalid(PAID.replace('audio-progress|1000','questions-manual'))

    def test_credit(self):
        report = verify(PAID.splitlines(), True, True)
        self.assertEqual(report['playedDeals'],[19])
        self.assertEqual(report['changedReceipts'],[20])
        self.assertEqual(report['receipts'][1]['paidG'],1584)
        self.assertEqual(report['edition'],'fixture')
        self.invalid(PAID,review=True)

    def test_require_caption_and_movement(self):
        for row in ('caption-drawn','audio-progress'):
            text = '\n'.join(line for line in PAID.splitlines() if row not in line)
            self.assertEqual(verify(text.splitlines())['playedDeals'],[])
            self.invalid(text,require_audio=True)
        self.invalid(PAID.replace('audio-progress|1000','audio-progress|0'))
        self.invalid(PAID.replace('audio-progress|1000','audio-progress|24001'))

    def test_deferred_and_oversized_audio(self):
        self.invalid(PAID.replace('|448','|2501'))
        self.invalid(PAID.replace('|260','|2501'))
        self.invalid(PAID.replace('24000|24000','96001|24000'))
        self.invalid(PAID.replace('|pleased|','|capped|'))
        missed = PAID.replace('audio-start|24000|24000|448','audio-unavailable|2580')
        missed = '\n'.join(line for line in missed.splitlines() if 'audio-progress' not in line)
        self.assertTrue(verify(missed.splitlines(),require_terms=True)['exchanges'][0]['audioMiss'])
        self.invalid(missed,require_audio=True)

    def test_contract_must_have_been_used(self):
        self.invalid(PAID.replace('paidG=1584','paidG=1320'))
        self.invalid(PAID.replace('nextG=1584','nextG=1320'))
        self.invalid(PAID.replace('baseG=1584','baseG=1320'))
        self.invalid(PAID.replace('steps=300','steps=330'))
        self.invalid(PAID.replace('raise_stake|2','raise_stake|3'))
        self.invalid(PAID.rsplit('\n',1)[0],require_terms=True)
        watch = PAID.replace('raise_stake|2|none','watch_tag|1|ice').replace('1584','1320')
        watch = watch.replace('watch=0|steps=300|baseG=1320','watch=10|steps=300|baseG=1320')
        self.assertEqual(verify(watch.splitlines())['receipts'][1]['watchGained'],10)
        self.invalid(watch.replace('watch=10','watch=20'))

    def test_an_optional_replay_is_never_counted_as_a_new_or_on_time_reply(self):
        repeat = 'TALK|180|19|audio-replay|3126\nTALK|182|19|audio-replay-progress|701|3158\n'
        recorded = PAID.replace('TALK|208',repeat+'TALK|208')
        turn = verify(recorded.splitlines(),require_audio=True)['exchanges'][0]
        self.assertEqual((turn['startMs'],turn['playhead']),(448,1000))
        self.assertEqual(turn['replays'],[dict(startMs=3126,playhead=701)])
        only_replay = recorded.replace('TALK|162|19|audio-progress|1000|513\n','')
        self.invalid(only_replay,require_audio=True)
        self.invalid(only_replay.replace('audio-replay-progress','audio-progress'))
        self.invalid(recorded.replace('TALK|180|19|audio-replay|3126\n',''))
        self.invalid(recorded.replace('TALK|161|19|audio-start|24000|24000|448\n',''))
        self.invalid(recorded.replace('audio-progress|1000','audio-progress|479'))

    def test_decline_and_failure(self):
        t = verify(OFFLINE.splitlines())['exchanges'][0]
        self.assertEqual(t['state'],'Unavailable')
        self.assertEqual(t['fallback'],'caption')
        declined = OFFLINE.split('TALK|120')[0]+'TALK|126|1|close|Writing|0'
        self.assertEqual(verify(declined.splitlines())['exchanges'][0]['state'],'Writing')
        self.invalid(OFFLINE,require_terms=True)
        self.invalid(OFFLINE,require_audio=True)

    def test_no_duplicate_open_or_returned_chat_text(self):
        self.invalid(PAID.replace('TALK|146','TALK|145|19|sent|0\nTALK|146'))
        self.invalid(PAID.replace('TALK|146','TALK|146|19|open|demon|contest|ice|uses=3|prior=None|0\nTALK|146'))
        self.invalid(PAID.replace('TALK|146','TALK|146|20|sent|0\nTALK|146'))
        self.invalid(PAID.replace('TALK-RUN|1|fixture',''))
        self.invalid(PAID.replace('close|Answered','close|Unavailable'))
        with self.assertRaises(ValueError) as exc:
            verify(PAID.replace('sent','sent|방금한말').splitlines())
        self.assertNotIn('방금한말',str(exc.exception))

    def test_only_english_contest_session_can_enter_manual_review(self):
        pack = 'VOICE|pack|subtitles|resources|'+'a'*64+'\n'
        pack += 'VOICE|speech|en|'+ENGLISH_REVISION+'\n'
        self.invalid(pack+PAID,review=True)
        marker = pack+PAID.replace('|fixture','|contest')
        self.assertTrue(verify(marker.splitlines(),review=True)['englishProfile'])
        for old,new in [('subtitles','navi'),('subtitles','qa'),('speech|en','speech|ko'),(ENGLISH_REVISION,'0'*64)]:
            self.invalid(marker.replace(old,new),review=True)
        self.invalid(pack+marker,review=True)
        self.invalid(marker.replace('resources','installed'),review=True)


if __name__ == '__main__':
    unittest.main()
