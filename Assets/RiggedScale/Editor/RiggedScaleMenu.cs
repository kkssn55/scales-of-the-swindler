using RiggedScale.Core;
using UnityEditor;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    /// <summary>코드에 적힌 기본값(PrototypeContent, Stage2Content)을 ScriptableObject 에셋으로 내보낸다.</summary>
    public static class RiggedScaleMenu
    {
        const string Folder = "Assets/RiggedScale/Data";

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
