namespace RiggedScale.Core
{
    /// <summary>
    /// 2단계 콘텐츠: 보스 5명과 20거래 (2단계 명세 2.1~2.3).
    /// 액트 1은 1단계의 고리대금업자를 그대로 쓴다. 액트 2~5의 요구치는 명세가 초안이라고 밝힌 값이다.
    /// 보스 추는 2, 1, 0.5, 0.2, 0.1, 0.05 kg 조각으로, 명세 표의 합계와 토크(오차 0.002 kg·m 이내)가 나오게 놓았다.
    /// </summary>
    public static class Stage2Content
    {
        const int A = 0, B = 1, C = 2;

        public const string AppraiserId = "appraiser";
        public const string CaptainId = "captain";
        public const string ZealotId = "zealot";
        public const string DevilId = "devil";

        /// <summary>액트 순서대로의 보스 5명. RunController에 그대로 넘긴다.</summary>
        public static BossDef[] Campaign()
        {
            return new[] { PrototypeContent.Moneylender(), Appraiser(), Captain(), Zealot(), Devil() };
        }

        /// <summary>액트 2. 금괴당 1.05 kg, 121G. 지하실(전차), 청진기, 노출 판정 없음.</summary>
        public static BossDef Appraiser()
        {
            return new BossDef
            {
                id = AppraiserId, displayName = "맹인 감정사",
                env = EnvKind.Basement,
                counter = CounterDef.Stethoscope(),
                noExposure = true, livingMoveAdd = 5, collapseAdd = 30, throwAdd = 20,
                rounds = new[]
                {
                    // R5: 3.15 kg, 0.951 kg·m
                    Round(3, 121, MaintenanceEvent.BasicShop, false,
                        W(2f, B), W(1f, B), W(0.1f, C), W(0.05f, B)),
                    // R6: 4.20 kg, 1.221 kg·m
                    Round(4, 121, MaintenanceEvent.FenceHalfPrice, true,
                        W(2f, B), W(1f, A), W(0.5f, B), W(0.5f, C), W(0.1f, A), W(0.05f, A), W(0.05f, B)),
                    // R7: 5.25 kg, 1.629 kg·m
                    Round(5, 121, MaintenanceEvent.BasicShop, false,
                        W(2f, B), W(2f, C), W(1f, A), W(0.1f, A), W(0.1f, B), W(0.05f, B)),
                    // R8: 6.30 kg, 1.830 kg·m
                    Round(6, 121, MaintenanceEvent.ActSettlement, false,
                        W(2f, A), W(2f, C), W(1f, A), W(1f, B), W(0.2f, B), W(0.1f, B))
                }
            };
        }

        /// <summary>액트 3. 금괴당 1.10 kg, 132G. 밀수선(파도), 나무판, 6° 넘게 흔들리면 +10.</summary>
        public static BossDef Captain()
        {
            return new BossDef
            {
                id = CaptainId, displayName = "밀수선장",
                env = EnvKind.Ship,
                counter = CounterDef.WoodPlank(),
                swingLimitDeg = 6f, swingAdd = 10,
                rounds = new[]
                {
                    // R9: 4.40 kg, 1.320 kg·m
                    Round(4, 132, MaintenanceEvent.Intel, false,
                        W(2f, A), W(2f, C), W(0.2f, A), W(0.2f, C)),
                    // R10: 5.50 kg, 1.599 kg·m
                    Round(5, 132, MaintenanceEvent.FenceHalfPrice, false,
                        W(2f, A), W(2f, C), W(1f, A), W(0.2f, B), W(0.2f, C), W(0.05f, A), W(0.05f, B)),
                    // R11: 6.60 kg, 2.052 kg·m
                    Round(6, 132, MaintenanceEvent.BasicShop, false,
                        W(2f, B), W(2f, C), W(1f, A), W(1f, B), W(0.2f, A), W(0.2f, C), W(0.2f, C)),
                    // R12: 6.60 kg, 1.851 kg·m. 정산 뒤 장물아비에 첩보가 겹친다
                    Round(6, 132, MaintenanceEvent.ActSettlement, true,
                        W(2f, A), W(2f, A), W(2f, C), W(0.2f, A), W(0.2f, B), W(0.1f, B), W(0.05f, B), W(0.05f, C))
                }
            };
        }

        /// <summary>액트 4. 금괴당 1.15 kg, 143G. 성화, 노출된 생물은 개당 +40.</summary>
        public static BossDef Zealot()
        {
            return new BossDef
            {
                id = ZealotId, displayName = "광신도",
                counter = CounterDef.HolyFire(),
                exposedLivingAdd = 40,
                voidOnExposedContraband = true,
                rounds = new[]
                {
                    // R13: 4.60 kg, 1.431 kg·m
                    Round(4, 143, MaintenanceEvent.BasicShop, false,
                        W(2f, B), W(1f, B), W(1f, C), W(0.2f, A), W(0.2f, C), W(0.1f, A), W(0.05f, A), W(0.05f, B)),
                    // R14: 5.75 kg, 1.671 kg·m
                    Round(5, 143, MaintenanceEvent.FenceHalfPrice, false,
                        W(2f, A), W(2f, C), W(1f, A), W(0.5f, B), W(0.1f, B), W(0.1f, C), W(0.05f, B)),
                    // R15: 6.90 kg, 2.070 kg·m
                    Round(6, 143, MaintenanceEvent.Intel, false,
                        W(2f, A), W(2f, B), W(2f, C), W(0.5f, B), W(0.2f, A), W(0.2f, C)),
                    // R16: 8.05 kg, 2.331 kg·m
                    Round(7, 143, MaintenanceEvent.ActSettlement, false,
                        W(2f, A), W(2f, A), W(2f, C), W(1f, B), W(0.5f, C), W(0.2f, B), W(0.2f, C), W(0.1f, A), W(0.05f, B))
                }
            };
        }

        /// <summary>액트 5. 금괴당 1.20 kg, 165G. 시작 봉인, 의심 1.5배, 되감기 +10, 빚 전액 상환.</summary>
        public static BossDef Devil()
        {
            return new BossDef
            {
                id = DevilId, displayName = "악마",
                counter = CounterDef.Seal(),
                suspicionMulPercent = 150, rewindAdd = 10, fullRepay = true,
                failAdd = 30,
                lv1SuspicionAdd = 25,       // 1.5배로 38. 악마는 이어 쓴 수에 유난히 밝다: 신중한 사람도 마지막 막에서는 수를 바꿔야 한다
                rounds = new[]
                {
                    // R17: 6.00 kg, 1.800 kg·m
                    Round(5, 165, MaintenanceEvent.BasicShop, false,
                        W(2f, A), W(2f, B), W(2f, C)),
                    // R18: 7.20 kg, 2.229 kg·m
                    Round(6, 165, MaintenanceEvent.FenceHalfPrice, true,
                        W(2f, B), W(2f, B), W(2f, C), W(1f, A), W(0.1f, C), W(0.05f, B), W(0.05f, C)),
                    // R19: 8.40 kg, 2.442 kg·m
                    Round(7, 165, MaintenanceEvent.BasicShop, false,
                        W(2f, A), W(2f, B), W(2f, C), W(1f, A), W(0.5f, A), W(0.5f, B), W(0.2f, B), W(0.2f, C)),
                    // R20: 9.60 kg, 2.778 kg·m
                    Round(8, 165, MaintenanceEvent.ActSettlement, false,
                        W(2f, A), W(2f, A), W(2f, B), W(2f, C), W(1f, B), W(0.2f, C), W(0.2f, C), W(0.1f, A), W(0.1f, B))
                }
            };
        }

        static BossWeight W(float massKg, int col) { return new BossWeight(massKg, col, 0); }

        /// <summary>추를 넘긴 순서대로 각 열의 가운데 행, 앞 행, 뒤 행에 놓는다. 한 열에 3개까지다.</summary>
        static RoundDef Round(int bars, int payoutPerBarG, MaintenanceEvent eventAfter, bool intelAfter, params BossWeight[] weights)
        {
            int[] used = new int[ScaleGeometry.Columns];
            int[] rowOrder = { 1, 0, 2 };
            for (int i = 0; i < weights.Length; i++)
            {
                int col = weights[i].cell.x;
                if (used[col] >= ScaleGeometry.Rows)
                    throw new System.InvalidOperationException("보스 접시 한 열에 추가 3개를 넘었다");
                weights[i].cell = new Cell2(col, rowOrder[used[col]++]);
            }
            return new RoundDef
            {
                requiredBars = bars, payoutPerBarG = payoutPerBarG,
                eventAfter = eventAfter, intelAfter = intelAfter, weights = weights
            };
        }
    }
}
