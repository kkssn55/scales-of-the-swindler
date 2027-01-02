#if !RIGGEDSCALE_COMON_REHEARSAL && (RIGGEDSCALE_COMON || !RIGGEDSCALE_VOICE_QA)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RiggedScale.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        EnglishBossPack englishFiles => director.EnglishRecordings;
#if UNITY_STANDALONE && !UNITY_EDITOR
        bool desktopEnglish;
#endif

        static EnglishBossPack ReadEnglishIndex(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > EnglishBossPack.MaxIndex) return null;
            var pack = JsonUtility.FromJson<EnglishBossPack>(json);
            return pack != null && pack.Validate() ? pack : null;
        }

        // At most ten short clips (under 1 MB of mono float samples). Warm
        // one boss at a time, outside the puzzle, after the entrance click.
        readonly Dictionary<string,AudioClip> shortEnglish = new Dictionary<string,AudioClip>();
        string warmActor;
        int warmVersion;

        void ClearEnglishClips()
        {
            warmVersion++;
            warmActor = null;
            foreach (var clip in shortEnglish.Values) if (clip != null) Destroy(clip);
            shortEnglish.Clear();
        }

        bool CanWarmEnglish => rc != null && rc.boss != null && !view.atDoor && !replaying && !pause.IsPaused &&
            (rc.State == DealState.Placement || rc.State == DealState.DealIntro);

        void PrepareEnglishClips()
        {
            if (englishFiles == null || !CanWarmEnglish) return;
            string actor = Dialogue.Rival(rc);
            if (actor == warmActor) return;
            ClearEnglishClips();
            warmActor = actor;
            if (actor != null) StartCoroutine(WarmEnglish(actor,warmVersion));
        }

        IEnumerator WarmEnglish(string actor, int version)
        {
            yield return null;
            foreach (var take in englishFiles.entries)
            {
                var line = Dialogue.Find(take.id);
                if (line.Speaker != actor || line.LimitMs <= 0 || line.LimitMs > 1000) continue;
                while (version == warmVersion && !CanWarmEnglish) yield return null;
                if (version != warmVersion) yield break;
                byte[] bytes = null;
                yield return ReadEnglishTake(take, -1, data => bytes = data);
                // A bell or act transition may have happened during the read.
                while (version == warmVersion && !CanWarmEnglish) yield return null;
                if (version != warmVersion) yield break;
                var clip = DecodeEnglish(take,bytes);
                if (clip != null) shortEnglish.Add(line.Id,clip);
            }
            if (version == warmVersion && logVoice)
                Debug.Log("VOICE|english-warm|" + actor + "|" + shortEnglish.Count);
        }

        void PlayShortEnglish(VoiceLine line,int serial)
        {
            // If a player rang early, keep the instant subtitle. Never load a
            // file, wait for a network request or play a stale cry in countdown.
            if (shortEnglish.TryGetValue(line.Id,out var clip))
                PlayVoice(line,serial,clip,false,"english-bark");
        }

        IEnumerator PlayEnglishFile(VoiceLine line, int serial)
        {
            var take = englishFiles?.Find(line);
            if (take == null || !VoicePermitted(serial) || line.LimitMs > 0) yield break;
            double start = VoiceNow;
            byte[] bytes = null;
            yield return ReadEnglishTake(take,serial,data => bytes = data);
            if (!VoicePermitted(serial) || !Reaction.OnTime(VoiceNow-start)) yield break;
            var clip = DecodeEnglish(take,bytes);
            if (clip != null) QueueVoice(line,serial,clip,true,"english-file");
        }

        IEnumerator ReadEnglishTake(EnglishBossPack.Take take, int serial, Action<byte[]> accept)
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            if (desktopEnglish)
            {
                string file = LocalTake(take);
                if (file == null) yield break;
                using (var task = UnityWebRequest.Get(file))
                {
                    if (serial >= 0) pendingFile = task;
                    yield return task.SendWebRequest();
                    if (pendingFile == task) pendingFile = null;
                    if (task.result == UnityWebRequest.Result.Success) accept(task.downloadHandler.data);
                }
            }
            else
#endif
            {
                var task = Resources.LoadAsync<TextAsset>(take.Path);
                yield return task;
                if (task.asset is TextAsset asset)
                {
                    accept(asset.bytes);
                    Resources.UnloadAsset(asset);
                }
            }
        }

#if UNITY_STANDALONE && !UNITY_EDITOR
        static string LocalTake(EnglishBossPack.Take take)
        {
            try
            {
                var path = new FileInfo(Path.Combine(Application.streamingAssetsPath, take.Path + ".bytes"));
                if (!path.Exists || path.Length != take.Bytes) return null;
                var uri = new Uri(path.FullName);
                return uri.IsFile && !uri.IsUnc ? uri.AbsoluteUri : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
#endif

        AudioClip DecodeEnglish(EnglishBossPack.Take take, byte[] wav)
        {
            AudioClip clip = null;
            try
            {
                var pcm = Reaction.Decode(take.Read(wav));
                if (pcm == null) return null;
                clip = AudioClip.Create(take.id, pcm.Length, 1, Reaction.SampleRate, false);
                if (clip != null && clip.SetData(pcm,0)) return clip;
            }
            catch (Exception e)
            {
                if (logVoice) Debug.Log("VOICE|english-error|" + e.GetType().Name);
            }
            if (clip != null) Destroy(clip);
            return null;
        }
    }
}
#endif
