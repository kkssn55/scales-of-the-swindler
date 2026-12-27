#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    public sealed partial class PrototypeGame
    {
        // PlayerPrefs.Save()는 WebGL에서 브라우저의 IndexedDB 트랜잭션을 기다리지 않는다.
        // 마지막 저장 한 건만 같은 경로의 동기 저장소에도 쓴다. 영구본의 번호가 같거나 앞서면 무시한다.
        [DllImport("__Internal")] static extern string RiggedScale_ReadSave(string key, int limit);
        [DllImport("__Internal")] static extern int RiggedScale_WriteSave(string key, string text);

        string RevisionKey => Profile("rigged-scale.revision");
        string BrowserKey => Application.persistentDataPath + "/" + Profile("rigged-scale.pending.v1");
        bool storageWarning;

        void JournalBrowserSave()
        {
            if (!fresh || unlockAllCycles) return;
            var copy = new BrowserSave {
                revision = PlayerPrefs.GetInt(RevisionKey, 0) + 1,
                seed = PlayerPrefs.GetInt(Profile(SeedKey), seed),
                best = PlayerPrefs.GetInt(Profile(RushKey), 0),
                picture = PlayerPrefs.GetInt(PictureKey, 0),
                accessibility = PlayerPrefs.GetInt(AccessibilityKey, 0),
                voice = PlayerPrefs.GetInt(VoiceKey, 0),
                meta = PlayerPrefs.GetString(Profile(MetaKey), ""),
                sound = PlayerPrefs.GetString(SoundKey, ""),
                deal = PlayerPrefs.GetString(Profile(DealKey), "")
            };
            PlayerPrefs.SetInt(RevisionKey, copy.revision);
            if (RiggedScale_WriteSave(BrowserKey, copy.ToText()) == 0 && !storageWarning)
            {
                storageWarning = true;
                view.Say("빠른 저장이 차단됐습니다. 거래 직후 새로고침은 피하세요", true, 6f);
            }
        }

        void RestoreBrowserSave()
        {
            if (!fresh || unlockAllCycles) return;
            string text = RiggedScale_ReadSave(BrowserKey, BrowserSave.MaxChars);
            if (!BrowserSave.TryReadNewer(text, PlayerPrefs.GetInt(RevisionKey, 0), out var copy)) return;
            PlayerPrefs.SetInt(Profile(SeedKey), copy.seed);
            PlayerPrefs.SetInt(Profile(RushKey), copy.best);
            PlayerPrefs.SetInt(PictureKey, copy.picture);
            PlayerPrefs.SetInt(AccessibilityKey, copy.accessibility);
            if (VoiceSettings.Valid(copy.voice)) PlayerPrefs.SetInt(VoiceKey, copy.voice);
            PlayerPrefs.SetString(Profile(MetaKey), copy.meta);
            PlayerPrefs.SetString(SoundKey, copy.sound);
            if (copy.deal.Length == 0) PlayerPrefs.DeleteKey(Profile(DealKey));
            else PlayerPrefs.SetString(Profile(DealKey), copy.deal);
            PlayerPrefs.SetInt(RevisionKey, copy.revision);
            // StartRun이 기록을 검사한 다음 시드와 함께 PlayerPrefs를 저장한다.
        }
    }
}
#endif
