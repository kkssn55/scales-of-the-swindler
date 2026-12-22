using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>무엇으로 그리는가. 앞의 넷은 RsLit의 _Kind와 같은 번호다.</summary>
    public enum Skin { Painted, Velvet, Wood, Coin, Textured, Gem, Window }

    /// <summary>어디에 붙어 움직이는가.</summary>
    public enum StageGroup { Room, Beam, BossPan, PlayerPan }

    /// <summary>장면에 놓는 것 하나. mesh는 이름으로 나눠 쓴다: 이름이 같으면 메시도 같다.</summary>
    public sealed class StagePiece
    {
        public readonly string name, mesh;
        public readonly Func<MeshData> build;
        public readonly Skin skin;
        public readonly StageGroup group;
        public readonly Vec3f at;
        public readonly bool casts;

        public StagePiece(string name, string mesh, Func<MeshData> build, Skin skin, StageGroup group, Vec3f at, bool casts = true)
        {
            this.name = name;
            this.mesh = mesh;
            this.build = build;
            this.skin = skin;
            this.group = group;
            this.at = at;
            this.casts = casts;
        }
    }

    /// <summary>방 하나, 테이블 하나, 저울 하나. 유니티와 미리보기(tools/NoirPreview)가 이 표를 같이 읽는다.</summary>
    public static class StagePlan
    {
        public static readonly Vec3f LampAt = new Vec3f(0.02f, 0.560f, -0.020f);       // 갓 아랫면의 가운데
        public static readonly Vec3f BulbAt = new Vec3f(0.02f, 0.612f, -0.020f);       // 빛이 나오는 자리
        public static readonly Vec3f NeonAt = new Vec3f(0.10f, 0.66f, StageGeometry.WindowZ - 0.03f);

        static StagePiece[] pieces;

        public static StagePiece[] Pieces { get { return pieces ?? (pieces = Build()); } }

        static StagePiece[] Build()
        {
            var z = V3.Zero;
            var window = V3.Of(0f, 0f, StageGeometry.WindowZ);
            var list = new List<StagePiece>
            {
                new StagePiece("Table", "table", RoomParts.Table, Skin.Wood, StageGroup.Room, z),
                new StagePiece("Velvet", "velvet", RoomParts.Cloth, Skin.Velvet, StageGroup.Room, z, false),
                new StagePiece("Lamp", "lamp", RoomParts.LampShade, Skin.Painted, StageGroup.Room, LampAt, false),
                new StagePiece("Window Frame", "windowframe", RoomParts.WindowFrame, Skin.Painted, StageGroup.Room, window, false),
                new StagePiece("Wall", "wall", RoomParts.Wall, Skin.Painted, StageGroup.Room, window, false),
                new StagePiece("Window", "window", RoomParts.Pane, Skin.Window, StageGroup.Room, V3.Of(0f, 0f, StageGeometry.WindowZ + 0.03f), false),
                new StagePiece("Curtain L", "curtainL", () => RoomParts.Curtain(-1), Skin.Velvet, StageGroup.Room, window, false),
                new StagePiece("Curtain R", "curtainR", () => RoomParts.Curtain(1), Skin.Velvet, StageGroup.Room, window, false),
                new StagePiece("Neon", "neon", () => RoomParts.NeonSign("Pawn"), Skin.Painted, StageGroup.Room, NeonAt, false),
                new StagePiece("Stand", "stand", BalanceParts.Stand, Skin.Painted, StageGroup.Room, z),
                new StagePiece("Dial Frame", "dial", BalanceParts.DialFrame, Skin.Painted, StageGroup.Room, V3.Of(0f, 0f, ScaleDial.DialZ + 0.010f)),
                new StagePiece("Beam", "beam", BalanceParts.Beam, Skin.Painted, StageGroup.Beam, z),
                new StagePiece("Pan L", "pan", BalanceParts.Pan, Skin.Painted, StageGroup.BossPan, z),
                new StagePiece("Chains L", "chains", BalanceParts.Chains, Skin.Painted, StageGroup.BossPan, z),
                new StagePiece("Pan R", "pan", BalanceParts.Pan, Skin.Painted, StageGroup.PlayerPan, z),
                new StagePiece("Chains R", "chains", BalanceParts.Chains, Skin.Painted, StageGroup.PlayerPan, z),
            };
            return list.ToArray();
        }

        /// <summary>접시 바닥의 가운데 (저울 좌표). 물건의 자리는 여기에 칸의 자리를 더한 것이다.</summary>
        public static Vec3f PanFloor(int side, float thetaDeg)
        {
            return V3.Add(V3.Of(side * ScaleGeometry.PanCenterX, -ScaleGeometry.PanDrop, 0f), StageGeometry.PanShift(side, thetaDeg));
        }
    }
}
