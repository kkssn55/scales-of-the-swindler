using System.Globalization;
using System.Text;

namespace RiggedScale.Core
{
    /// <summary>
    /// WebGL에서 IndexedDB 반영을 기다리는 동안만 사용하는 한 묶음의 로컬 기록.
    /// 거래가 끝나서 deal이 빈 경우도 한 번의 저장이다. 과거 거래를 되살리면 안 된다.
    /// </summary>
    public struct BrowserSave
    {
        public const int MaxChars = 16384;
        public int revision, seed, best, picture, accessibility, voice;
        public string meta, sound, deal;

        public string ToText()
        {
            // 세 문자열은 각각 쉼표로 구분한 숫자 또는 RS1이다. 한 줄에 하나씩 적는다.
            string body = string.Format(CultureInfo.InvariantCulture, "{0}\n{1}\n{2}\n{3}\n{4}\n{5}\n{6}\n{7}",
                revision, seed, best, picture, accessibility, meta, sound, deal);
            if (voice != 0) body += "\nvoice1=" + voice.ToString(CultureInfo.InvariantCulture);
            return RunController.Checksum(Encoding.UTF8.GetBytes(body)).ToString("X8") + "\n" + body;
        }

        public static bool TryReadNewer(string text, int savedRevision, out BrowserSave pending)
        {
            pending = default;
            if (string.IsNullOrEmpty(text) || text.Length < 10 || text.Length > MaxChars || text[8] != '\n') return false;
            string body = text.Substring(9);
            if (RunController.Checksum(Encoding.UTF8.GetBytes(body)).ToString("X8") != text.Substring(0, 8)) return false;
            string[] parts = body.Split('\n');
            // Old journal entries contain exactly eight fields. A tagged extension cannot be mistaken for a deal.
            int voice = 0;
            if (parts.Length == 9 && (!parts[8].StartsWith("voice1=", System.StringComparison.Ordinal)
                || !Number(parts[8].Substring(7), out voice) || !VoiceSettings.Valid(voice))) return false;
            if ((parts.Length != 8 && parts.Length != 9) || !Number(parts[0], out int revision) || revision <= savedRevision
                || !Number(parts[1], out int seed) || !Number(parts[2], out int best) || best < 0
                || !Number(parts[3], out int picture) || picture < 0 || picture > 2
                || !Number(parts[4], out int flags) || flags < 0 || flags > 3) return false;

            // 기존의 MetaProgress, SoundSettings, ResumeDeal이 각 값의 형식과 게임 규칙을 확인한다.
            pending = new BrowserSave {
                revision = revision, seed = seed, best = best, picture = picture,
                accessibility = flags, voice = voice, meta = parts[5], sound = parts[6], deal = parts[7]
            };
            return true;
        }

        static bool Number(string value, out int n)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
        }
    }
}
