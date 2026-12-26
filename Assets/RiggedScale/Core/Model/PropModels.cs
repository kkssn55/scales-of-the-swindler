using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 보스의 도구와 손. 실제 크기(m)이고, 원점은 저마다 적어 둔 자리다. 보스는 테이블 건너편(+z)에 앉아 플레이어(−z)를 본다.
    /// </summary>
    public static partial class PropModels
    {
        public const string Stamp = "stamp", SealMark = "seal_mark", Contract = "contract", Board = "board", Stethoscope = "stethoscope",
            HeatLamp = "heat_lamp", HolyFire = "holy_fire", CabinLamp = "cabin_lamp", BasementBulb = "basement_bulb", Hanger = "hanger";

        static readonly Dictionary<string, Func<MeshData>> Makers = new Dictionary<string, Func<MeshData>>
        {
            // 도구 (PropModels.Tools.cs)와 불빛 (PropModels.Lamps.cs)
            { Stamp, MakeStamp }, { SealMark, MakeSealMark }, { Contract, MakeContract }, { Board, MakeBoard }, { Stethoscope, MakeStethoscope },
            { HeatLamp, MakeHeatLamp }, { HolyFire, MakeHolyFire }, { CabinLamp, MakeCabinLamp }, { BasementBulb, MakeBasementBulb }, { Hanger, BalanceParts.Hanger },
        };

        static PropModels()
        {
            foreach (string boss in HandModels.Bosses)
                foreach (HandShape shape in new[] { HandShape.Rest, HandShape.Grip, HandShape.Snap })
                {
                    string b = boss;
                    HandShape s = shape;
                    Makers.Add(HandModels.Name(b, s), () => HandModels.Build(b, s));
                }
            foreach (string boss in HandModels.Bosses)
            {
                string b = boss;
                Makers.Add(HandModels.ArmName(b), () => HandModels.Arm(b));
                Makers.Add(BossModels.Name(b), () => BossModels.Build(b));
            }
        }

        public static bool Has(string id) { return Makers.ContainsKey(id); }
        public static IEnumerable<string> Ids { get { return Makers.Keys; } }
        public static MeshData Build(string id) { return Makers[id](); }
    }
}
