using System;

namespace RiggedScale.Core
{
    // 천과 자루: 천, 융단, 현금 자루
    public static partial class ItemModels
    {
        // ───── 드리운 것의 뼈대 ─────

        /// <summary>
        /// 물건 위에 드리운 덮개의 둘레. 윗면은 모서리를 둥글린 네모이고, 그 둘레를 따라 치마가 내려온다.
        /// 둘레의 자리는 네모 위의 점 (qx, qz)로 센다: 둘 중 하나는 늘 ±1이다. 앞왼쪽 모서리에서 떠나 앞, 오른쪽, 뒤, 왼쪽으로 돈다.
        /// </summary>
        struct DrapeRim
        {
            public float x, z;              // 윗면 가장자리의 자리
            public float nx, nz;            // 바깥 방향
            public float corner;            // 모서리에 다가간 정도 (0 변의 가운데, 1 모서리)
            public float along;             // 이 변에서의 자리 (−1~1)
            public int side;                // 0 앞, 1 오른쪽, 2 뒤, 3 왼쪽

            /// <summary>둘레의 k번째 점. side마다 cells칸이 있고, 전체는 2 × (cx + cz)칸이다.</summary>
            public static DrapeRim At(int k, int cx, int cz, float hx, float hz, float round)
            {
                int total = 2 * (cx + cz);
                k = ((k % total) + total) % total;
                float qx, qz;
                var r = new DrapeRim();
                if (k < cx) { r.side = 0; qx = k * 2f / cx - 1f; qz = -1f; r.along = qx; }
                else if (k < cx + cz) { r.side = 1; qx = 1f; qz = (k - cx) * 2f / cz - 1f; r.along = qz; }
                else if (k < cx * 2 + cz) { r.side = 2; qx = 1f - (k - cx - cz) * 2f / cx; qz = 1f; r.along = -qx; }
                else { r.side = 3; qx = -1f; qz = 1f - (k - cx * 2 - cz) * 2f / cz; r.along = -qz; }
                r.Place(qx, qz, hx, hz, round);
                return r;
            }

            /// <summary>네모 위의 점을 둥글린 네모로 옮긴다: 모서리에서는 두 변이 45°에서 만난다.</summary>
            public void Place(float qx, float qz, float hx, float hz, float round)
            {
                float ax = Math.Abs(qx) * hx, az = Math.Abs(qz) * hz, sx = qx < 0f ? -1f : 1f, sz = qz < 0f ? -1f : 1f;
                bool onX = Math.Abs(qx) >= Math.Abs(qz);
                float into = onX ? (az - hz + round) / round : (ax - hx + round) / round;      // 모서리의 둥근 구간에 들어간 정도
                float turn = V3.Clamp01(into) * 45f * V3.Deg;
                if (onX)
                {
                    nx = V3.Cos(turn); nz = V3.Sin(turn);
                    x = into > 0f ? hx - round + nx * round : hx;
                    z = into > 0f ? hz - round + nz * round : az;
                }
                else
                {
                    nx = V3.Sin(turn); nz = V3.Cos(turn);
                    x = into > 0f ? hx - round + nx * round : ax;
                    z = into > 0f ? hz - round + nz * round : hz;
                }
                corner = V3.Clamp01(into);
                x *= sx; nx *= sx; z *= sz; nz *= sz;
            }
        }

        /// <summary>
        /// 둘레를 도는 두 줄을 잇는다. 점의 수가 달라도 자리가 앞선 쪽부터 번갈아 나아가며 메운다. 바깥에서 볼 때 앞면이다 (inside면 안에서).
        /// </summary>
        static void DrapeStitch(MeshData m, int upper, int upperCount, int lower, int lowerCount, bool inside)
        {
            int i = 0, j = 0;
            while (i < upperCount || j < lowerCount)
            {
                int a = upper + i % upperCount, b = lower + j % lowerCount;
                bool down = i >= upperCount || (j < lowerCount && (j + 1) * upperCount <= (i + 1) * lowerCount);
                int c = down ? lower + (j + 1) % lowerCount : upper + (i + 1) % upperCount;
                if (inside) m.Tri(a, b, c); else m.Tri(a, c, b);
                if (down) j++; else i++;
            }
        }

        // ───── 천 ─────

        static readonly Paint ClothWine = Paint.Fuzzy(0.330f, 0.006f, 0.070f), ClothDeep = Paint.Fuzzy(0.090f, 0.002f, 0.026f);
        static readonly Paint ClothGold = Paint.Of(1.00f, 0.74f, 0.32f, 1f, 0.30f), ClothLining = Paint.Of(0.050f, 0.020f, 0.040f, 0f, 0.55f);

        const float ClothHalf = 0.0575f, ClothRound = 0.0110f;
        const int ClothFolds = 6, ClothLobes = 5;       // 한 변의 주름 수와 끝단의 물결 수

        // 당겨진 주름: 시작 x, z, 끝 x, z, 높이 (mm). 둥근 봉우리에서 살처럼 퍼지고, 길쭉한 것의 끝에서 모서리로 간다
        static readonly float[] ClothCreases =
        {
            13f, 38f, -14f, 47f, 1.9f,      9f, 24f, -13f, 21f, 2.3f,       15f, 13f, -15f, -13f, 2.6f,     25f, 7f, 14f, -19f, 2.2f,
            38f, 8f, 45f, -13f, 2.0f,       50f, 20f, 57f, 8f, 1.6f,        46f, 45f, 56f, 56f, 2.4f,       22f, 50f, 17f, 57f, 1.8f,
            13f, -35f, -12f, -42f, 2.0f,    47f, -46f, 56f, -56f, 2.4f,     -43f, -45f, -56f, -56f, 2.3f,   -22f, -46f, -15f, -57f, 1.6f,
            -44f, 47f, -56f, 56f, 2.2f,     -53f, 10f, -40f, -4f, 1.2f,
        };

        /// <summary>천 윗면의 높이 (m). 길쭉한 것 하나, 둥근 것 하나, 납작한 것 하나가 밑에서 밀어 올리고, 그 사이의 천이 당겨져 주름이 선다.</summary>
        static float ClothTop(float x, float z)
        {
            float h = 0f;
            h = ClothBump(h, x, z, -0.0305f, -0.0010f, 0.0235f, 0.0530f, 0.0080f - z * 0.030f, 4f);
            h = ClothBump(h, x, z, 0.0290f, 0.0290f, 0.0250f, 0.0250f, 0.0130f, 2.6f);
            h = ClothBump(h, x, z, 0.0320f, -0.0310f, 0.0225f, 0.0225f, 0.0070f, 3.6f);
            for (int i = 0; i < ClothCreases.Length; i += 5)
            {
                float ax = ClothCreases[i] * 0.001f, az = ClothCreases[i + 1] * 0.001f, bx = ClothCreases[i + 2] * 0.001f - ax, bz = ClothCreases[i + 3] * 0.001f - az;
                float k = V3.Clamp01(((x - ax) * bx + (z - az) * bz) / (bx * bx + bz * bz)), dx = x - ax - bx * k, dz = z - az - bz * k;
                float far = (dx * dx + dz * dz) / (0.0036f * 0.0036f);
                if (far < 6f) h += ClothCreases[i + 4] * 0.001f * (float)Math.Exp(-far);
            }
            return h - 0.0050f;
        }

        static float ClothBump(float h, float x, float z, float cx, float cz, float rx, float rz, float high, float square)
        {
            float dx = Math.Abs(x - cx) / rx, dz = Math.Abs(z - cz) / rz;
            float r3 = (float)Math.Pow(Math.Pow(dx, square) + Math.Pow(dz, square), 3.0 / square);
            float bump = high * (float)Math.Exp(-r3 * 0.95f);
            // 두 봉우리 사이는 부드럽게 이어진다
            const float k = 0.0035f;
            float blend = Math.Max(k - Math.Abs(h - bump), 0f) / k;
            return Math.Max(h, bump) + blend * blend * k * 0.25f;
        }

        /// <summary>
        /// 치마의 한 점. v는 윗면 가장자리 0에서 끝단 1까지. ridge에는 주름의 등(1)과 골(0)을 돌려준다.
        /// 주름은 윗면의 모서리에서 부챗살로 내려오고, 변의 가운데에서는 아래로 갈수록 생긴다. 골은 숨은 물건에 닿지 않는 데서 멈춘다.
        /// 모서리에는 남는 천이 뿔처럼 접힌다.
        /// </summary>
        static Vec3f ClothSkirt(DrapeRim r, float v, out float ridge)
        {
            float side = r.along < 0f ? -1f : 1f, fan = 0.42f + 0.58f * (float)Math.Pow(v, 0.8);
            float reach = 1f - (1f - Math.Abs(r.along)) / fan;          // 이 점을 지나는 부챗살이 끝단의 어디로 가는가 (0 변의 가운데, 1 모서리)
            float q = side * Math.Max(reach, 0f), free = 1f - q * q * q * q;
            float warp = (Noise.At(q * 2.6f + 3.1f, r.side * 7.3f, 0.5f) - 0.5f) * 2.6f * free;
            float turn = V3.Pi * ClothFolds * (side * reach + 1f) + warp, wave = 0.5f + 0.5f * V3.Cos(turn + 0.45f * V3.Sin(turn));
            float vigor = V3.Mix(1f, 0.52f + 0.48f * Noise.At(q * 4.1f + 11f, r.side * 5.1f, 2.5f), free);
            ridge = wave * vigor * V3.Step(-0.95f, 0.05f, reach);
            float horn = r.corner * r.corner * (3f - 2f * r.corner);
            float lip = V3.Step(0f, 0.17f, v), fall = (float)Math.Pow(v, 0.62);
            float outward = 0.0030f * lip + 0.0070f * fall * ridge * (1f - horn) + horn * (0.0018f * lip + 0.0128f * fall);
            // 끝단은 물결 하나마다 둥글게 늘어진다. 모서리는 접시의 비탈에 닿지 않게, 그리고 술이 매달리게 들린다
            float lobe = (r.along + 1f) * 0.5f * ClothLobes;
            lobe = (lobe - (float)Math.Floor(lobe)) * 2f - 1f;
            float hem = -0.0395f - 0.0055f * (float)Math.Pow(Math.Max(0f, 1f - lobe * lobe), 0.6) - 0.0008f * ridge * (1f - horn) + horn * 0.0068f;
            float y = V3.Mix(ClothTop(r.x, r.z), hem, V3.Clamp01(v * 1.04f - 0.04f * V3.Sin(v * V3.Pi) - 0.05f * lip * (1f - v)));
            return V3.Of(r.x + r.nx * outward, y, r.z + r.nz * outward);
        }

        static MeshData Cloth()
        {
            const int n = 30, half = 40, around = half * 4;
            float[] rows = { 0.06f, 0.15f, 0.30f, 0.50f, 0.74f, 1f };
            var m = new MeshData();
            // 윗면
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float gx = i * 2f / n - 1f, gz = j * 2f / n - 1f, ring = Math.Max(Math.Abs(gx), Math.Abs(gz));
                    var r = new DrapeRim();
                    if (ring > 0f) r.Place(gx / ring, gz / ring, ClothHalf, ClothHalf, ClothRound);
                    m.Add(V3.Of(r.x * ring, ClothTop(r.x * ring, r.z * ring), r.z * ring), ClothWine);
                }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i;
                    m.Quad(a, a + n + 1, a + n + 2, a + 1);
                }
            // 치마: 윗면의 둘레를 더 잘게 나눠 내려온다
            int rim = m.VertexCount;
            for (int k = 0; k < n * 4; k++)
            {
                DrapeRim r = DrapeRim.At(k, n, n, ClothHalf, ClothHalf, ClothRound);
                m.Add(V3.Of(r.x, ClothTop(r.x, r.z), r.z), ClothWine);
            }
            int first = m.VertexCount;
            for (int j = 0; j < rows.Length; j++)
                for (int k = 0; k < around; k++)
                {
                    float ridge;
                    Vec3f p = ClothSkirt(DrapeRim.At(k, half, half, ClothHalf, ClothHalf, ClothRound), rows[j], out ridge);
                    m.Add(p, ClothWine.Cavity(V3.Mix(1f, ridge, V3.Step(0.02f, 0.30f, rows[j]))));
                }
            DrapeStitch(m, rim, n * 4, first, around, false);
            for (int j = 0; j < rows.Length - 1; j++) DrapeStitch(m, first + j * around, around, first + (j + 1) * around, around, false);
            m.Smooth(80f).Repaint(ClothVelvet);

            // 안감: 들췄을 때만 보인다
            var lining = new MeshData();
            float[] inner = { 0.12f, 0.98f };
            for (int j = 0; j < inner.Length; j++)
                for (int k = 0; k < around; k++)
                {
                    float ridge;
                    DrapeRim r = DrapeRim.At(k, half, half, ClothHalf, ClothHalf, ClothRound);
                    Vec3f p = ClothSkirt(r, inner[j], out ridge);
                    lining.Add(V3.Of(p.x - r.nx * 0.0012f, p.y, p.z - r.nz * 0.0012f), ClothLining.Cavity(0.3f + 0.5f * inner[j]));
                }
            for (int j = 0; j < inner.Length - 1; j++) DrapeStitch(lining, j * around, around, (j + 1) * around, around, true);
            int roof = lining.Add(V3.Of(0f, -0.0085f, 0f), ClothLining.Cavity(0.3f));
            for (int k = 0; k < around; k++) lining.Tri(roof, k, (k + 1) % around);
            m.Append(lining.Smooth(80f));

            // 금실로 꼰 끈이 끝단을 따라 돈다
            var hem = new Vec3f[around];
            for (int k = 0; k < around; k++)
            {
                float ridge;
                DrapeRim r = DrapeRim.At(k, half, half, ClothHalf, ClothHalf, ClothRound);
                Vec3f p = ClothSkirt(r, 1f, out ridge);
                hem[k] = V3.Of(p.x - r.nx * 0.0004f, p.y, p.z - r.nz * 0.0004f);
            }
            m.Append(Shapes.Tube(hem, k => 0.0011f, 4, true, ClothGold, 1f, V3.Up, false, 80f,
                (k, w) => ClothGold.Shade(0.72f + 0.42f * V3.Sin(k * V3.Tau * 40f + w))));
            // 네 모서리에 금실 술을 단다
            MeshData tassel = Shapes.Lathe(Shapes.Profile(0f, -0.0076f, 0.0023f, -0.0074f, 0.0020f, -0.0042f, 0.0011f, -0.0022f, 0.0021f, -0.0008f, 0.0016f, 0.0010f, 0f, 0.0016f), 9, ClothGold, 50f, null,
                (a, y) => y < -0.0023f ? ClothGold.Shade(0.50f + 0.55f * Math.Abs(V3.Cos(a * 2.25f))) : ClothGold);
            for (int c = 0; c < 4; c++)
            {
                Vec3f tip = hem[c * half];
                m.Append(tassel, Xform.Move(tip.x * 1.012f, tip.y, tip.z * 1.012f) * Xform.RotY(c * 37f));
            }
            return m;
        }

        /// <summary>
        /// 벨벳의 결: 골은 검붉고, 솟은 데는 포도주색이다. 벨벳은 비껴 보는 비탈에서 밝으므로, 플레이어의 시선에서 비낀 면을 밝게 칠한다.
        /// 치마의 앞은 등빛이 거의 닿지 않아서, 주름의 등이 제 빛을 조금 낸다 (골과 구별되게).
        /// </summary>
        static Paint ClothVelvet(Vec3f p, Vec3f n, Paint c)
        {
            float open = c.cavity, skirt = V3.Step(-0.0075f, -0.0130f, p.y);
            open *= V3.Mix(0.35f + 0.65f * V3.Step(-0.0058f, 0.0030f, p.y), 1f, skirt);
            float slant = 1f - Math.Max(0f, n.y * 0.50f - n.z * 0.866f);
            float nap = Noise.Fbm(p.x * 60f + 5f, p.z * 60f + p.y * 40f, 0.3f, 2);
            Paint velvet = Paint.Lerp(ClothDeep, ClothWine, 0.12f + 0.88f * open);
            float lit = V3.Mix(0.44f + 1.15f * slant * slant, 0.60f + 0.85f * open + 0.5f * slant * slant, skirt);
            // 트임을 낮춰 겉의 흰 반사를 죽인다: 벨벳은 제 색만 깊게 남는다
            return velvet.Shade(lit * (0.80f + 0.40f * nap)).Cavity(0.15f + 0.38f * open).Glow(0.12f + skirt * open * 1.0f);
        }

        // ───── 융단 ─────

        const float RugHalfX = 0.0875f, RugHalfZ = 0.0575f, RugRound = 0.0100f;
        const int RugNx = 40, RugNz = 26;               // 윗면의 칸 (한 칸이 매듭 하나처럼 한 색이거나, 빗금으로 두 색이다)

        // 색: 0 진홍, 1 남색, 2 상아, 3 황토, 4 청록, 5 검붉은 가장자리
        static readonly Paint[] RugDyes =
        {
            Paint.Fuzzy(0.300f, 0.022f, 0.036f), Paint.Fuzzy(0.045f, 0.062f, 0.150f), Paint.Fuzzy(0.440f, 0.370f, 0.260f),
            Paint.Fuzzy(0.430f, 0.235f, 0.060f), Paint.Fuzzy(0.050f, 0.150f, 0.145f), Paint.Fuzzy(0.120f, 0.014f, 0.020f),
        };

        /// <summary>윗면의 무늬. a, b는 가운데에서 잰 칸 수(가로 0~20, 세로 0~13)이고, 경계는 칸의 금이나 a + b가 정수인 빗금에 맞춘다.</summary>
        static int RugField(float a, float b)
        {
            const float w = RugNx * 0.5f, h = RugNz * 0.5f;
            if (a > w - 1f || b > h - 1f) return 3;
            if (a > w - 2f || b > h - 2f) return RugTeeth(a > w - 2f ? b : a) ? 2 : 1;       // 톱니 띠
            if (a > w - 3f || b > h - 3f) return 1;
            // 네 귀의 모서리꼴
            float ear = (w - 3f - a) + (h - 3f - b);
            if (ear < 5f) return ear < 2f ? 0 : 4;
            if (ear < 6f) return 2;
            // 가운데의 큰 메달리온: 양 끝이 뾰족한 육각형을 겹겹이 두른다
            float edge = Math.Min(15f - a - b, 8f - b);
            if (edge > 0f)
            {
                if (edge < 1f) return 2;
                if (edge < 3f) return 1;
                if (edge < 4f) return 3;
                float star = a + b, side = Math.Abs(a - 7f) + b;
                if (star < 1f) return 3;
                if (star < 3f) return 1;
                if (star < 4f) return 2;
                if (side < 1f) return 0;
                if (side < 2f) return 2;
                return 4;
            }
            // 메달리온 끝에 달린 꽃과 바탕의 점
            if (Math.Abs(a - 16f) + b < 1f) return 3;
            if (Math.Abs(a - 13f) + Math.Abs(b - 6f) < 1f || Math.Abs(a - 6f) + Math.Abs(b - 9f) < 1f) return 3;
            return 0;
        }

        static bool RugTeeth(float along) { return along - (float)Math.Floor(along) > 0.5f; }

        /// <summary>치마의 무늬. k는 그 변에서의 칸, row는 윗면 가장자리에서 센 줄. 큰 띠에는 마름모가 여덟 칸마다 놓인다.</summary>
        static int RugBorder(float k, float row, int cells)
        {
            if (row < 1f) return 1;
            if (row < 2f) return 2;
            if (row < 6f)
            {
                float u = k - (cells % 8) * 0.5f;                       // 변의 가운데에 맞춘다
                float at = u - (float)Math.Floor(u / 8f) * 8f, up = Math.Abs(row - 4f);
                float big = Math.Abs(at - 4f) + up, small = Math.Min(at, 8f - at) + up;
                if (big < 1f) return 1;
                if (big < 2f) return 2;
                if (small < 1f) return 3;
                return big < 3f ? 1 : 0;
            }
            if (row < 7f) return 2;
            if (row < 8f) return RugTeeth(k) == (row - 7f > 0.5f) ? 3 : 1;
            return row < 9f ? 0 : 5;
        }

        /// <summary>융단 윗면의 높이 (m). 두꺼워서 주름은 없고, 밑의 물건들이 완만한 언덕으로 드러난다.</summary>
        static float RugTop(float x, float z)
        {
            float h = 0f;
            h = ClothBump(h, x, z, -0.0300f, -0.0300f, 0.0560f, 0.0245f, 0.0078f, 4f);
            h = ClothBump(h, x, z, 0.0590f, 0.0260f, 0.0270f, 0.0270f, 0.0125f, 2.6f);
            h = ClothBump(h, x, z, -0.0590f, 0.0300f, 0.0245f, 0.0235f, 0.0086f, 3.2f);
            h = ClothBump(h, x, z, 0.0020f, 0.0310f, 0.0250f, 0.0235f, 0.0056f, 3.6f);
            h = ClothBump(h, x, z, 0.0610f, -0.0310f, 0.0245f, 0.0235f, 0.0062f, 3.6f);
            return h - 0.0048f;
        }

        /// <summary>융단 치마의 한 점. 천보다 뻣뻣해서 골이 얕고 넓으며, 모서리는 큰 뿔 하나로 접힌다.</summary>
        static Vec3f RugSkirt(DrapeRim r, float v, out float ridge)
        {
            bool end = r.side == 1 || r.side == 3;
            float q = r.along, folds = end ? 3f : 5f, free = 1f - q * q * q * q;
            float turn = V3.Pi * folds * (q + 1f) + (Noise.At(q * 1.9f + 5.3f, r.side * 3.7f, 1.5f) - 0.5f) * 2.2f * free;
            ridge = (0.5f + 0.5f * V3.Cos(turn)) * V3.Mix(1f, 0.45f + 0.55f * Noise.At(q * 3.1f + 2f, r.side * 9.1f, 4.5f), free);
            float horn = r.corner * r.corner * (3f - 2f * r.corner), lip = V3.Step(0f, 0.17f, v), fall = (float)Math.Pow(v, 0.8);
            float outward = 0.0036f * lip + 0.0056f * fall * ridge * (1f - horn) + horn * (0.0022f * lip + 0.0125f * fall);
            // 술이 달린 짧은 변은 조금 들려 있다
            float hem = (end ? -0.0372f : -0.0405f) - 0.0012f * ridge + horn * 0.0050f;
            return V3.Of(r.x + r.nx * outward, V3.Mix(RugTop(r.x, r.z), hem, V3.Clamp01(v * 1.04f - 0.04f * V3.Sin(v * V3.Pi) - 0.05f * lip * (1f - v))), r.z + r.nz * outward);
        }

        /// <summary>
        /// 색이 칼로 자른 듯 갈리는 직물. 같은 자리라도 색마다 정점을 따로 두어서, 무늬의 경계가 번지지 않는다.
        /// </summary>
        sealed class RugWeave
        {
            public readonly MeshData mesh = new MeshData();
            readonly System.Collections.Generic.List<Vec3f> at = new System.Collections.Generic.List<Vec3f>();
            readonly System.Collections.Generic.List<Vec3f> look = new System.Collections.Generic.List<Vec3f>();       // 밝기, 트임, 발광
            readonly System.Collections.Generic.Dictionary<int, int> made = new System.Collections.Generic.Dictionary<int, int>();

            public int Corner(Vec3f p, float shade, float open, float glow)
            {
                at.Add(p);
                look.Add(V3.Of(shade, open, glow));
                return at.Count - 1;
            }

            int Dyed(int corner, int dye)
            {
                int index, key = corner * RugDyes.Length + dye;
                if (made.TryGetValue(key, out index)) return index;
                Vec3f l = look[corner];
                return made[key] = mesh.Add(at[corner], RugDyes[dye].Shade(l.x).Cavity(l.y).Glow(l.z));
            }

            /// <summary>칸 하나 (시계 방향 a, b, c, d). ca~cd는 네 귀의 색이고, 마주 보는 귀의 색이 다르면 그 사이를 빗금으로 자른다.</summary>
            public void Cell(int a, int b, int c, int d, int ca, int cb, int cc, int cd)
            {
                if (ca != cc)
                {
                    mesh.Tri(Dyed(a, ca), Dyed(b, ca), Dyed(d, ca));
                    mesh.Tri(Dyed(b, cc), Dyed(c, cc), Dyed(d, cc));
                }
                else
                {
                    mesh.Tri(Dyed(a, cb), Dyed(b, cb), Dyed(c, cb));
                    mesh.Tri(Dyed(a, cd), Dyed(c, cd), Dyed(d, cd));
                }
            }
        }

        static MeshData Rug()
        {
            const int around = (RugNx + RugNz) * 2;
            // 치마의 줄: 말리는 자리 둘, 큰 띠 넷, 가는 띠 둘, 바깥 바탕, 끝단
            float[] rows = { 0.045f, 0.115f, 0.225f, 0.345f, 0.465f, 0.585f, 0.665f, 0.750f, 0.920f, 1f };
            var weave = new RugWeave();
            int[] top = new int[(RugNx + 1) * (RugNz + 1)];
            for (int j = 0; j <= RugNz; j++)
                for (int i = 0; i <= RugNx; i++)
                {
                    float gx = i * 2f / RugNx - 1f, gz = j * 2f / RugNz - 1f, ring = Math.Max(Math.Abs(gx), Math.Abs(gz));
                    var r = new DrapeRim();
                    if (ring > 0f) r.Place(gx / ring, gz / ring, RugHalfX, RugHalfZ, RugRound);
                    float x = r.x * ring, z = r.z * ring, y = RugTop(x, z);
                    top[j * (RugNx + 1) + i] = weave.Corner(V3.Of(x, y, z), RugWear(x, y, z), 0.42f + 0.40f * V3.Step(-0.0055f, 0.0030f, y), 0f);
                }
            for (int j = 0; j < RugNz; j++)
                for (int i = 0; i < RugNx; i++)
                {
                    int a = j * (RugNx + 1) + i;
                    Func<float, float, int> dye = (u, v) => RugField(Math.Abs(i + u - RugNx * 0.5f), Math.Abs(j + v - RugNz * 0.5f));
                    weave.Cell(top[a], top[a + RugNx + 1], top[a + RugNx + 2], top[a + 1], dye(0.25f, 0.25f), dye(0.25f, 0.75f), dye(0.75f, 0.75f), dye(0.75f, 0.25f));
                }
            int[] above = new int[around];
            for (int k = 0; k < around; k++)
            {
                int i, j;
                if (k < RugNx) { i = k; j = 0; }
                else if (k < RugNx + RugNz) { i = RugNx; j = k - RugNx; }
                else if (k < RugNx * 2 + RugNz) { i = RugNx * 2 + RugNz - k; j = RugNz; }
                else { i = 0; j = around - k; }
                above[k] = top[j * (RugNx + 1) + i];
            }
            var hem = new Vec3f[around];
            for (int row = 0; row < rows.Length; row++)
            {
                int[] below = new int[around];
                for (int k = 0; k < around; k++)
                {
                    float ridge, down = V3.Step(0.02f, 0.3f, rows[row]);
                    Vec3f p = RugSkirt(DrapeRim.At(k, RugNx, RugNz, RugHalfX, RugHalfZ, RugRound), rows[row], out ridge);
                    hem[k] = p;
                    below[k] = weave.Corner(p, RugWear(p.x, p.y, p.z) * V3.Mix(1f, 0.62f + 0.55f * ridge, down), V3.Mix(0.7f, 0.25f + 0.60f * ridge, down), down * (0.25f + 0.75f * ridge));
                }
                for (int k = 0; k < around; k++)
                {
                    int side = k < RugNx ? 0 : (k < RugNx + RugNz ? RugNx : (k < RugNx * 2 + RugNz ? RugNx + RugNz : RugNx * 2 + RugNz));
                    int cells = side == 0 || side == RugNx + RugNz ? RugNx : RugNz, n = (k + 1) % around;
                    Func<float, float, int> dye = (u, v) => RugBorder(k - side + u, row + v, cells);
                    weave.Cell(above[k], above[n], below[n], below[k], dye(0.25f, 0.25f), dye(0.75f, 0.25f), dye(0.75f, 0.75f), dye(0.25f, 0.75f));
                }
                above = below;
            }
            var m = weave.mesh.Smooth(80f);

            // 뒷면과 두꺼운 끝단
            var back = new MeshData();
            Paint jute = Paint.Fuzzy(0.150f, 0.085f, 0.050f);
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < around; k++)
                {
                    float ridge;
                    DrapeRim r = DrapeRim.At(k, RugNx, RugNz, RugHalfX, RugHalfZ, RugRound);
                    Vec3f p = j == 0 ? hem[k] : RugSkirt(r, j == 1 ? 0.99f : 0.12f, out ridge);
                    float into = j == 0 ? 0f : 0.0017f;
                    back.Add(V3.Of(p.x - r.nx * into, p.y, p.z - r.nz * into), j == 0 ? RugDyes[5] : jute.Cavity(0.4f));
                }
            DrapeStitch(back, 0, around, around, around, false);
            DrapeStitch(back, around * 2, around, around, around, true);
            int roof = back.Add(V3.Of(0f, -0.0085f, 0f), jute.Cavity(0.3f));
            for (int k = 0; k < around; k++) back.Tri(roof, around * 2 + k, around * 2 + (k + 1) % around);
            m.Append(back.Smooth(70f));

            // 짧은 두 변의 술: 칸마다 한 가닥씩, 바닥에 끌리며 흩어진다
            Paint thread = Paint.Fuzzy(0.420f, 0.350f, 0.230f).Glow(0.35f);
            for (int end = 0; end < 2; end++)
                for (int i = 0; i < RugNz; i++)
                {
                    int k = end == 0 ? RugNx + i : RugNx * 2 + RugNz + i;
                    Vec3f p = V3.Lerp(hem[k], hem[(k + 1) % around], 0.5f);
                    float sx = end == 0 ? 1f : -1f, sway = (Noise.At(i * 1.7f + 3f, end * 9.3f, 0.5f) - 0.5f) * 0.0060f;
                    float reach = Math.Min(0.0977f, Math.Abs(p.x) + 0.0026f) * sx;
                    var path = new[] { V3.Of(p.x - sx * 0.0006f, p.y + 0.0012f, p.z), V3.Of(V3.Mix(p.x, reach, 0.6f), V3.Mix(p.y, -0.0462f, 0.55f), p.z + sway * 0.35f), V3.Of(reach, Math.Min(p.y - 0.0045f, -0.0455f), p.z + sway) };
                    m.Append(Shapes.Tube(path, t => 0.00115f - 0.0005f * t, 3, false, thread.Shade(0.8f + 0.4f * Noise.At(i * 2.3f, end * 5f, 7.5f)), 1f, null, false, 80f));
                }
            return m;
        }

        /// <summary>닳은 정도: 밟힌 데는 바래고, 씨실을 바꾼 자리마다 색이 조금씩 다르다.</summary>
        static float RugWear(float x, float y, float z)
        {
            float band = Noise.At(z * 90f + y * 60f, 3.3f, 0.7f), worn = Noise.Fbm(x * 34f + 9f, z * 34f + 4f, y * 20f, 3);
            return 0.80f + 0.16f * band + 0.34f * (worn - 0.35f);
        }

        // ───── 현금 자루 ─────

        // 자루의 옆모습 (반지름, 높이 mm): 바닥에 퍼져 앉고, 목이 졸렸다가 입이 벌어진다
        static readonly float[] SackShape =
        {
            16.5f, 0f, 21.5f, 1.4f, 24.0f, 5.5f, 23.6f, 10.5f, 20.4f, 15.8f, 14.2f, 20.2f, 9.4f, 22.8f, 8.8f, 24.4f, 11.2f, 26.8f, 14.6f, 29.6f,
        };

        // 천을 밀어내는 돈: 앞에서 잰 각, 높이, 반지름, 솟은 정도 (mm)
        static readonly float[] SackLumps =
        {
            -62f, 8f, 6.0f, 1.7f, 60f, 7f, 6.5f, 1.8f, 43f, 15f, 5.0f, 1.3f, -46f, 15.5f, 5.0f, 1.3f, 105f, 11f, 6f, 1.6f, -110f, 10f, 6f, 1.6f, 160f, 8f, 7f, 1.6f, -34f, 3.5f, 5f, 1.1f, 30f, 3f, 5f, 1.0f,
        };

        /// <summary>자루 겉의 한 점 (a는 앞에서 잰 각, y는 높이). fold에는 주름의 골(1)과 등(0)을 돌려준다.</summary>
        static Vec3f SackSkin(Vec2f[] side, float a, float y, float lift, out float fold)
        {
            float mm = y * 1000f, gather = V3.Step(8f, 21f, mm), wave = 0.5f + 0.5f * V3.Sin(a * 13f + 1.4f * V3.Sin(a * 3f) + 0.6f);
            fold = wave * wave * gather;
            float r = ChemRadius(side, y) - fold * 0.0021f * (mm < 24.5f ? 1f : 1.3f);
            for (int i = 0; i < SackLumps.Length; i += 4)
            {
                float d = a - SackLumps[i] * V3.Deg;
                d -= V3.Tau * (float)Math.Round(d / V3.Tau);
                float u = d * 0.022f, v = y - SackLumps[i + 1] * ChemMm, far = (float)Math.Sqrt(u * u + v * v) / (SackLumps[i + 2] * ChemMm);
                r += SackLumps[i + 3] * ChemMm * V3.Step(1f, 0.55f, far);
            }
            r += lift;
            float flare = V3.Step(25f, 29.6f, mm);          // 벌어진 입은 위아래로 물결친다
            return V3.Of(V3.Sin(a) * r, y + flare * 0.0016f * V3.Sin(a * 5f + 1f), -V3.Cos(a) * r);
        }

        /// <summary>현금 자루: 금화로 불룩한 삼베 자루. 밧줄로 묶은 목 위로 금화가 넘치고, 앞에는 왕관 도장이 찍혔다.</summary>
        static MeshData CashSack()
        {
            Paint burlap = Paint.Fuzzy(0.42f, 0.26f, 0.12f), shade = Paint.Fuzzy(0.11f, 0.055f, 0.025f), pale = Paint.Fuzzy(0.58f, 0.39f, 0.20f);
            Vec2f[] side = ChemTurned(4, SackShape);
            var m = new MeshData();
            m.Append(Shapes.Sheet(66, 18, (u, v) =>
            {
                float f;
                return SackSkin(side, u >= 1f ? 0f : u * V3.Tau, v * 0.0296f, 0f, out f);
            }, (u, v) =>
            {
                float f, y = v * 0.0296f;
                Vec3f p = SackSkin(side, u * V3.Tau, y, 0f, out f);
                float stain = Noise.Fbm(p.x * 90f, p.y * 90f, p.z * 90f + 5f, 3), weave = ((int)(u * 66f + 0.5f) + (int)(v * 18f + 0.5f)) % 2 == 0 ? 1.06f : 0.92f;
                Paint c = Paint.Lerp(burlap, pale, V3.Step(0.45f, 0.75f, stain) * 0.7f);
                c = Paint.Lerp(c, shade, 0.70f * f + 0.55f * V3.Step(0.004f, 0f, y));
                return c.Shade(weave).Cavity(1f - 0.55f * f);
            }, 70f));
            // 입의 안쪽: 돈 밑으로 어둡게 꺼진다
            m.Append(Shapes.Sheet(40, 2, (u, v) =>
            {
                float f, y = V3.Mix(0.0296f, 0.0255f, v);
                Vec3f p = SackSkin(side, u >= 1f ? 0f : u * V3.Tau, y, -0.0011f * V3.Clamp01(v * 3f), out f);
                return p;
            }, (u, v) => Paint.Lerp(pale, shade, v * 1.3f).Cavity(1f - 0.7f * v), 70f));

            // 목을 두 번 감은 밧줄과 매듭
            Paint rope = Paint.Fuzzy(0.74f, 0.53f, 0.27f), groove = Paint.Fuzzy(0.16f, 0.085f, 0.035f);
            for (int k = 0; k < 2; k++)
            {
                var ring = new Vec3f[38];
                for (int i = 0; i < ring.Length; i++)
                {
                    float a = V3.Tau * i / ring.Length, y = 0.0226f + k * 0.0023f + 0.0005f * V3.Sin(a * 2f + k);
                    ring[i] = V3.Of(V3.Cos(a) * 0.0096f, y, V3.Sin(a) * 0.0096f);
                }
                m.Append(Shapes.Tube(ring, t => 0.00150f, 6, true, rope, 1f, V3.Up, true, 60f, (t, w) => SackTwist(rope, groove, t * 26f, w)));
            }
            m.Append(Shapes.Ball(0.0029f, 0.0026f, 0.0024f, 12, rope).Repaint((p, n, c) => Paint.Lerp(c, groove, V3.Step(0.2f, 0.9f, V3.Sin((p.x + p.y) * 3200f)) * 0.7f)), Xform.Move(0.0042f, 0.0236f, -0.0106f));
            Vec3f[][] tails =
            {
                Shapes.Spline(new[] { V3.Of(0.0040f, 0.0236f, -0.0115f), V3.Of(0.0072f, 0.0215f, -0.0160f), V3.Of(0.0105f, 0.0165f, -0.0200f), V3.Of(0.0112f, 0.0115f, -0.0229f) }, 6),
                Shapes.Spline(new[] { V3.Of(0.0050f, 0.0236f, -0.0110f), V3.Of(0.0105f, 0.0222f, -0.0125f), V3.Of(0.0160f, 0.0180f, -0.0150f), V3.Of(0.0186f, 0.0135f, -0.0170f) }, 6),
            };
            for (int i = 0; i < tails.Length; i++)
            {
                m.Append(Shapes.Tube(tails[i], t => 0.00125f, 8, false, rope, 1f, null, true, 60f, (t, w) => SackTwist(rope, groove, t * 6f, w)));
                m.Append(Shapes.Ball(0.0018f, 0.0021f, 0.0018f, 10, pale), Xform.Move(tails[i][tails[i].Length - 1]));
            }

            // 넘치는 금화: 밑에는 누운 더미, 위에는 선 것들
            MeshData coin = SackCoin();
            float[] coins =                                 // 자리 (mm), 앞으로 숙인 각, 돌린 각
            {
                -5.5f, 28.0f, 3.5f, -14f, 20f, 5.5f, 28.4f, 3.0f, -10f, -30f, 0f, 28.0f, -5.5f, -16f, 0f, 0.5f, 30.4f, 1.0f, -8f, 50f,
                -5.8f, 32.6f, 1.5f, -66f, 28f, 1.2f, 34.6f, 3.0f, -74f, -8f, 7.2f, 32.2f, 0.5f, -58f, -34f, -0.8f, 31.0f, -4.0f, -38f, 10f,
            };
            for (int i = 0; i < coins.Length; i += 5)
                m.Append(coin, Xform.Move(coins[i] * ChemMm, coins[i + 1] * ChemMm, coins[i + 2] * ChemMm) * Xform.RotY(coins[i + 4]) * Xform.RotX(coins[i + 3]));
            // 자루 앞에 떨어진 두 닢
            m.Append(coin, Xform.Move(-0.0180f, 0.0008f, -0.0195f) * Xform.RotY(25f));
            m.Append(coin, Xform.Move(-0.0140f, 0.0030f, -0.0205f) * Xform.RotY(-20f) * Xform.RotZ(-17f));

            // 왕관 도장
            Paint ink = Paint.Of(0.022f, 0.010f, 0.012f, 0f, 0.8f);
            Func<float, float, Vec3f> on = (u, v) => { float f; return SackSkin(side, u / 0.0236f, v, 0.00035f, out f); };
            Vec2f[] crown =
            {
                new Vec2f(0f, 6.0f), new Vec2f(1.0f, 3.6f), new Vec2f(2.0f, 1.2f), new Vec2f(3.8f, 3.0f), new Vec2f(5.8f, 4.9f), new Vec2f(5.4f, 1.6f), new Vec2f(4.9f, -1.6f), new Vec2f(2.4f, -2.0f), new Vec2f(0f, -2.1f),
                new Vec2f(-2.4f, -2.0f), new Vec2f(-4.9f, -1.6f), new Vec2f(-5.4f, 1.6f), new Vec2f(-5.8f, 4.9f), new Vec2f(-3.8f, 3.0f), new Vec2f(-2.0f, 1.2f), new Vec2f(-1.0f, 3.6f),
            };
            ChemPatch(m, on, 0f, 8.6f, crown, 4, ink, ink);
            ChemStroke(m, on, -5.0f, 5.2f, 5.0f, 5.2f, 1.5f, ink);
            for (int i = -1; i <= 1; i++) ChemPatch(m, on, i * 6.0f, i == 0 ? 15.2f : 14.1f, ChemOval(1.15f, 1.15f, 10), 1, ink, ink);
            return ChemStand(m, 0.14f);
        }

        /// <summary>꼬인 밧줄의 칠: 세 가닥 사이의 골이 비스듬히 돈다.</summary>
        static Paint SackTwist(Paint rope, Paint groove, float turns, float w)
        {
            float k = V3.Step(0.35f, 0.95f, V3.Sin(w * 2f + turns * V3.Tau));
            return Paint.Lerp(rope, groove, k * 0.85f).Cavity(1f - 0.4f * k);
        }

        /// <summary>금화 한 닢: 테가 도톰하고 윗면에 왕관이 돋았다 (밑면은 보이지 않아 민짜다). 누운 채 가운데가 원점이다.</summary>
        static MeshData SackCoin()
        {
            Paint gold = Paint.Of(1f, 0.76f, 0.30f, 1f, 0.24f), deep = Paint.Of(0.66f, 0.40f, 0.10f, 1f, 0.36f);
            var half = Shapes.Lathe(ChemTurned(1, new[] { 5.6f, 0f, 5.6f, 0.55f, 5.3f, 0.80f, 4.6f, 0.80f, 4.3f, 0.50f, 0f, 0.50f }), 16, gold, 35f, null, (a, y) => y > 0.00045f && y < 0.00052f ? deep : gold);
            Func<float, float, Vec3f> on = (u, v) => V3.Of(u, 0.00068f, v);
            var mark = new[] { new Vec2f(0f, 2.8f), new Vec2f(0.9f, 0.6f), new Vec2f(2.7f, 2.2f), new Vec2f(2.2f, -1.8f), new Vec2f(-2.2f, -1.8f), new Vec2f(-2.7f, 2.2f), new Vec2f(-0.9f, 0.6f) };
            ChemPatch(half, on, 0f, 0f, mark, 1, gold, gold);
            return new MeshData().Append(half).Append(Shapes.Lathe(ChemTurned(1, new[] { 5.6f, 0f, 5.3f, 0.5f, 0f, 0.5f }), 16, gold, 35f), Xform.RotX(180f));
        }
    }
}
