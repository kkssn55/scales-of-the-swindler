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
            return name == null ? null : Named(name);
        }

        static readonly System.Collections.Generic.Dictionary<string, AudioClip> bank =
            new System.Collections.Generic.Dictionary<string, AudioClip>();

        public static AudioClip Named(string name)
        {
            if (bank.TryGetValue(name, out AudioClip found) && found != null) return found;
#if UNITY_WEBGL && !UNITY_EDITOR
            TextAsset web = Resources.Load<TextAsset>("WebCounter/" + name);
            if (web != null) found = Pcm(name, web.bytes);
#endif
            if (found == null) found = Resources.Load<AudioClip>("Counter/" + name);
            if (found != null) bank[name] = found;
            return found;
        }

        // Only the fixed 44-byte, PCM16 WAV layout written by audio.py.
        // Do not interpret downloaded paths or accept arbitrary RIFF chunks.
        public static AudioClip Pcm(string name, byte[] raw)
        {
            if (raw == null || raw.Length < 48 || raw.Length > 1500000) return null;
            int ch = BitConverter.ToUInt16(raw, 22), hz = BitConverter.ToInt32(raw, 24);
            if (BitConverter.ToInt32(raw, 0) != 0x46464952 || BitConverter.ToInt32(raw, 8) != 0x45564157
                || BitConverter.ToInt32(raw, 12) != 0x20746D66 || BitConverter.ToInt32(raw, 16) != 16
                || BitConverter.ToUInt16(raw, 20) != 1 || BitConverter.ToUInt16(raw, 34) != 16
                || BitConverter.ToInt32(raw, 36) != 0x61746164 || BitConverter.ToInt32(raw, 40) != raw.Length - 44
                || (ch != 1 && ch != 2) || (hz != 24000 && hz != 48000) || (raw.Length - 44) % (ch * 2) != 0) return null;
            float[] data = new float[(raw.Length - 44) / 2];
            for (int i = 0; i < data.Length; i++) data[i] = BitConverter.ToInt16(raw, 44 + i * 2) / 32768f;
            var clip = AudioClip.Create(name, data.Length / ch, ch, hz, false);
            if (clip.SetData(data, 0)) return clip;
            UnityEngine.Object.Destroy(clip);
            return null;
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

        AudioClip doorSlide;

        void BeginCounterAudio()
        {
            // Warm the existing in-world cue before the first gesture, including WebGL PCM.
            doorSlide = CounterAudio.Named("paper_slide");
            if (doorSlide != null && doorSlide.loadState == AudioDataLoadState.Unloaded)
                doorSlide.LoadAudioData();
            crowd = Source("Fx Alley");
            crowd.clip = CounterAudio.Named("crowd_murmur_loop");
            crowd.volume = 0f;
            crowd.pitch = 0.89f;
            crowd.loop = true;
            if (crowd.clip != null) crowd.Play();
        }

        void Foley(string name, float gain)
        {
            if (worldSource == null) return;
            AudioClip take = CounterAudio.Named(name);
            if (take != null) worldSource.PlayOneShot(take, gain);
            CaptureDirector.FilmCue(take, gain, 1f);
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
                case PrototypeContent.CoinRoll: return "coin_drop";
                default: return null;
            }
        }

        void RoomSounds(bool entered, float hush)
        {
            bool shop = rc.State == DealState.Maintenance;
            // 장물아비와 수색이 진행되는 동안에만 문 밖 목소리가 가까워진다.
            crowd.volume = Mathf.MoveTowards(crowd.volume, shop ? 0.075f * voiceDip : 0f, PlayerTime.Current.Delta * 0.16f);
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
