using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 소품의 모델. 실제 크기(m)로, 놓이는 상자의 가운데를 원점으로 만든다. 앞(플레이어 쪽)은 −z, 위는 +y다.
    /// 화면은 앞쪽 위에서 24~35° 내려다보므로 앞면과 윗면이 잘 보여야 한다. 물건 하나가 화면에서 60~90픽셀이라,
    /// 잔 무늬보다 윤곽과 큰 덩어리로 알아보게 만든다. 그리는 쪽은 물건의 크기로 나눈 메시(Unit)를 쓴다.
    /// </summary>
    public static partial class ItemModels
    {
        public const string Cash = "cash", CompressedGold = "compressed_gold", BossWeight = "boss_weight";

        const float Gap = 0.008f;                       // 칸 사이의 틈
        public const float ItemHeight = 0.036f, CoverHeight = 0.003f;

        /// <summary>소품이 차지하는 상자 (m). 화면의 물건 크기(localScale)와 같다. 덮개는 천의 두께, 밑걸이 추는 매달린 추의 크기.</summary>
        public static Vec3f BoxOf(ItemDef def)
        {
            const float cell = ScaleGeometry.CellSize;
            if (def.IsCover) return V3.Of(def.coverSize.x * cell + 0.004f, CoverHeight, def.coverSize.y * cell + 0.004f);
            if (def.id == Stage2Items.UnderWeight) return V3.Of(0.034f, 0.06f, 0.034f);
            return V3.Of(def.panSize.x * cell - Gap, ItemHeight + (def.tall ? ScaleGeometry.LayerHeight : 0f), def.panSize.y * cell - Gap);
        }

        static readonly Dictionary<string, Func<MeshData>> Makers = new Dictionary<string, Func<MeshData>>
        {
            // 금과 추 (ItemModels.Metal.cs)
            { PrototypeContent.FakeGold, FakeGold }, { Stage2Items.BigGold, BigGold }, { CompressedGold, PressedGold },
            { PrototypeContent.Lead, Lead }, { Stage2Items.LeadShot, LeadShot }, { Stage2Items.HollowWeight, HollowWeight },
            { Stage2Items.Ghost, GhostWeight }, { Stage2Items.UnderWeight, UnderWeight }, { BossWeight, RealWeight },
            { Stage2Items.IronPlate, IronPlate }, { Stage2Items.HotIron, HotIron },
            // 위조품 (ItemModels.Forgery.cs)
            { PrototypeContent.CoinRoll, CoinRoll }, { Stage2Items.TinPlate, TinPlate }, { Stage2Items.GiltLeaf, GiltLeaf }, { Stage2Items.StampDie, StampDie }, { Stage2Items.FalseBase, FalseBase },
            // 자석과 장치 (ItemModels.Devices.cs)
            { PrototypeContent.Magnet, Magnet }, { Stage2Items.Electromagnet, Electromagnet }, { Stage2Items.RepelMagnet, RepelMagnet },
            { Stage2Items.MilitaryMagnet, MilitaryMagnet }, { Stage2Items.Drill, Drill }, { Stage2Items.C4, C4 },
            // 얼음과 약품 (ItemModels.Chemicals.cs)
            { PrototypeContent.Ice, Ice }, { Stage2Items.DryIce, DryIce }, { Stage2Items.Coolant, Coolant }, { Stage2Items.Gunpowder, Gunpowder },
            { Stage2Items.Acid, Acid }, { Stage2Items.Smoke, Smoke }, { Stage2Items.Polish, Polish }, { Stage2Items.Sponge, Sponge },
            // 천과 자루 (ItemModels.Cloths.cs)
            { PrototypeContent.Cloth, Cloth }, { Stage2Items.Rug, Rug }, { Cash, CashSack },
        };

        public static bool Has(string id) { return Makers.ContainsKey(id); }
        public static IEnumerable<string> Ids { get { return Makers.Keys; } }

        /// <summary>실제 크기의 모델.</summary>
        public static MeshData Build(string id)
        {
            Func<MeshData> make;
            return Makers.TryGetValue(id, out make) ? make() : Shapes.Box(0.052f, ItemHeight, 0.052f, 0.004f, Paint.White.Tinted(1f));
        }

        /// <summary>크기 box로 그릴 때 실제 크기가 되는 모델.</summary>
        public static MeshData Unit(string id, Vec3f box) { return Build(id).ToUnit(box); }
    }
}
