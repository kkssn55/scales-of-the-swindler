using System;

namespace RiggedScale.Core
{
    /// <summary>되감기 재생용 프레임 (명세 3.6).</summary>
    public struct ItemFrame
    {
        public const byte Hidden = 1;       // 질량 0, 모델만 숨김
        public const byte Exposed = 2;
        public const byte Flipped = 4;      // 역극성
        public const byte Boss = 8;
        public const byte Core = 16;        // 속 아이템의 점: 겉 소품과 같은 자리, 따로 그리지 않는다

        public float mass;
        public Vec3f localPos;
        public byte flags;
    }

    /// <summary>시작할 때 1회 할당한다. 스텝마다 각도와 소품 상태를 기록하고, 되감기는 이 기록을 거꾸로 재생한다.</summary>
    public sealed class RewindBuffer
    {
        public const int MaxItems = 48;     // 보스 추 9 + 나무판 2 + 플레이어 접시 18칸 + 밑걸이 추 + 속 아이템
        readonly float[] thetaDeg = new float[ScaleGeometry.MaxCountdownSteps];
        readonly ItemFrame[] items = new ItemFrame[ScaleGeometry.MaxCountdownSteps * MaxItems];
        public int Count;                   // 기록된 스텝 수
        public int ItemCount;               // 스텝당 소품 수

        public void Clear() { Count = 0; ItemCount = 0; }

        public void Capture(int step, float theta, ScaleModel model)
        {
            if (step < 0 || step >= ScaleGeometry.MaxCountdownSteps) return;
            thetaDeg[step] = theta;
            int n = model.PointCount;
            ItemCount = n;
            int offset = step * MaxItems;
            for (int i = 0; i < n; i++) model.GetFrame(i, out items[offset + i]);
            Count = step + 1;
        }

        public StampReading ReadStamp(int start, float tolerance) =>
            new StampReading(thetaDeg, Count, start, tolerance);

        public float ThetaAt(int step)
        {
            if (Count == 0) return 0f;
            if (step < 0) step = 0;
            if (step >= Count) step = Count - 1;
            return thetaDeg[step];
        }

        public ItemFrame FrameAt(int step, int item)
        {
            if (step < 0) step = 0;
            if (step >= Count) step = Count - 1;
            return items[step * MaxItems + item];
        }
    }

    /// <summary>Countdown 진입 시 1회 저장. t = 0 복원용.</summary>
    [Serializable]
    public sealed class RoundSnapshot
    {
        public PlacedItem[] placed;         // uid, 접시, 칸, 회전, 구형 호환 방향값
        public uint rngState;               // xorshift32 상태
        public RampageRoll[] rolls;         // DealIntro에서 굴린 폭주 결과
        public int rewindLeft;
    }
}
