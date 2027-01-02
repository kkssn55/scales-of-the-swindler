using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 회차 진행 (2단계 명세 3.1). 런이 끝날 때 Record로 갱신하고, Unity 쪽이 ToText/FromText로 저장한다.
    /// </summary>
    [Serializable]
    public sealed class MetaProgress
    {
        public bool cycle1Cleared;      // 1회차에서 R20 전액 상환: 직군과 2회차(감찰관)가 열린다
        public bool cycle2Cleared;      // 2회차에서 감찰관 수색 2회를 통과하고 R20 전액 상환: 3회차(진엔딩)가 열린다
        public bool trueEndingSeen;
        public int clears;              // 클리어한 런 수
        public int combos;              // 수법 장부에 적힌 수법 (Combo의 비트)
        public int bestStreak;          // 가장 길었던 기세
        public int seenFates;
        public int bossCoins;           // BossCoin 순서대로 한 비트씩. 현금이나 금괴로 취급하지 않는다.
        public int bestPoints;          // 한 판의 가장 높은 점수

        /// <summary>고를 수 있는 가장 높은 회차 (1~3).</summary>
        public int HighestCycle { get { return cycle2Cleared ? 3 : (cycle1Cleared ? 2 : 1); } }
        public bool JobsUnlocked { get { return cycle1Cleared; } }

        /// <summary>끝난 런을 기록한다. 바뀐 것이 있으면 true.</summary>
        public bool Record(RunController rc)
        {
            bool changed = false;
            if (rc.Summary.points > bestPoints) { bestPoints = rc.Summary.points; changed = true; }
            if (rc.EndingReached && !trueEndingSeen) { trueEndingSeen = true; changed = true; }
            if (!rc.RunCleared) return changed;
            clears++;
            if (!cycle1Cleared) cycle1Cleared = true;
            if (rc.Cycle >= 2 && rc.InspectorPasses >= rc.rules.inspectorActs.Length) cycle2Cleared = true;
            return true;
        }

        /// <summary>거래마다: 새로 찾은 수법과 가장 긴 기세를 적는다. 바뀐 것이 있으면 true.</summary>
        public bool Note(RunController rc)
        {
            int all = combos | (int)rc.KnownCombos, best = Math.Max(bestStreak, rc.Streak);
            int coins = bossCoins | (rc.BossCoins & BossCoin.FullMask);
            if (all == combos && best == bestStreak && coins == bossCoins) return false;
            bossCoins = coins;
            combos = all;
            bestStreak = best;
            return true;
        }

        public string ToText()
        {
            return (cycle1Cleared ? "1" : "0") + "," + (cycle2Cleared ? "1" : "0") + "," + (trueEndingSeen ? "1" : "0") + "," + clears
                + "," + combos + "," + bestStreak + "," + bestPoints + "," + seenFates + "," + bossCoins;
        }

        public static MetaProgress FromText(string text)
        {
            var m = new MetaProgress();
            if (string.IsNullOrEmpty(text)) return m;
            string[] p = text.Split(',');
            if (p.Length > 0) m.cycle1Cleared = p[0] == "1";
            if (p.Length > 1) m.cycle2Cleared = p[1] == "1" && m.cycle1Cleared;
            if (p.Length > 2) m.trueEndingSeen = p[2] == "1";
            int n;
            if (p.Length > 3 && int.TryParse(p[3], out n) && n >= 0) m.clears = n;
            if (p.Length > 4 && int.TryParse(p[4], out n) && n >= 0) m.combos = n & ((1 << Combos.Count) - 1);
            if (p.Length > 5 && int.TryParse(p[5], out n) && n >= 0) m.bestStreak = n;
            if (p.Length > 6 && int.TryParse(p[6], out n) && n >= 0) m.bestPoints = n;
            if (p.Length > 7 && int.TryParse(p[7], out n) && n >= 0) m.seenFates = n & 15;
            if (p.Length > 8 && int.TryParse(p[8], out n) && n >= 0) m.bossCoins = n & BossCoin.FullMask;
            // The previous seven-field save already proved these two outcomes.
            if (m.cycle1Cleared) m.seenFates |= 1;
            if (m.trueEndingSeen) m.seenFates |= 8;
            return m;
        }

        public bool NoteFate(Fate fate)
        {
            if (fate < Fate.Paid || fate > Fate.Free) return false;
            int before = seenFates;
            seenFates |= 1 << ((int)fate - 1);
            return seenFates != before;
        }
    }

    /// <summary>진엔딩 시퀀스의 단계 (2단계 명세 3.3).</summary>
    public enum EndingPhase { None, Drop, Blast, Retreat, Card }

    /// <summary>
    /// 다회차 (2단계 명세 2.6, 3.1, 3.3): 회차, 감찰관의 전체 수색, 진엔딩.
    /// 회차는 StartRun 전에 SetCycle로 정한다. 정하지 않으면 1회차다.
    /// </summary>
    public sealed partial class RunController
    {
        /// <summary>회차 (1부터). 2회차부터 감찰관, 3회차부터 진엔딩이 열린다.</summary>
        public int Cycle { get; private set; } = 1;
        public bool InspectorOn { get { return Cycle >= 2; } }
        public bool TrueEndingOn { get { return Cycle >= 3; } }

        public int InspectorVisits { get; private set; }
        public int InspectorPasses { get; private set; }    // 0점으로 통과한 횟수
        public bool Arrested { get; private set; }

        /// <summary>마지막 보스에게 전액 상환했고 체포되지 않았다. 데모는 클리어로 치지 않는다.</summary>
        public bool RunCleared { get { return Settlement != null && Settlement.cleared && Settlement.fullRepay && !Arrested && !rules.demo; } }

        int inspectorMask;          // 이 액트의 정산 뒤 감찰관이 열 두 줄 (줄 번호 비트). 0이면 아직 정하지 않았다
        int inspectorKnownMask;     // 플레이어가 아는 줄
        bool tidyInspector;         // 지금의 정리·수색이 감찰관의 것

        /// <summary>회차를 정한다. StartRun이 런을 처음부터 다시 시작할 때 쓴다.</summary>
        public void SetCycle(int cycle)
        {
            Cycle = cycle < 1 ? 1 : (cycle > 3 ? 3 : cycle);
        }

        /// <summary>이 액트의 정산 직후에 감찰관이 오는가 (2회차부터 액트 2와 4).</summary>
        public bool InspectorDueThisAct
        {
            get
            {
                if (!InspectorOn || rules.inspectorActs == null) return false;
                for (int i = 0; i < rules.inspectorActs.Length; i++)
                    if (rules.inspectorActs[i] == ActIndex + 1 && ActIndex + 1 < acts.Length) return true;
                return false;
            }
        }

        /// <summary>감찰관이 예고됐다: 플레이어가 아는 줄 (비트). 예고 전이면 0.</summary>
        public int InspectorKnownMask { get { return inspectorKnownMask; } }

        /// <summary>지금의 정리·수색·결과가 감찰관의 것인가.</summary>
        public bool InspectorSearch { get { return tidyInspector && State == DealState.Maintenance && MaintPhase != MaintenancePhase.Open; } }

        /// <summary>정리 화면이 표시할, 열릴 줄 (비트). 모르는 줄은 빠진다.</summary>
        public int TidyKnownMask
        {
            get
            {
                if (State != DealState.Maintenance || MaintPhase != MaintenancePhase.Tidy) return 0;
                if (tidyInspector) return inspectorKnownMask;
                return tidyKnown && tidyLine != NoLine ? 1 << tidyLine : 0;
            }
        }

        public static int CountLines(int mask)
        {
            int n = 0;
            for (int line = 0; line < 6; line++) if ((mask & (1 << line)) != 0) n++;
            return n;
        }

        /// <summary>그 가방 칸이 mask의 줄 중 하나에 들어가는가.</summary>
        public static bool SlotInMask(int mask, int slot)
        {
            for (int line = 0; line < 6; line++)
                if ((mask & (1 << line)) != 0 && SlotInLine(line, slot)) return true;
            return false;
        }

        public bool ItemInMask(int uid, int mask)
        {
            for (int line = 0; line < 6; line++)
                if ((mask & (1 << line)) != 0 && ItemInLine(uid, line)) return true;
            return false;
        }

        /// <summary>그 줄들을 지금 열면 나올 점수.</summary>
        public int SearchScoreOfMask(int mask)
        {
            bool cashScored;
            return ScoreMask(mask, null, out cashScored);
        }

        void ResetCycleState()
        {
            InspectorVisits = InspectorPasses = 0;
            Arrested = false;
            inspectorMask = inspectorKnownMask = 0;
            tidyInspector = false;
            Ending = EndingPhase.None;
            EndingTime = 0f;
            EndingScoreG = 0;
        }

        /// <summary>감찰관이 열 두 줄을 정한다. 런 시드와 액트로만 굴려서 가방과 무관하다.</summary>
        void RollInspectorLines()
        {
            if (inspectorMask != 0) return;
            var rng = new XorShift32(unchecked(runSeed * 0xB5297A4Du ^ ((uint)(ActIndex + 1) * 0x68E31DA4u)));
            rng.NextUInt();
            int a = (int)(rng.NextUInt() % 6u);
            int b = (int)(rng.NextUInt() % 5u);
            if (b >= a) b++;
            inspectorMask = (1 << a) | (1 << b);
            inspectorKnownMask = 1 << a;        // 예고는 한 줄만 알려 준다
        }

        /// <summary>
        /// 감찰관 예고: 정산 전 마지막 첩보 정비(액트 2는 R6, 액트 4는 R15)에서 한 줄을 알려 준다.
        /// 그 정비에서 첩보를 사면 두 줄을 다 안다.
        /// </summary>
        void NoticeInspectorIfDue()
        {
            if (!InspectorDueThisAct || actAdvancePending || !IntelOffered) return;
            for (int r = RoundIndex + 1; r < boss.rounds.Length - 1; r++)
            {
                RoundDef later = boss.rounds[r];
                if (later.eventAfter == MaintenanceEvent.Intel || later.intelAfter) return;     // 뒤에 첩보 정비가 또 있다
            }
            RollInspectorLines();
            Emit("감찰관 예고: 이 액트의 정산 뒤에 가방 두 줄을 연다");
        }

        /// <summary>정산 뒤 정비가 시작될 때: 감찰관이 오는 자리면 약식 수색 대신 감찰관의 정리 15초로 들어간다.</summary>
        void BeginInspectorIfDue()
        {
            if (!InspectorDueThisAct) return;
            RollInspectorLines();
            tidyInspector = true;
            tidyLine = NoLine;
            tidyKnown = false;
            InspectorVisits++;
            MaintPhase = MaintenancePhase.Tidy;
            stateTimer = 0f;
        }

        /// <summary>
        /// 감찰관의 판정 (2단계 명세 2.6): 두 줄을 열어 0점이면 통과(의심 −20), 1점이면 그 소품 압수(현금이면 500G)와 의심 +25,
        /// 2점 이상이면 체포로 런이 끝나고 클리어로 기록되지 않는다.
        /// </summary>
        void RunInspectorSearch()
        {
            var rep = new SearchReport { inspector = true, mask = inspectorMask, knownMask = inspectorKnownMask, line = NoLine };
            var scoring = new List<ItemInstance>();
            bool cashScored;
            rep.score = ScoreMask(inspectorMask, scoring, out cashScored);
            if (rep.score == 0)
            {
                rep.passed = true;
                rep.suspicionChange = -Math.Min(rules.searchPassRelief, Suspicion);
                InspectorPasses++;
            }
            else if (rep.score == 1)
            {
                for (int i = 0; i < scoring.Count; i++)
                {
                    rep.seizedNames.Add(scoring[i].DisplayName);
                    bag.Remove(scoring[i].uid);
                }
                if (cashScored)
                {
                    rep.seizedCashG = Math.Min(rules.cashPerSlotG, bag.cashG);
                    bag.cashG -= rep.seizedCashG;
                }
                rep.suspicionChange = Math.Min(rules.searchFailAdd, 100 - Suspicion);
            }
            else
            {
                rep.arrested = true;
            }
            Suspicion += rep.suspicionChange;
            rep.suspicionAfter = Suspicion;
            rep.busted = !rep.arrested && Suspicion >= 100;
            LastSearch = rep;
            tidyInspector = false;
            inspectorMask = inspectorKnownMask = 0;
            Emit("감찰관: 점수 " + rep.score + (rep.arrested ? ", 체포" : ", 의심 " + rep.suspicionChange.ToString("+0;-0") + " → " + Suspicion + "%"));
            if (rep.arrested)
            {
                Arrested = true;
                RunOverReason = "감찰관에게 체포됐다 (수색 " + rep.score + "점)";
                SetState(DealState.RunOver);
                return;
            }
            if (rep.busted)
            {
                RunOverReason = "의심 100%: 감찰관의 수색에서 적발";
                SetState(DealState.RunOver);
                return;
            }
            MaintPhase = MaintenancePhase.SearchResult;
            stateTimer = 0f;
        }

        // ───────────── 3회차 진엔딩 (2단계 명세 3.3) ─────────────

        public EndingPhase Ending { get; private set; }
        public float EndingTime { get; private set; }
        public int EndingScoreG { get; private set; }

        /// <summary>진엔딩 카드까지 갔다.</summary>
        public bool EndingReached { get { return State == DealState.TrueEnding && Ending == EndingPhase.Card; } }

        /// <summary>플레이어 접시에 올린 소품과 그 속에서 id가 같은 것의 수.</summary>
        public int CountOnPan(string itemId)
        {
            int n = 0;
            for (int i = 0; i < layout.placed.Count; i++)
            {
                ItemInstance it = bag.Find(layout.placed[i].uid);
                if (it == null) continue;
                if (it.data.id == itemId) n++;
                if (it.core != null && it.core.data.id == itemId) n++;
                if (it.core2 != null && it.core2.data.id == itemId) n++;
            }
            return n;
        }

        /// <summary>
        /// [기폭]을 누를 수 있는가: 3회차 이상, 마지막 액트의 마지막 거래 배치 단계,
        /// 접시에 C4 1개 이상과 초중량 납탄 2개 이상, 의심 100% 미만.
        /// </summary>
        public bool CanDetonate(out string reason)
        {
            if (!TrueEndingOn) { reason = "3회차부터 열린다"; return false; }
            if (State != DealState.Placement || !IsLastAct || !IsLastRoundOfAct) { reason = "마지막 거래의 배치 단계에서만 된다"; return false; }
            if (CountOnPan(Stage2Items.C4) < 1) { reason = "접시에 C4가 없다"; return false; }
            if (CountOnPan(Stage2Items.LeadShot) < rules.endingLeadShots) { reason = "접시에 초중량 납탄이 " + rules.endingLeadShots + "개 있어야 한다"; return false; }
            if (Suspicion >= 100) { reason = "의심 100%"; return false; }
            reason = null;
            return true;
        }

        /// <summary>기폭: 3초와 판정, 상환 없이 진엔딩 시퀀스로 간다. 빚 장부는 사라진다.</summary>
        public bool Detonate(out string reason)
        {
            if (!CanDetonate(out reason)) return false;
            Ending = EndingPhase.Drop;
            EndingTime = 0f;
            DebtG = 0;
            EndingScoreG = Math.Max(0, bag.cashG + bag.CompressedValueG + StashG - TabG);        // 빚 장부는 악마의 것이고 외상은 장물아비의 것이다
            Emit("기폭. 빚 장부는 사라지고 최종 점수는 " + EndingScoreG + "G");
            SetState(DealState.TrueEnding);
            return true;
        }

        /// <summary>0.0초 접시 추락, 1.0초 기폭, 2.0초 악마의 손이 물러남, 4.0초 엔딩 카드.</summary>
        void TickEnding(float dt)
        {
            EndingTime += dt;
            EndingPhase next = EndingTime >= rules.endingCardSec ? EndingPhase.Card
                : EndingTime >= rules.endingRetreatSec ? EndingPhase.Retreat
                : EndingTime >= rules.endingBlastSec ? EndingPhase.Blast : EndingPhase.Drop;
            if (next == Ending) return;
            Ending = next;
            Emit("진엔딩: " + next);
        }
    }

    /// <summary>
    /// 스팀 무료 데모의 경계 (2단계 명세 4.2): 액트 1의 4거래, 소품 12종, 속 채우기만, 장물아비(R2 뒤)와 첩보(R3 뒤)만.
    /// 다회차, 수색 예고, 현금 압축, 환경 기믹은 없다.
    /// </summary>
    public static class DemoContent
    {
        public static readonly string[] ItemIds =
        {
            PrototypeContent.FakeGold, PrototypeContent.Ice, PrototypeContent.Magnet, PrototypeContent.CoinRoll,
            PrototypeContent.Lead, PrototypeContent.Cloth,
            Stage2Items.DryIce, Stage2Items.RepelMagnet, Stage2Items.TinPlate, Stage2Items.BigGold, Stage2Items.Rug, Stage2Items.Sponge
        };

        public static ItemDef[] Items()
        {
            ItemDef[] all = Stage2Items.All();
            var list = new List<ItemDef>();
            for (int i = 0; i < ItemIds.Length; i++)
                for (int k = 0; k < all.Length; k++)
                    if (all[k].id == ItemIds[i]) list.Add(all[k]);
            return list.ToArray();
        }

        public static BossDef[] Campaign() { return new[] { PrototypeContent.Moneylender() }; }

        public static RunRules Rules()
        {
            RunRules r = PrototypeContent.Rules();
            r.demo = true;
            r.searchNoticePercent = 0;
            r.cashCompression = false;
            return r;
        }
    }
}
