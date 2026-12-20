using RiggedScale.Core;
using UnityEngine;

namespace RiggedScale
{
    /// <summary>런 규칙 (명세 4.4 끝). 복리 35%, 의무 상환 25%, 현금 500G당 1칸·1 kg, 가방 9칸·15 kg.</summary>
    [CreateAssetMenu(menuName = "RiggedScale/Run Rules")]
    public sealed class RunRulesSO : ScriptableObject
    {
        public RunRules rules = new RunRules();
    }
}
