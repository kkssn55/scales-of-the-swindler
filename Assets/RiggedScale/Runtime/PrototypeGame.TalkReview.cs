#if RIGGEDSCALE_COMON && !RIGGEDSCALE_COMON_REHEARSAL && UNITY_STANDALONE
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using RiggedScale.Core;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // Private desktop review only. The reference is the original approved
        // reply, NOT a substitute for recording what the player actually heard.
        // No microphone, system capture, user input or server secrets.
        bool recordReplies;
        string reviewTicket;
        byte[] reviewPcm;
#if RIGGEDSCALE_BOSS_QA || RIGGEDSCALE_VOICE_QA
        const string ReviewKind = "fixture";
#else
        const string ReviewKind = "contest";
#endif

        static string ReviewDigest(byte[] data)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }

        void ClearReview()
        {
            reviewTicket = null;
            reviewPcm = null;
        }

        void WriteReview()
        {
            if (!recordReplies || reviewPcm == null || !ReactionCache.Hex(reviewTicket,32)) return;
            try
            {
                // Only after the ORIGINAL playhead has advanced. Names cannot
                // be set by the server. Never overwrite another recording.
                string id = ReviewDigest(Encoding.UTF8.GetBytes("comon-review-v1\n" + reviewTicket)).Substring(0,32);
                string caption = storyOpen ? storyReply.Caption : talk.Caption;
                int deal = storyOpen ? rc.DealNumber : talk.Snapshot.DealIndex;
                string line = ReviewDigest(Encoding.UTF8.GetBytes("comon-line-v1\n" + reviewTicket + "\n" + caption));
                string audio = ReviewDigest(reviewPcm);
                string root = Path.Combine(Application.persistentDataPath, "COMON-review");
                Directory.CreateDirectory(root);
                string path = Path.Combine(root, ReviewKind + "-" + id + ".wav");
                using (var file = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using (var writer = new BinaryWriter(file))
                {
                    writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                    writer.Write(36 + reviewPcm.Length);
                    writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                    writer.Write(16);
                    writer.Write((ushort)1); // linear PCM
                    writer.Write((ushort)1); // mono
                    writer.Write(Reaction.SampleRate);
                    writer.Write(Reaction.SampleRate * 2);
                    writer.Write((ushort)2);
                    writer.Write((ushort)16);
                    writer.Write(Encoding.ASCII.GetBytes("data"));
                    writer.Write(reviewPcm.Length);
                    writer.Write(reviewPcm);
                }
                Debug.Log("TALK-TAKE|1|" + ReviewKind + "|" + deal + "|" + id + "|" +
                    bossConfig.revision + "|" + line + "|" + audio);
            }
            catch (Exception) { Debug.LogWarning("COMON reply reference unavailable."); }
            finally { ClearReview(); }
        }
    }
}
#endif
