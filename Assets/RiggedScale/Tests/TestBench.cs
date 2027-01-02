using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>경제를 거치지 않고 소품을 마음대로 올려 저울 식만 돌려 보는 작업대.</summary>
    public sealed class Bench
    {
        public readonly ItemDef[] items = PrototypeContent.Items();
        public readonly BossDef boss = PrototypeContent.Moneylender();
        public readonly RunRules rules = PrototypeContent.Rules();
        public readonly Bag bag = new Bag();
        public readonly PanLayout layout;
        public readonly ScaleModel model = new ScaleModel();
        public readonly RewindBuffer recorder = new RewindBuffer();

        public Bench() { layout = new PanLayout(bag, rules); }

        public ItemDef Def(string id)
        {
            foreach (ItemDef d in items) if (d.id == id) return d;
            throw new ArgumentException(id);
        }

        public ItemInstance Add(string id) { return bag.Add(Def(id)); }

        /// <summary>금괴. coreId가 있으면 속을 채운다.</summary>
        public ItemInstance Bar(string coreId = null)
        {
            ItemInstance bar = Add(PrototypeContent.FakeGold);
            if (coreId != null)
            {
                ItemInstance core = Add(coreId);
                Assert.IsTrue(bar.TryInsertCore(core));
                bag.Remove(core.uid);
            }
            return bar;
        }

        public static void Cell(string name, out int col, out int row)
        {
            col = name[0] - 'A';
            row = name[1] - '1';
        }

        /// <summary>칸 이름으로 놓는다. "C1"은 C열 1행. 금괴는 그 칸에서 세로(같은 열 두 행), rotated면 가로(두 열).</summary>
        public ItemInstance Place(ItemInstance it, string cell, bool rotated = false, int walkDir = 1)
        {
            int col, row;
            Cell(cell, out col, out row);
            string reason;
            Assert.IsTrue(layout.TryPlace(it.uid, col, row, rotated, walkDir, out reason), cell + ": " + reason);
            return it;
        }

        public PreviewResult PreviewOf(int round, float melt = 1f)
        {
            return Preview.Compute(boss.rounds[round], layout, bag, rules, melt, boss.toleranceDeg, new ScaleModel());
        }

        /// <summary>해석 적분기로 3초를 돌린다. 붕괴하면 그 스텝에서 멈춘다.</summary>
        public float[] Run(int round, out int collapseStep, float melt = 1f, RampageRoll[] rolls = null, float rustyMul = 1f)
        {
            model.Build(boss.rounds[round], layout.placed, bag, rules, rolls, melt);
            var solver = new AnalyticScaleSolver();
            solver.Begin(model, rustyMul);
            recorder.Clear();
            var angles = new List<float>();
            collapseStep = -1;
            for (int s = 0; s < ScaleGeometry.Steps; s++)
            {
                float th = solver.Step(s);
                recorder.Capture(s, th, model);
                angles.Add(th);
                if (Math.Abs(th) >= boss.collapseDeg) { collapseStep = s; break; }
            }
            return angles.ToArray();
        }

        public static void Window(float[] angles, out float min, out float max)
        {
            min = float.MaxValue;
            max = float.MinValue;
            for (int s = 250; s < angles.Length; s++)
            {
                if (angles[s] < min) min = angles[s];
                if (angles[s] > max) max = angles[s];
            }
        }

        public static bool Passes(float[] angles)
        {
            if (angles.Length < ScaleGeometry.Steps) return false;
            for (int s = 250; s < ScaleGeometry.Steps; s++) if (Math.Abs(angles[s]) > 3.01f) return false;
            return true;
        }

        // ───── 명세 1.6의 기준 해 ─────

        public static Bench R1()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(), "C1");
            b.Place(b.Bar(), "B3", rotated: true);
            b.Place(b.Add(PrototypeContent.Lead), "A1");
            b.Place(b.Add(PrototypeContent.Lead), "B1");
            return b;
        }

        public static Bench R2(out ItemInstance ice)
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(), "C1");
            b.Place(b.Bar(), "C1");                         // 2층
            b.Place(b.Bar(), "B3", rotated: true);
            b.Place(b.Add(PrototypeContent.Lead), "B1");
            b.Place(b.Add(PrototypeContent.Lead), "B2");
            ice = b.Place(b.Add(PrototypeContent.Ice), "A1");
            return b;
        }

        public static Bench R3()
        {
            var b = new Bench();
            b.Place(b.Add(PrototypeContent.Cloth), "A1");
            b.Place(b.Bar(PrototypeContent.Lead), "C1");
            b.Place(b.Bar(), "C1");                         // 2층, 빈 금괴
            b.Place(b.Bar(PrototypeContent.Ice), "A3", rotated: true);
            b.Place(b.Bar(PrototypeContent.Ice), "A3", rotated: true);
            b.Place(b.Add(PrototypeContent.Lead), "B1");
            b.Place(b.Add(PrototypeContent.CoinRoll), "A2", walkDir: 1);
            return b;
        }

        public static Bench R4()
        {
            var b = new Bench();
            b.Place(b.Bar(PrototypeContent.Ice), "A1");
            b.Place(b.Bar(PrototypeContent.Lead), "C1");
            b.Place(b.Bar(PrototypeContent.Ice), "C1");     // 2층
            b.Place(b.Bar(PrototypeContent.Lead), "B3", rotated: true);
            b.Place(b.Bar(PrototypeContent.Lead), "B3", rotated: true);
            return b;
        }

        /// <summary>납 심 금괴 5개: A열 1개, B열 2층, C열 2층. 토크 1.560.</summary>
        public static Bench R4LeadOnly()
        {
            var b = new Bench();
            b.Place(b.Bar(PrototypeContent.Lead), "A1");
            b.Place(b.Bar(PrototypeContent.Lead), "B1");
            b.Place(b.Bar(PrototypeContent.Lead), "B1");
            b.Place(b.Bar(PrototypeContent.Lead), "C1");
            b.Place(b.Bar(PrototypeContent.Lead), "C1");
            return b;
        }
    }
}
