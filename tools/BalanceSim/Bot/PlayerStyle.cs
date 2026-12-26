using RiggedScale.Core;

namespace RiggedScale.Balance
{
    /// <summary>
    /// 노는 사람의 버릇. 빗나갈 확률은 사람을 재서 얻은 값이 아니라 가정이다 (docs/03-balance.md의 민감도 표를 같이 본다).
    /// </summary>
    public sealed class PlayerStyle
    {
        public string name;
        public bool looksAhead;         // 한 거래 더 내다보고 장을 본다
        public bool weighsMoney;        // 현금 자루와 압축 금괴를 저울추로도 쓴다
        public int maxExposed;          // 들킬 소품을 몇 개까지 내놓는가
        public double fear;             // 의심 1%를 몇 G로 치는가
        public double missFirst;        // 첫 시도에 도장 띠를 벗어나게 놓을 확률
        public double missAgain;        // 되감은 뒤에 또 벗어날 확률
        public int[] throws = { };      // 일부러 지는 거래의 번호. 져서 얕보이는 것이 이득인지 볼 때만 쓴다
        public double repairs;          // 닳은 소품을 고칠 확률
        public double lootSense;        // 1이면 전리품의 값을 정확히 안다
        public bool centred;            // 가장 안 흔들리는 자리에 놓는다. 아니면 띠 안의 아무 자리

        // 손과 머리의 시간 (초). 누르기와 끌기는 자판 단위 모형(KLM: 생각 1.35, 가리키기 1.1, 단추 0.1)의 값이다
        public const float Point = 1.3f;        // 가리키기 + 눌렀다 떼기. 하던 일을 이어서 할 때
        public const float Click = 1.35f + Point;       // 생각 + 가리키기 + 눌렀다 떼기
        public const float Again = 0.4f;        // 같은 자리를 한 번 더 누르기
        public const float Drag = 1.35f + 1.1f + 0.1f + 1.1f + 0.1f;    // 생각 + 가리키기 + 누르기 + 가리키기 + 떼기
        public float readScale, readShop, readLoot, readSettlement;     // 저울 앞, 가게, 전리품 석 장, 정산서를 읽는 시간
        public int adjustments;                 // 예측 빔을 보며 고쳐 놓는 횟수

        /// <summary>같은 것을 n개 사는 시간. 금괴와 납은 "채우기" 단추 하나로 다 산다.</summary>
        public static float BuySec(string id, int n)
        {
            return n <= 0 ? 0f : Click + (id == PrototypeContent.FakeGold || id == PrototypeContent.Lead ? 0f : (n - 1) * Again);
        }

        /// <summary>금괴 n개의 속을 채우는 시간. 납은 "납 심기" 단추 하나, 나머지는 소품과 금괴를 번갈아 누른다.</summary>
        public static float PlantSec(string id, int n)
        {
            return n <= 0 ? 0f : id == PrototypeContent.Lead ? Click : Click + Point + (n - 1) * 2 * Point;
        }

        /// <summary>한 거래를 내다보고, 가운데를 맞추고, 거의 빗나가지 않는 사람.</summary>
        public static PlayerStyle Careful()
        {
            return new PlayerStyle
            {
                name = "신중", looksAhead = true, weighsMoney = true, maxExposed = 1, fear = 5,
                missFirst = 0.04, missAgain = 0.04, repairs = 1, lootSense = 1, centred = true,
                readScale = 10f, readShop = 12f, readLoot = 7f, readSettlement = 8f, adjustments = 3
            };
        }

        /// <summary>눈앞의 거래만 보고, 다섯에 둘은 빗나가는 사람.</summary>
        public static PlayerStyle Ordinary()
        {
            return new PlayerStyle
            {
                name = "보통", looksAhead = false, weighsMoney = false, maxExposed = 0, fear = 12,
                missFirst = 0.42, missAgain = 0.55, repairs = 0.5, lootSense = 0.5, centred = false,
                readScale = 6f, readShop = 8f, readLoot = 5f, readSettlement = 5f, adjustments = 1
            };
        }
    }
}
