using RiggedScale.Core;
using UnityEditor;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    /// <summary>코드에 적힌 기본값(PrototypeContent, Stage2Content)을 ScriptableObject 에셋으로 내보낸다.</summary>
    public static class RiggedScaleMenu
    {
        const string Folder = "Assets/RiggedScale/Data";

        /// <summary>20거래의 기준 해를 찾아 콘솔에 적는다 (2단계 묶음 3). 수치를 바꾼 뒤 풀 수 있는지 볼 때 쓴다.</summary>
        [MenuItem("RiggedScale/기준 해 탐색 (20거래)")]
        public static void SearchReferenceSolutions()
        {
            ItemDef[] catalog = Stage2Items.All();
            BossDef[] acts = Stage2Content.Campaign();
            RunRules rules = PrototypeContent.Rules();
            int deal = 0;
            var sb = new System.Text.StringBuilder("기준 해 탐색 (금괴·납·초중량 납탄·속 빈 추·밑걸이 추만 쓴다)\n");
            for (int a = 0; a < acts.Length; a++)
            {
                for (int r = 0; r < acts[a].rounds.Length; r++)
                {
                    deal++;
                    DealSolution s = SolutionSearch.FindBest(catalog, acts[a], a + 1, r, rules);
                    sb.Append("R").Append(deal).Append(" ").Append(acts[a].displayName).Append(": ");
                    if (s == null) sb.Append("이 범위에는 해가 없다\n");
                    else
                        sb.Append(s.Describe(catalog)).Append(" | 도장 구간 ").Append(s.windowMinDeg.ToString("F2")).Append("° ~ ")
                            .Append(s.windowMaxDeg.ToString("F2")).Append("° | ").Append(s.costG).Append("G, ").Append(s.bagKg.ToString("F2"))
                            .Append(" kg, ").Append(s.bagSlots).Append("칸").Append(s.contraband > 0 ? ", 밀수품 " + s.contraband + "개" : "").Append("\n");
                }
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem("RiggedScale/기본 데이터 에셋 만들기")]
        public static void CreateDefaultAssets()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/RiggedScale", "Data");

            ItemDef[] items = Stage2Items.All();        // 1단계 6종 + 2단계 24종
            for (int i = 0; i < items.Length; i++)
            {
                string path = Folder + "/Item_" + items[i].id + ".asset";
                var so = AssetDatabase.LoadAssetAtPath<ItemDataSO>(path);
                if (so == null)
                {
                    so = ScriptableObject.CreateInstance<ItemDataSO>();
                    AssetDatabase.CreateAsset(so, path);
                }
                so.FromDef(items[i]);
                EditorUtility.SetDirty(so);
            }

            // 액트 순서대로의 보스 5명
            BossDef[] acts = Stage2Content.Campaign();
            for (int i = 0; i < acts.Length; i++)
            {
                string bossPath = Folder + "/Boss_" + (i + 1) + "_" + acts[i].id + ".asset";
                var boss = AssetDatabase.LoadAssetAtPath<BossDataSO>(bossPath);
                if (boss == null)
                {
                    boss = ScriptableObject.CreateInstance<BossDataSO>();
                    AssetDatabase.CreateAsset(boss, bossPath);
                }
                boss.FromDef(acts[i]);
                EditorUtility.SetDirty(boss);
            }

            string rulesPath = Folder + "/RunRules.asset";
            var rules = AssetDatabase.LoadAssetAtPath<RunRulesSO>(rulesPath);
            if (rules == null)
            {
                rules = ScriptableObject.CreateInstance<RunRulesSO>();
                AssetDatabase.CreateAsset(rules, rulesPath);
            }
            rules.rules = PrototypeContent.Rules();
            EditorUtility.SetDirty(rules);

            AssetDatabase.SaveAssets();
            Debug.Log("RiggedScale: " + Folder + "에 소품 6종, 보스 5명, 런 규칙 에셋을 만들었다.");
        }
    }
}
