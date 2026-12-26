using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;

namespace RiggedScale.Core.Tests
{
    /// <summary>가방과 상점에 쓰는 소품 그림: 전부 그려지고, 바탕이 비고, 서로 다르고, 어느 스레드에서나 같다.</summary>
    public class ItemIconTests
    {
        const int Small = 40;
        Dictionary<string, byte[]> drawn;

        [OneTimeSetUp]
        public void DrawAll()
        {
            drawn = new Dictionary<string, byte[]>();
            foreach (string id in ItemIcon.Ids) drawn[id] = Draw(id, Small);
            drawn[ItemModels.BossWeight] = Draw(ItemModels.BossWeight, Small);
        }

        static byte[] Draw(string id, int px)
        {
            foreach (ItemDef def in Stage2Items.All())
                if (def.id == id) return ItemIcon.Draw(def, px);
            return ItemIcon.Draw(id, new Vec3f(0.05f, 0.05f, 0.05f), px);
        }

        static int Alpha(byte[] o, int px, int x, int y) { return o[(y * px + x) * 4 + 3]; }

        [Test]
        public void Ids_AreTheThirtyItemsAndTheTwoTreasures()
        {
            string[] ids = ItemIcon.Ids;
            Assert.AreEqual(32, ids.Length);
            CollectionAssert.AllItemsAreUnique(ids);
            foreach (ItemDef def in Stage2Items.All()) CollectionAssert.Contains(ids, def.id);
            CollectionAssert.Contains(ids, ItemModels.Cash);
            CollectionAssert.Contains(ids, ItemModels.CompressedGold);
            foreach (string id in ids) Assert.IsTrue(ItemModels.Has(id), "모델이 없는 그림: " + id);
            ids[0] = "x";
            Assert.AreNotEqual("x", ItemIcon.Ids[0], "받은 배열을 고쳐도 다음에 받는 것은 그대로다");
        }

        [Test]
        public void EveryIcon_FillsTheSquareAndLeavesTheCornersEmpty()
        {
            foreach (KeyValuePair<string, byte[]> pair in drawn)
            {
                byte[] o = pair.Value;
                Assert.AreEqual(Small * Small * 4, o.Length, pair.Key);
                int covered = 0, loX = Small, hiX = -1, loY = Small, hiY = -1;
                for (int y = 0; y < Small; y++)
                    for (int x = 0; x < Small; x++)
                    {
                        if (Alpha(o, Small, x, y) < 128) continue;
                        covered++;
                        loX = Math.Min(loX, x);
                        hiX = Math.Max(hiX, x);
                        loY = Math.Min(loY, y);
                        hiY = Math.Max(hiY, y);
                    }
                float share = covered / (float)(Small * Small);
                Assert.Greater(share, 0.12f, pair.Key + ": 그림이 너무 작다");
                Assert.Less(share, 0.92f, pair.Key + ": 그림이 칸을 다 덮는다");
                Assert.Greater(Math.Max(hiX - loX, hiY - loY) + 1, Small * 0.80f, pair.Key + ": 긴 쪽이 칸을 채운다");
                Assert.Greater(Math.Min(hiX - loX, hiY - loY) + 1, Small * 0.50f, pair.Key + ": 짧은 쪽도 칸의 절반은 채운다");
                Assert.AreEqual(0, Alpha(o, Small, 0, 0) + Alpha(o, Small, Small - 1, 0) + Alpha(o, Small, 0, Small - 1) + Alpha(o, Small, Small - 1, Small - 1),
                    pair.Key + ": 네 귀퉁이는 비어 있다");
            }
        }

        [Test]
        public void EveryIcon_IsLitAndHasShading()
        {
            // 숫자가 아닌 값은 바이트로 옮기면 검은 점이 된다: 꽉 찬 점 가운데 새까만 점이 많으면 식이 깨진 것이다
            foreach (KeyValuePair<string, byte[]> pair in drawn)
            {
                byte[] o = pair.Value;
                int solid = 0, black = 0, brightest = 0;
                double sum = 0.0, squares = 0.0;
                for (int i = 0; i < o.Length; i += 4)
                {
                    if (o[i + 3] < 250) continue;
                    int light = Math.Max(o[i], Math.Max(o[i + 1], o[i + 2]));
                    solid++;
                    if (light == 0) black++;
                    brightest = Math.Max(brightest, light);
                    sum += light;
                    squares += light * light;
                }
                if (solid < 40) continue;       // 비치는 것은 꽉 찬 점이 드물다
                double mean = sum / solid, spread = Math.Sqrt(Math.Max(0.0, squares / solid - mean * mean));
                Assert.Less(black, solid * 0.01f + 1f, pair.Key + ": 새까만 점");
                Assert.Greater(mean, 60.0, pair.Key + ": 어두운 판 위에서 읽히지 않는다");
                Assert.Greater(brightest, 170, pair.Key + ": 빛나는 곳이 없다");
                Assert.Greater(spread, 12.0, pair.Key + ": 명암이 없다");
            }
        }

        [Test]
        public void Colours_MatchTheThing()
        {
            float r, g, b;
            Mean(PrototypeContent.FakeGold, out r, out g, out b);
            Assert.IsTrue(r > g && g > b * 1.5f, "가짜 금은 금빛이다");
            Mean(PrototypeContent.Ice, out r, out g, out b);
            Assert.IsTrue(b > g && g > r, "얼음은 푸르다");
            Mean(PrototypeContent.Cloth, out r, out g, out b);
            Assert.IsTrue(r > g * 2.5f && r > b * 2.0f, "천은 버건디다");
            Mean(Stage2Items.Acid, out r, out g, out b);
            Assert.IsTrue(g > r && g > b * 1.5f, "염산은 풀빛이다");

            byte[] ice = drawn[PrototypeContent.Ice];
            Assert.Less(Alpha(ice, Small, Small / 2, Small / 2), 250, "얼음은 뒤가 비친다");
            Assert.AreEqual(255, Alpha(drawn[PrototypeContent.FakeGold], Small, Small / 2, Small / 2), "금은 비치지 않는다");
        }

        void Mean(string id, out float r, out float g, out float b)
        {
            byte[] o = drawn[id];
            float n = 0f;
            r = g = b = 0f;
            for (int i = 0; i < o.Length; i += 4)
            {
                if (o[i + 3] < 128) continue;
                r += o[i];
                g += o[i + 1];
                b += o[i + 2];
                n++;
            }
            r /= n;
            g /= n;
            b /= n;
        }

        [Test]
        public void FirstRow_IsTheBottom()
        {
            // 갈고리가 위, 추가 아래: 밑걸이 추는 아래 절반이 더 넓다
            byte[] o = drawn[Stage2Items.UnderWeight];
            int low = 0, high = 0;
            for (int y = 0; y < Small; y++)
                for (int x = 0; x < Small; x++)
                    if (Alpha(o, Small, x, y) >= 128) { if (y < Small / 2) low++; else high++; }
            Assert.Greater(low, high * 1.3f, "첫 줄이 맨 아래 줄이다");
        }

        [Test]
        public void DifferentItems_LookDifferent()
        {
            var ids = new List<string>(ItemIcon.Ids);
            for (int a = 0; a < ids.Count; a++)
                for (int b = a + 1; b < ids.Count; b++)
                {
                    byte[] p = drawn[ids[a]], q = drawn[ids[b]];
                    long far = 0;
                    for (int i = 0; i < p.Length; i++) far += Math.Abs(p[i] - q[i]);
                    Assert.Greater(far / (float)p.Length, 6f, ids[a] + "와 " + ids[b] + "의 그림이 거의 같다");
                }
        }

        [Test]
        public void SameInput_GivesTheSameBytes_OnAnyThread()
        {
            string[] ids = ItemIcon.Ids;
            var other = new byte[ids.Length][];
            Exception failed = null;
            var threads = new Thread[3];
            for (int k = 0; k < threads.Length; k++)
            {
                int from = k;
                threads[k] = new Thread(() =>
                {
                    try
                    {
                        for (int i = from; i < ids.Length; i += threads.Length) other[i] = Draw(ids[i], Small);
                    }
                    catch (Exception e) { failed = e; }
                });
                threads[k].Start();
            }
            foreach (Thread t in threads) t.Join();
            Assert.IsNull(failed, "일꾼 스레드에서 그리다 실패했다");
            for (int i = 0; i < ids.Length; i++) CollectionAssert.AreEqual(drawn[ids[i]], other[i], ids[i] + ": 같은 입력이면 같은 그림이다");
        }

        [Test]
        public void UnknownModel_DrawsABox_AndBadSizesAreRefused()
        {
            var def = new ItemDef { id = "nothing_like_this" };
            byte[] o = ItemIcon.Draw(def, Small);
            Assert.AreEqual(255, Alpha(o, Small, Small / 2, Small / 2), "모델이 없으면 상자를 그린다");
            Assert.AreEqual(255, Alpha(ItemIcon.Draw(null, new Vec3f(0f, 0f, 0f), Small), Small, Small / 2, Small / 2), "크기가 0이어도 깨지지 않는다");
            Assert.Throws<ArgumentNullException>(() => ItemIcon.Draw((ItemDef)null, Small));
            Assert.Throws<ArgumentOutOfRangeException>(() => ItemIcon.Draw(def, 0));
        }
    }
}
