using RiggedScale.Core;
using UnityEditor;
using UnityEngine;

namespace RiggedScale.EditorTools
{
    /// <summary>코드에 적힌 1단계 기본값(PrototypeContent)을 ScriptableObject 에셋으로 내보낸다.</summary>
    public static class RiggedScaleMenu
    {
        const string Folder = "Assets/RiggedScale/Data";

        [MenuItem("RiggedScale/기본 데이터 에셋 만들기")]
        public static void CreateDefaultAssets()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/RiggedScale", "Data");

            ItemDef[] items = PrototypeContent.Items();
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

            string bossPath = Folder + "/Boss_moneylender.asset";
            var boss = AssetDatabase.LoadAssetAtPath<BossDataSO>(bossPath);
            if (boss == null)
            {
                boss = ScriptableObject.CreateInstance<BossDataSO>();
                AssetDatabase.CreateAsset(boss, bossPath);
            }
            boss.FromDef(PrototypeContent.Moneylender());
            EditorUtility.SetDirty(boss);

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
            Debug.Log("RiggedScale: " + Folder + "에 소품 6종, 고리대금업자, 런 규칙 에셋을 만들었다.");
        }
    }
}
