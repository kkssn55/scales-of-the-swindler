namespace RiggedScale.Core
{
    /// <summary>손의 모양: 테이블에 얹은 손, 위에서 쥔 손(도장, 추), 손가락을 튕기는 손.</summary>
    public enum HandShape { Rest, Grip, Snap }

    /// <summary>
    /// 보스의 오른손과 소매. 왼손은 x를 뒤집어 쓴다. 원점은 손바닥 가운데의 바닥(테이블에 닿는 높이)이고,
    /// 손가락은 −z(플레이어 쪽), 소매는 +z로 0.5쯤 뻗어 어둠 속으로 들어간다.
    /// Grip은 원점 위로 선 손잡이(지름 약 0.02)를 손가락으로 감싼 모양이다: 도장의 손잡이가 원점에서 +y로 지나간다.
    /// </summary>
    public static class HandModels
    {
        public static readonly string[] Bosses = { "moneylender", "appraiser", "captain", "zealot", "devil" };

        public static string Name(string boss, HandShape shape) { return "hand_" + boss + "_" + shape.ToString().ToLowerInvariant(); }

        public static MeshData Build(string boss, HandShape shape)
        {
            return Shapes.Box(0.09f, 0.03f, 0.12f, 0.012f, Paint.Fuzzy(0.4f, 0.3f, 0.25f)).Warp(p => V3.Of(p.x, p.y + 0.015f, p.z));
        }
    }
}
