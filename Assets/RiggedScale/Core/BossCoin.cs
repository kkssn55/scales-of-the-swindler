namespace RiggedScale.Core
{
    /// <summary>슬쩍을 두 번 성공하고 성사한 보스의 기념 주화. 번호는 막 순서와 독립된 저장 키다.</summary>
    public readonly struct BossCoin
    {
        public readonly string id, owner, name, reply, tip;
        public readonly int beat;

        BossCoin(string id, string owner, string name, int beat, string reply, string tip)
        {
            this.id = id;
            this.owner = owner;
            this.name = name;
            this.beat = beat;
            this.reply = reply;
            this.tip = tip;
        }

        static readonly BossCoin[] coins =
        {
            new BossCoin(PrototypeContent.MoneylenderId, "고리대금업자", "복리의 고리", 73,
                "내 이자가 어디 갔지?", "납 두 개를 붙여 놓고 천으로 가려라. 금괴는 보여야 한다."),
            new BossCoin(Stage2Content.AppraiserId, "맹인 감정사", "은빛 소리굽쇠", 68,
                "동전 소리가 하나 더 났는데.", "눈으로 보지 않아 금빛 칸이 넓다. 생물이 움직이면 소리로 들킨다."),
            new BossCoin(Stage2Content.CaptainId, "밀수선장", "가라앉은 닻", 79,
                "파도에 쓸려 갔나?", "두 번째 기회가 가장 늦다. 배가 흔들릴 때 저울을 6° 안에 붙들어라."),
            new BossCoin(Stage2Content.ZealotId, "광신도", "꺼진 불꽃", 70,
                "헌금이 모자라는군.", "성화가 천을 태운다. 밀수품이 보이면 거래가 바로 깨진다."),
            new BossCoin(Stage2Content.DevilId, "악마", "계약의 뿔", 76,
                "내 주머니까지 털다니.", "즐겨 쓴 두 수법이 봉인된다. 4막 정산 뒤에 봉인을 뜯을 돈을 남겨라.")
        };

        public static int Count { get { return coins.Length; } }
        public static int FullMask { get { return (1 << Count) - 1; } }
        public static int Index(string id)
        {
            for (int i = 0; i < Count; i++) if (coins[i].id == id) return i;
            return -1;
        }
        public static BossCoin At(int index) { return coins[index]; }
        public static int Mask(string id)
        {
            int i = Index(id);
            return i < 0 ? 0 : 1 << i;
        }
    }
}
