using System;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    // 소리의 출처만 바꾼다. 심박, 삐걱임, 도장을 내는 스텝과 무음 구간은 기존 판정에 맞춘다.
    public static class CounterAudio
    {
        public static string Take(FxSound cue)
        {
            switch (cue)
            {
                case FxSound.Heartbeat: return "heartbeat_tension_loop";
                case FxSound.StampImpact: return "stamp_hit";
                case FxSound.BeamCreak: return "scale_tilt_creak";
                case FxSound.WeightDown: return "gold_bar_thud";
                case FxSound.Win: return "deal_accept";
                case FxSound.Perfect: return "success_chime";
                case FxSound.Fail: return "deal_reject";
                case FxSound.Coin: return "coin_drop";
                case FxSound.Buy: return "cash_count";
                case FxSound.LockOn: return "scale_balance_click";
                case FxSound.Loot: return "paper_slide";
                case FxSound.Room: return "market_ambience_loop";
                default: return null;
            }
        }

        public static AudioClip Clip(FxSound cue)
        {
            string name = Take(cue);
            return name == null ? null : Resources.Load<AudioClip>("Counter/" + name);
        }

        // 오프라인 영상과 게임 속 리플레이도 같은 원본을 쓴다. Unity의 GetData는 원본 주파수를 유지한다.
        static float[] ReplaySound(FxSound cue)
        {
            AudioClip clip = Clip(cue);
            if (clip == null || clip.samples < 2 || clip.frequency <= 0 || clip.channels != 1)
                return FxSynth.Make(cue);
            float[] input = new float[clip.samples];
            if (!clip.GetData(input, 0)) return FxSynth.Make(cue);
            if (clip.frequency == FxSynth.SampleRate) return input;
            float[] samples = new float[(int)((long)input.Length * FxSynth.SampleRate / clip.frequency)];
            for (int i = 0; i < samples.Length; i++)
            {
                double x = (double)i * clip.frequency / FxSynth.SampleRate;
                int a = (int)x, b = Math.Min(a + 1, input.Length - 1);
                samples[i] = input[a] + (input[b] - input[a]) * (float)(x - a);
            }
            return samples;
        }

        public static float[] Replay(ReplayClip clip)
        {
            float scale;
            return ReplayAudio.Mix(clip, out scale, ReplaySound);
        }
    }

    public sealed partial class PrototypeGame
    {
        AudioSource crowd;
        MaintenancePhase audioPhase;
        EndingPhase audioEnding;
        float nextFoley;

        void BeginCounterAudio()
        {
            crowd = Source("Fx Alley");
            crowd.clip = Resources.Load<AudioClip>("Counter/crowd_murmur_loop");
            crowd.volume = 0f;
            crowd.pitch = 0.89f;
            crowd.loop = true;
            if (crowd.clip != null) crowd.Play();
        }

        void Foley(string name, float gain)
        {
            if (worldSource == null) return;
            AudioClip take = Resources.Load<AudioClip>("Counter/" + name);
            if (take != null) worldSource.PlayOneShot(take, gain);
        }

        static string ItemSound(string id)
        {
            switch (id)
            {
                case PrototypeContent.FakeGold:
                case Stage2Items.BigGold: return "gold_bar_thud";
                case PrototypeContent.Magnet:
                case Stage2Items.Electromagnet:
                case Stage2Items.RepelMagnet:
                case Stage2Items.MilitaryMagnet: return "magnet_click";
                case PrototypeContent.Rat: return "mouse_squeak";
                default: return null;
            }
        }

        void RoomSounds(bool entered, float hush)
        {
            bool shop = rc.State == DealState.Maintenance;
            // 장물아비와 수색이 진행되는 동안에만 문 밖 목소리가 가까워진다.
            crowd.volume = Mathf.MoveTowards(crowd.volume, shop ? 0.075f : 0f, Time.unscaledDeltaTime * 0.16f);
            crowd.mute = hush <= 0f || pause.IsPaused;
            if (entered && fxSeen && fxState == DealState.Maintenance && !shop)
                Foley("drawer_close", 0.48f);
            if (shop && (entered || rc.MaintPhase != audioPhase))
            {
                if (rc.MaintPhase == MaintenancePhase.Open) Foley("drawer_open", 0.52f);
                else if (rc.MaintPhase == MaintenancePhase.Tidy)
                    Foley(rc.InspectorSearch ? "inspector_whistle" : "bag_search", 0.63f);
                else if (rc.MaintPhase == MaintenancePhase.SearchResult && rc.LastSearch != null && rc.LastSearch.score > 0)
                    Foley("contraband_alert", 0.64f);
            }
            if (entered && rc.State == DealState.RunOver) Foley("fail_buzzer", 0.54f);
            if (rc.State == DealState.TrueEnding && rc.Ending == EndingPhase.Card && audioEnding != EndingPhase.Card)
                Foley("true_ending_fanfare", 0.76f);
            audioEnding = rc.Ending;
            audioPhase = rc.MaintPhase;
        }
    }
}
