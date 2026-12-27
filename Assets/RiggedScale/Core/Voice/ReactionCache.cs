using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RiggedScale.Core
{
    // The installation id never enters a cache key. A change of cast, model or script invalidates old entries.
    public sealed class ReactionCache
    {
        const int Header = 32;
        public const int Capacity = 32;
        readonly string folder;

        public ReactionCache(string parent)
        {
            if (!string.IsNullOrEmpty(parent)) folder = Path.Combine(parent, "VoiceCacheKo1");
        }

        public static bool Hex(string value, int length)
        {
            if (value == null || value.Length != length) return false;
            foreach (char c in value)
                if ((c < '0' || c > '9') && (c < 'a' || c > 'f')) return false;
            return true;
        }

        public static string Key(string revision, Reaction reaction)
        {
            if (reaction == null || !Hex(revision, 64)) return null;
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(revision + "\n" + reaction.Body)))
                    .Replace("-", "").ToLowerInvariant();
        }

        public byte[] Load(string key)
        {
            if (folder == null || !Hex(key, 64)) return null;
            try
            {
                string file = Path.Combine(folder, key + ".pcm");
                var info = new FileInfo(file);
                if (!info.Exists || info.Length > Header + Reaction.MaxBytes || info.Length < Header + 3360) return null;
                using (var reader = new BinaryReader(File.OpenRead(file)))
                {
                    var expected = reader.ReadBytes(Header);
                    var data = reader.ReadBytes((int)info.Length - Header);
                    if (data.Length != info.Length - Header || !Reaction.ValidPcm(data)) return null;
                    using (var hash = SHA256.Create())
                    {
                        var actual = hash.ComputeHash(data);
                        for (int i = 0; i < Header; i++) if (actual[i] != expected[i]) return null;
                    }
                    return data;
                }
            }
            catch (Exception) { return null; } // A read-only or unavailable browser store is just a cache miss.
        }

        public bool Store(string key, byte[] data)
        {
            if (folder == null || !Hex(key, 64) || !Reaction.ValidPcm(data)) return false;
            string part = null;
            try
            {
                var directory = Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, key + ".pcm");
                part = file + ".part";
                using (var writer = new BinaryWriter(File.Create(part)))
                using (var hash = SHA256.Create())
                {
                    writer.Write(hash.ComputeHash(data));
                    writer.Write(data);
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(part, file);
                part = null;
                var files = directory.GetFiles("*.pcm");
                Array.Sort(files, (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
                int remove = files.Length - Capacity;
                foreach (var f in files)
                {
                    if (remove <= 0) break;
                    if (f.Name == key + ".pcm" || !Hex(Path.GetFileNameWithoutExtension(f.Name), 64)) continue;
                    f.Delete();
                    remove--;
                }
                return true;
            }
            catch (Exception) { return false; }
            finally
            {
                try { if (part != null && File.Exists(part)) File.Delete(part); }
                catch (Exception) { /* An incomplete .part is never read. */ }
            }
        }
    }
}
