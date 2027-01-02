using System;

namespace RiggedScale.Core
{
    /// <summary>
    /// 소품의 그림(아이콘)을 CPU로 그린다. 게임에 나오는 3D 모델을 그대로 써서, 가방과 상점의 그림이 저울 위의 물건과 같게 한다.
    /// 카메라도 셰이더도 쓰지 않는다. 빛은 RsLit.shader의 느낌을 싸게 흉내 낸다: 왼쪽 위의 따뜻한 등, 차고 옅은 앞빛, 오른쪽 뒤의 붉은 네온.
    /// 부를 때마다 버퍼를 새로 잡고 바뀌는 정적 값을 쓰지 않으므로 어느 스레드에서 불러도 되고, 같은 입력이면 늘 같은 그림이다.
    /// </summary>
    public static class ItemIcon
    {
        public const int Px = 160;

        const int Super = 3;                // 한 점을 가로세로 3개로 나눠 그려 섞는다
        const float Wide = 0.86f;           // 모델이 차지하는 폭

        /// <summary>화면에 필요한 그림 전부: 소품 30종과 현금, 압축 금괴. 부를 때마다 새 배열이다.</summary>
        public static string[] Ids
        {
            get
            {
                ItemDef[] all = Stage2Items.All();
                var ids = new string[all.Length + 2];
                for (int i = 0; i < all.Length; i++) ids[i] = all[i].id;
                ids[all.Length] = ItemModels.Cash;
                ids[all.Length + 1] = ItemModels.CompressedGold;
                return ids;
            }
        }

        /// <summary>
        /// 소품 하나의 그림. RGBA32이고 알파는 곱하지 않은 값이다. 첫 줄이 맨 아래 줄이라 Texture2D.LoadRawTextureData에 그대로 넣는다.
        /// </summary>
        public static byte[] Draw(ItemDef def, int px)
        {
            if (def == null) throw new ArgumentNullException("def");
            return Draw(def.id, ItemModels.BoxOf(def), ItemLook.Rgb(def), px);
        }

        /// <summary>정의가 없는 모델(현금, 압축 금괴, 보스의 추)의 그림. box는 모르는 id를 상자로 그릴 때의 크기다 (m).</summary>
        public static byte[] Draw(string modelId, Vec3f box, int px)
        {
            return Draw(modelId, box, V3.One, px);
        }

        static byte[] Draw(string id, Vec3f box, Vec3f tint, int px)
        {
            if (px < 8 || px > 1024) throw new ArgumentOutOfRangeException("px", "그림의 한 변은 8~1024다");
            MeshData m = id != null && ItemModels.Has(id) ? ItemModels.Build(id)
                : Shapes.Box(Side(box.x), Side(box.y), Side(box.z), Side(Math.Min(box.x, Math.Min(box.y, box.z))) * 0.12f, Paint.White.Tinted(1f));
            return new Picture(m, ViewOf(id), tint, px).Run();
        }

        static float Side(float v) { return v > 0.001f ? v : 0.001f; }

        /// <summary>보는 각과 그 모델에만 주는 빛.</summary>
        struct View
        {
            public float yaw, pitch;
            public Vec3f heat;              // 달군 쇠가 스스로 내는 빛
            public float bright;            // 노출에 곱한다
        }

        // 기본은 오른쪽으로 30° 돌리고 35° 내려다본다. 납작한 것은 더 위에서, 얼굴과 글자가 있는 것은 그쪽이 보이게 돌린다
        static View ViewOf(string id)
        {
            switch (id)
            {
                case ItemModels.CompressedGold: return At(-32f, 36f);
                case ItemModels.Cash: return At(8f, 28f);
                case PrototypeContent.Magnet: return At(-22f, 30f);
                case PrototypeContent.CoinRoll: return At(-32f, 36f);
                case PrototypeContent.Lead: return At(12f, 42f);
                case PrototypeContent.Cloth: return At(24f, 50f, 0.90f);
                case Stage2Items.Rug: return At(38f, 54f, 0.85f);
                case Stage2Items.IronPlate: return At(24f, 52f, 0.85f);
                case Stage2Items.DryIce: return At(-40f, 34f, 1.1f);
                case Stage2Items.HotIron:
                    View hot = At(30f, 38f);
                    hot.heat = V3.Of(0.045f, 0.007f, 0.001f);        // ItemMood이 달군 쇠에 더하는 빛
                    return hot;
                case Stage2Items.Gunpowder: return At(-34f, 32f);
                case Stage2Items.TinPlate: return At(4f, 48f);
                case Stage2Items.GiltLeaf: return At(-24f, 30f);
                case Stage2Items.StampDie: return At(24f, 34f);
                case Stage2Items.FalseBase: return At(-13f, 42f);
                case Stage2Items.Drill: return At(4f, 48f);
                case Stage2Items.Acid: return At(-30f, 28f);
                case Stage2Items.Polish: return At(14f, 40f);
                case Stage2Items.C4: return At(20f, 36f);
                case Stage2Items.Ghost: return At(14f, 28f, 1.6f);
                case Stage2Items.LeadShot: return At(24f, 42f, 1.25f);
                case PrototypeContent.Ice: return At(30f, 35f, 1.15f);
                default: return At(30f, 35f);
            }
        }

        static View At(float yaw, float pitch, float bright = 1f)
        {
            return new View { yaw = yaw, pitch = pitch, heat = V3.Zero, bright = bright };
        }

        /// <summary>그림 한 장을 그리는 동안의 버퍼와 식.</summary>
        sealed class Picture
        {
            struct Vert
            {
                public float x, y, z;           // 방 좌표 (모델을 돌린 뒤, m)
                public float nx, ny, nz;
                public float r, g, b;           // 리니어
                public float metal, rough, glow, open, clear;
                public float lx, ly, lz;        // 모델 좌표: 잡음을 붙인다
            }

            struct Rgb
            {
                public float r, g, b;
                public Rgb(float r, float g, float b) { this.r = r; this.g = g; this.b = b; }
            }

            const int LightSize = 256, FloorSize = 64;
            const float Unit = 1f / 255f;

            // 빛의 방향 (빛이 있는 쪽, 방 좌표). x는 화면 오른쪽, z는 화면 안쪽이다
            static readonly Vec3f Key = V3.Norm(V3.Of(-0.62f, 0.80f, -0.42f));
            static readonly Vec3f Cool = V3.Norm(V3.Of(0.35f, 0.25f, -0.90f));
            static readonly Vec3f Neon = V3.Norm(V3.Of(0.86f, 0.22f, 0.40f));
            static readonly Rgb KeyColor = new Rgb(3.20f, 2.68f, 2.02f), CoolColor = new Rgb(0.17f, 0.23f, 0.34f), NeonColor = new Rgb(2.60f, 0.42f, 0.62f);
            // 위에 걸린 넓은 조명 상자: 금속이 이것을 되비춘다
            static readonly Vec3f BoxDir = V3.Norm(V3.Of(-0.34f, 0.74f, 0.50f));
            static readonly Vec3f BoxSide = V3.Norm(V3.Cross(BoxDir, V3.Of(0f, 0f, 1f))), BoxUp = V3.Cross(BoxSide, BoxDir);

            readonly View view;
            readonly int px, w;
            readonly Vert[] v;
            readonly int[] tri;
            readonly bool[] clearTri;
            readonly float[] sx, sy, sz;        // 화면 자리와 깊이 (작은 점 단위, 깊이는 m)
            readonly float[] bx, by, bz;        // 등에서 본 자리
            readonly float[] depth, lightMap;
            readonly int[] hit;                 // 불투명한 면
            int[] clearA, clearB;               // 비치는 면의 앞과 그 뒤
            float[] depthA, depthB;
            readonly byte[] noise;
            readonly Vec3f eye;                 // 물체에서 눈으로
            readonly float sinP, cosP;
            Vec3f lightSide, lightUp, lightMid;
            readonly float[] spotX = new float[9], spotY = new float[9];      // 그림자 지도를 읽는 자리
            float lightScale, floorY, radius, perPixel, midX, midY;
            float[] floor;
            float outR, outG, outB, outA;       // 방금 칠한 값

            public Picture(MeshData m, View view, Vec3f tint, int px)
            {
                this.view = view;
                this.px = px;
                w = px * Super;
                noise = Tables.Noise;
                sinP = V3.Sin(view.pitch * V3.Deg);
                cosP = V3.Cos(view.pitch * V3.Deg);
                eye = V3.Of(0f, sinP, -cosP);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.3999632f, reach = 1.2f + (i * 5 % 9) * 0.33f;
                    spotX[i] = V3.Cos(a) * reach;
                    spotY[i] = V3.Sin(a) * reach;
                }
                tri = m.tri.ToArray();
                int n = m.VertexCount;
                v = new Vert[n];
                sx = new float[n]; sy = new float[n]; sz = new float[n];
                bx = new float[n]; by = new float[n]; bz = new float[n];
                depth = new float[w * w];
                hit = new int[w * w];
                lightMap = new float[LightSize * LightSize];
                Xform turn = Xform.RotY(view.yaw);
                for (int i = 0; i < n; i++)
                {
                    Vec3f p = turn.Point(m.pos[i]), q = turn.Dir(m.nrm[i]);
                    Paint c = m.paint[i];
                    v[i] = new Vert
                    {
                        x = p.x, y = p.y, z = p.z, nx = q.x, ny = q.y, nz = q.z,
                        r = Linear(c.r) * V3.Mix(1f, Linear(tint.x), c.tint), g = Linear(c.g) * V3.Mix(1f, Linear(tint.y), c.tint), b = Linear(c.b) * V3.Mix(1f, Linear(tint.z), c.tint),
                        metal = V3.Clamp01(c.metal), clear = V3.Clamp01(-c.metal), rough = V3.Clamp01(c.rough), glow = c.glow, open = V3.Clamp01(c.cavity),
                        lx = m.pos[i].x, ly = m.pos[i].y, lz = m.pos[i].z,
                    };
                }
                clearTri = new bool[tri.Length / 3];
                for (int t = 0; t < clearTri.Length; t++) clearTri[t] = v[tri[t * 3]].clear + v[tri[t * 3 + 1]].clear + v[tri[t * 3 + 2]].clear > 1.5f;
            }

            public byte[] Run()
            {
                Place();
                bool anyClear = false;
                for (int t = 0; t < clearTri.Length; t++) anyClear |= clearTri[t];

                Fill(lightMap, float.MaxValue);
                Raster(bx, by, bz, LightSize, lightMap, null, false, false, null);
                Fill(depth, float.MaxValue);
                for (int i = 0; i < hit.Length; i++) hit[i] = -1;
                Raster(sx, sy, sz, w, depth, hit, false, true, null);
                if (anyClear)
                {
                    depthA = new float[w * w]; depthB = new float[w * w];
                    clearA = new int[w * w]; clearB = new int[w * w];
                    Fill(depthA, float.MaxValue);
                    Fill(depthB, float.MaxValue);
                    for (int i = 0; i < clearA.Length; i++) { clearA[i] = -1; clearB[i] = -1; }
                    Raster(sx, sy, sz, w, depthA, clearA, true, true, null);
                    Raster(sx, sy, sz, w, depthB, clearB, true, false, depthA);
                }
                MakeFloor();
                var sum = new float[px * px * 4];
                var body = new float[px * px];
                Shade(sum, body);
                return Finish(sum, body);
            }

            // ───── 자리 잡기 ─────

            void Place()
            {
                float loX = float.MaxValue, hiX = -float.MaxValue, loY = float.MaxValue, hiY = -float.MaxValue;
                float cx = 0f, cy = 0f, cz = 0f;
                floorY = float.MaxValue;
                for (int i = 0; i < v.Length; i++)
                {
                    float x = v[i].x, y = v[i].y * cosP + v[i].z * sinP;
                    if (x < loX) loX = x;
                    if (x > hiX) hiX = x;
                    if (y < loY) loY = y;
                    if (y > hiY) hiY = y;
                    if (v[i].y < floorY) floorY = v[i].y;
                    sx[i] = x;
                    sy[i] = y;
                    sz[i] = v[i].z * cosP - v[i].y * sinP;
                    cx += v[i].x; cy += v[i].y; cz += v[i].z;
                }
                cx /= v.Length; cy /= v.Length; cz /= v.Length;
                midX = (loX + hiX) * 0.5f;
                midY = (loY + hiY) * 0.5f;
                perPixel = Math.Max(hiX - loX, hiY - loY) / (Wide * w);        // 작은 점 하나의 크기 (m)
                for (int i = 0; i < v.Length; i++)
                {
                    sx[i] = (sx[i] - midX) / perPixel + w * 0.5f;
                    sy[i] = (sy[i] - midY) / perPixel + w * 0.5f;
                    float d = V3.Len(V3.Of(v[i].x - cx, v[i].y - cy, v[i].z - cz));
                    if (d > radius) radius = d;
                }
                // 등에서 본 자리: 그림자 지도
                lightSide = V3.Norm(V3.Cross(Key, V3.Up));
                lightUp = V3.Cross(lightSide, Key);
                lightMid = V3.Of(cx, cy, cz);
                lightScale = LightSize * 0.48f / radius;
                for (int i = 0; i < v.Length; i++) ToLight(v[i].x, v[i].y, v[i].z, out bx[i], out by[i], out bz[i]);
            }

            void ToLight(float x, float y, float z, out float u, out float t, out float d)
            {
                x -= lightMid.x; y -= lightMid.y; z -= lightMid.z;
                u = (x * lightSide.x + y * lightSide.y + z * lightSide.z) * lightScale + LightSize * 0.5f;
                t = (x * lightUp.x + y * lightUp.y + z * lightUp.z) * lightScale + LightSize * 0.5f;
                d = -(x * Key.x + y * Key.y + z * Key.z);
            }

            // ───── 삼각형 채우기 ─────

            /// <summary>삼각형을 채워 가장 가까운 깊이와 그 번호를 남긴다. behind를 주면 그 깊이보다 뒤에 있는 것만 본다.</summary>
            void Raster(float[] x, float[] y, float[] z, int size, float[] near, int[] id, bool clear, bool cull, float[] behind)
            {
                for (int t = 0; t < clearTri.Length; t++)
                {
                    if (clearTri[t] != clear) continue;
                    int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2];
                    float area = (x[b] - x[a]) * (y[c] - y[a]) - (x[c] - x[a]) * (y[b] - y[a]);
                    if (area >= 0f)
                    {
                        // 앞에서 볼 때 시계 방향이 앞면이다
                        if (cull || area == 0f) continue;
                    }
                    else
                    {
                        int s = b; b = c; c = s;
                        area = -area;
                    }
                    float ax = x[a], ay = y[a], ex = x[b], ey = y[b], fx = x[c], fy = y[c];
                    int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ax, Math.Min(ex, fx)) - 0.5f)), x1 = Math.Min(size - 1, (int)Math.Floor(Math.Max(ax, Math.Max(ex, fx)) - 0.5f));
                    int y0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ay, Math.Min(ey, fy)) - 0.5f)), y1 = Math.Min(size - 1, (int)Math.Floor(Math.Max(ay, Math.Max(ey, fy)) - 0.5f));
                    if (x0 > x1 || y0 > y1) continue;
                    float inv = 1f / area, za = z[a], zb = (z[b] - za) * inv, zc = (z[c] - za) * inv;
                    float bdx = fy - ay, bdy = ax - fx, cdx = ay - ey, cdy = ex - ax;           // 두 무게가 한 점마다 바뀌는 양
                    for (int j = y0; j <= y1; j++)
                    {
                        float qy = j + 0.5f - ay, qx = x0 + 0.5f - ax;
                        float wb = qx * bdx + qy * bdy, wc = qx * cdx + qy * cdy;
                        int at = j * size + x0;
                        for (int i = x0; i <= x1; i++, at++, wb += bdx, wc += cdx)
                        {
                            if (wb < 0f || wc < 0f || wb + wc > area) continue;
                            float d = za + wb * zb + wc * zc;
                            if (d >= near[at]) continue;
                            if (behind != null && d < behind[at] + 0.0004f) continue;
                            near[at] = d;
                            if (id != null) id[at] = t;
                        }
                    }
                }
            }

            // ───── 칠하기 ─────

            // 속이 꽉 찬 점은 아홉 가운데 다섯만 칠하고 나머지 몫은 옆이 진다. 윤곽이 지나는 점만 아홉을 다 칠한다
            static readonly int[] Share = { 2, 0, 2, 0, 1, 0, 2, 0, 2 };

            /// <summary>작은 점 아홉을 칠해 화면의 점마다 모은다. sum은 알파를 곱한 화면 값, body는 모델이 덮은 정도다.</summary>
            void Shade(float[] sum, float[] body)
            {
                const int all = Super * Super;
                float expose = Exposure();
                for (int p = 0; p < px * px; p++)
                {
                    int x = p % px * Super, y = p / px * Super, first = y * w + x, full = 0;
                    for (int k = 0; k < all; k++) if (Seen(first + k / Super * w + k % Super)) full++;
                    if (full == 0) continue;
                    body[p] = full / (float)all;
                    for (int k = 0; k < all; k++)
                    {
                        int share = full == all ? Share[k] : 1;
                        if (share == 0 || !Sample(x + k % Super, y + k / Super)) continue;
                        // 색을 조금씩 섞어, 아주 밝은 곳은 제 색에 붙어 있지 않고 희게 바랜다
                        float r = outR * expose, g = outG * expose, b = outB * expose, mix = Math.Min(0.10f, (r + g + b) * 0.018f), a = outA * share / all;
                        // 섞는 일은 화면 값(sRGB)으로 한다: 빛의 양으로 섞으면 어두운 바탕에서 윤곽이 톱니로 보인다
                        sum[p * 4] += Screen(r + mix) * a;
                        sum[p * 4 + 1] += Screen(g + mix) * a;
                        sum[p * 4 + 2] += Screen(b + mix) * a;
                        sum[p * 4 + 3] += a;
                    }
                }
            }

            // 검은 물건은 조금 밝게, 흰 물건은 조금 어둡게: 어느 것이나 어두운 판 위에서 읽힌다. 드문드문 칠해 보고 정한다
            float Exposure()
            {
                double sum = 0.0;
                int count = 0, step = Math.Max(1, px / 50) * Super;
                for (int j = 1; j < w; j += step)
                    for (int i = 1; i < w; i += step)
                    {
                        if (!Sample(i, j)) continue;
                        sum += Math.Log(0.01f + outR * 0.30f + outG * 0.59f + outB * 0.11f);
                        count++;
                    }
                if (count == 0) return view.bright;
                return V3.Clamp((float)Math.Pow(0.30 / Math.Exp(sum / count), 0.60), 0.6f, 3.2f) * view.bright;
            }

            /// <summary>작은 점 하나를 칠해 out 값에 둔다. 아무것도 없는 자리면 거짓이다.</summary>
            bool Sample(int i, int j)
            {
                int at = j * w + i;
                if (!Seen(at)) return false;
                outR = outG = outB = outA = 0f;
                if (hit[at] >= 0) Solid(hit[at], i, j);
                if (clearA != null && clearA[at] >= 0 && depthA[at] <= depth[at]) Glass(at, clearA[at], i, j);
                return true;
            }

            bool Seen(int at) { return hit[at] >= 0 || (clearA != null && clearA[at] >= 0); }

            /// <summary>삼각형 t에서 작은 점 (i, j)의 값을 섞어 낸다.</summary>
            void Read(int t, int i, int j, out Vert o)
            {
                int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2];
                ref Vert A = ref v[a], B = ref v[b], C = ref v[c];
                float ax = sx[a], ay = sy[a], ex = sx[b] - ax, ey = sy[b] - ay, fx = sx[c] - ax, fy = sy[c] - ay;
                float inv = 1f / (ex * fy - fx * ey), qx = i + 0.5f - ax, qy = j + 0.5f - ay;
                float kb = (qx * fy - fx * qy) * inv, kc = (ex * qy - qx * ey) * inv, ka = 1f - kb - kc;
                o.x = A.x * ka + B.x * kb + C.x * kc;
                o.y = A.y * ka + B.y * kb + C.y * kc;
                o.z = A.z * ka + B.z * kb + C.z * kc;
                float nx = A.nx * ka + B.nx * kb + C.nx * kc, ny = A.ny * ka + B.ny * kb + C.ny * kc, nz = A.nz * ka + B.nz * kb + C.nz * kc;
                float l = nx * nx + ny * ny + nz * nz;
                l = l < 1e-12f ? 1f : 1f / (float)Math.Sqrt(l);
                o.nx = nx * l; o.ny = ny * l; o.nz = nz * l;
                o.r = A.r * ka + B.r * kb + C.r * kc;
                o.g = A.g * ka + B.g * kb + C.g * kc;
                o.b = A.b * ka + B.b * kb + C.b * kc;
                o.metal = A.metal * ka + B.metal * kb + C.metal * kc;
                o.rough = A.rough * ka + B.rough * kb + C.rough * kc;
                o.glow = A.glow * ka + B.glow * kb + C.glow * kc;
                o.open = A.open * ka + B.open * kb + C.open * kc;
                o.clear = A.clear * ka + B.clear * kb + C.clear * kc;
                o.lx = A.lx * ka + B.lx * kb + C.lx * kc;
                o.ly = A.ly * ka + B.ly * kb + C.ly * kc;
                o.lz = A.lz * ka + B.lz * kb + C.lz * kc;
            }

            // 가장 넓게 보이는 면으로 잡음을 덮는다 (RsLit의 Grain). 돌려주는 값은 잡음 타일의 자리
            static int Grain(ref Vert s, float scale)
            {
                float ax = Math.Abs(s.nx), ay = Math.Abs(s.ny), az = Math.Abs(s.nz), a, b;
                if (ay >= ax && ay >= az) { a = s.lx; b = s.lz; }
                else if (ax >= az) { a = s.lz; b = s.ly; }
                else { a = s.lx; b = s.ly; }
                const int n = NoirTextures.NoiseSize;
                int x = (int)((a * scale + 8f) * n) & (n - 1), y = (int)((b * scale + 8f) * n) & (n - 1);
                return (y * n + x) * 4;
            }

            void Solid(int t, int i, int j)
            {
                Vert s;
                Read(t, i, j, out s);
                int big = Grain(ref s, 9f), fine = Grain(ref s, 31f);
                float metal = s.metal;
                // 바닥에 닿는 곳은 어둡다
                float open = s.open * (1f - 0.45f * V3.Clamp01(0.75f - s.ny) * (1f - Smooth((s.y - floorY) / (radius * 0.55f))));
                float worn = 1f + (Smooth((noise[big] * Unit - 0.25f) * 2f) - 1f) * (0.35f + 0.4f * (1f - open));
                float rough = s.rough + (noise[big + 3] * Unit - 0.5f) * 0.17f * metal + (noise[fine + 2] * Unit - 0.5f) * 0.10f + (1f - open) * 0.18f;
                rough = V3.Clamp(rough, 0.13f, 1f);
                float shade = V3.Mix(0.62f, 1.06f, worn * (0.35f + 0.65f * open));
                float r = s.r * shade, g = s.g * shade, b = s.b * shade;
                float bump = 0.05f + 0.05f * rough;
                float nx = s.nx + (noise[fine] * Unit - 0.5f) * bump, ny = s.ny + (noise[fine + 1] * Unit - 0.5f) * bump, nz = s.nz + (noise[fine + 3] * Unit - 0.5f) * bump;
                float l = 1f / (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx *= l; ny *= l; nz *= l;
                float sheen = V3.Clamp01(s.rough * 10f - 9f) * 0.45f;

                float nv = V3.Clamp01(nx * eye.x + ny * eye.y + nz * eye.z);
                float f0r = V3.Mix(0.04f, r, metal), f0g = V3.Mix(0.04f, g, metal), f0b = V3.Mix(0.04f, b, metal);
                float dr = r * (1f - metal), dg = g * (1f - metal), db = b * (1f - metal);
                float edge = 1f - nv, edge2 = edge * edge;

                // 등
                float nk = nx * Key.x + ny * Key.y + nz * Key.z, lit = Lit(ref s, nx, ny, nz, i, j);
                float nl = V3.Clamp01(nk) * lit;
                float spec = nl > 0f ? Gloss(nx, ny, nz, nv, nk, Key, rough, 0.05f) * nl * (0.4f + 0.6f * open) : 0f;
                float fuzz = sheen * edge2 * (float)Math.Sqrt(edge) * V3.Clamp01(nk * 0.6f + 0.4f) * (0.4f + 0.6f * lit) * 1.6f;
                float mk = metal * 0.10f;           // 금속도 조금은 흩는다
                float cr = KeyColor.r * ((dr + r * mk) * nl + f0r * spec + r * fuzz);
                float cg = KeyColor.g * ((dg + g * mk) * nl + f0g * spec + g * fuzz);
                float cb = KeyColor.b * ((db + b * mk) * nl + f0b * spec + b * fuzz);

                // 앞의 찬 빛: 그늘을 조금 연다
                float wrap = V3.Clamp01((nx * Cool.x + ny * Cool.y + nz * Cool.z) * 0.6f + 0.4f) * open;
                cr += CoolColor.r * wrap * (dr + r * sheen * edge2);
                cg += CoolColor.g * wrap * (dg + g * sheen * edge2);
                cb += CoolColor.b * wrap * (db + b * sheen * edge2);

                // 오른쪽 뒤의 네온: 윤곽을 붉게 두른다
                float nn = V3.Clamp01((nx * Neon.x + ny * Neon.y + nz * Neon.z) * 0.85f + 0.15f) * open;
                float rim = nn * (0.05f + 0.55f * edge2 * edge) + nn * Gloss(nx, ny, nz, nv, nn, Neon, Math.Max(rough, 0.3f), 0.08f) * 0.05f;
                cr += NeonColor.r * (nn * dr * 0.34f + rim * (0.25f + f0r));
                cg += NeonColor.g * (nn * dg * 0.34f + rim * (0.25f + f0g));
                cb += NeonColor.b * (nn * db * 0.34f + rim * (0.25f + f0b));

                // 방의 어둠과 되비침
                float up = ny * 0.5f + 0.5f;
                cr += dr * open * (0.05f + 0.09f * up);
                cg += dg * open * (0.042f + 0.085f * up);
                cb += db * open * (0.045f + 0.10f * up);
                float rx = 2f * (nx * eye.x + ny * eye.y + nz * eye.z);
                // 방이 가까이 있는 것처럼 자리에 따라 조금 다른 곳을 되비춘다: 평평한 면에도 밝기가 흐른다
                float near = 0.42f / radius;
                Rgb room = Studio(rx * nx - eye.x + (s.x - lightMid.x) * near, rx * ny - eye.y + (s.y - lightMid.y) * near, rx * nz - eye.z + (s.z - lightMid.z) * near, rough);
                float c0 = 1f - rough, a4 = Math.Min(c0 * c0, (float)Math.Exp(-6.432f * nv)) * c0 + 0.0425f - 0.0275f * rough;
                float ka = -1.04f * a4 + 1.04f - 0.572f * rough, kb = 1.04f * a4 - 0.04f + 0.022f * rough;
                float seen = 0.15f + 0.85f * open * open;
                cr += room.r * (f0r * ka + kb) * seen;
                cg += room.g * (f0g * ka + kb) * seen;
                cb += room.b * (f0b * ka + kb) * seen;

                outR = cr + r * s.glow + view.heat.x;
                outG = cg + g * s.glow + view.heat.y;
                outB = cb + b * s.glow + view.heat.z;
                outA = 1f;
            }

            /// <summary>얼음과 유리: 뒤의 면이 비쳐 겹치고, 스치는 가장자리가 밝다. 이미 칠한 불투명한 것 위에 덮는다.</summary>
            void Glass(int at, int front, int i, int j)
            {
                Vert s;
                Read(front, i, j, out s);
                float thick = 0f, inR = 0f, inG = 0f, inB = 0f;
                int back = clearB[at];
                if (back >= 0 && depthB[at] < depth[at])
                {
                    // 뒷면: 안에서 본 면이 등빛을 되비춘다
                    Vert q;
                    Read(back, i, j, out q);
                    thick = depthB[at] - depthA[at];
                    float f = q.nx * eye.x + q.ny * eye.y + q.nz * eye.z, sign = f < 0f ? -1f : 1f;
                    float d = 2f * f * sign;
                    Rgb far = Studio(d * q.nx * sign - eye.x, d * q.ny * sign - eye.y, d * q.nz * sign - eye.z, 0.25f);
                    float e = 1f - Math.Abs(f), k = 0.10f + 0.5f * e * e;
                    float through = V3.Clamp01(-(q.nx * Key.x + q.ny * Key.y + q.nz * Key.z));
                    inR = q.r * (far.r * k + through * through * 0.55f);
                    inG = q.g * (far.g * k + through * through * 0.55f);
                    inB = q.b * (far.b * k + through * through * 0.55f);
                }
                int crack = Grain(ref s, 17f);
                float nv = V3.Clamp01(s.nx * eye.x + s.ny * eye.y + s.nz * eye.z), edge = 1f - nv;
                float vein = Smooth((noise[crack + 3] * Unit * 0.6f + noise[crack] * Unit * 0.5f - 0.66f) / 0.26f);
                float nk = s.nx * Key.x + s.ny * Key.y + s.nz * Key.z, half = 0.5f + 0.5f * nk;
                float body = 0.10f + 0.22f * half * half + 0.22f * vein + 0.50f * edge * edge;
                float fres = 0.04f + 0.96f * edge * edge * edge * edge;
                float dn = 2f * (s.nx * eye.x + s.ny * eye.y + s.nz * eye.z);
                Rgb room = Studio(dn * s.nx - eye.x, dn * s.ny - eye.y, dn * s.nz - eye.z, s.rough);
                float spec = nk > 0f ? Math.Min(12f, Gloss(s.nx, s.ny, s.nz, nv, nk, Key, Math.Max(0.12f, s.rough), 0.03f) * nk) * 0.05f : 0f;
                float nn = V3.Clamp01(s.nx * Neon.x + s.ny * Neon.y + s.nz * Neon.z) * edge * edge;

                float cr = inR + KeyColor.r * (s.r * body + spec) + room.r * fres + NeonColor.r * nn * 0.45f + CoolColor.r * s.r * 0.6f + s.r * s.glow;
                float cg = inG + KeyColor.g * (s.g * body + spec) + room.g * fres + NeonColor.g * nn * 0.45f + CoolColor.g * s.g * 0.6f + s.g * s.glow;
                float cb = inB + KeyColor.b * (s.b * body + spec) + room.b * fres + NeonColor.b * nn * 0.45f + CoolColor.b * s.b * 0.6f + s.b * s.glow;
                // 두껍고 비스듬할수록 덜 비친다
                float a = V3.Clamp01(0.50f + 0.40f * edge + 0.25f * vein + V3.Clamp01(thick / (radius * 0.9f)) * 0.22f + spec);
                a = 1f - (1f - a) * s.clear;
                outR = cr + outR * (1f - a) * (0.3f + 0.7f * s.r);
                outG = cg + outG * (1f - a) * (0.3f + 0.7f * s.g);
                outB = cb + outB * (1f - a) * (0.3f + 0.7f * s.b);
                outA = outA + (1f - outA) * a;
            }

            // 등이 닿는 정도. 한 점의 작은 점 아홉이 서로 다른 자리를 두 번씩 읽어, 섞으면 부드러운 반그늘이 된다
            float Lit(ref Vert s, float nx, float ny, float nz, int i, int j)
            {
                float off = 2.2f / lightScale, u, t, d;
                ToLight(s.x + nx * off, s.y + ny * off, s.z + nz * off, out u, out t, out d);
                int spot = (i % 3) * 3 + j % 3;
                float cx = spotX[spot], cy = spotY[spot];
                float bias = 0.7f / lightScale;
                return (Tap(u + cx, t + cy, d - bias) + Tap(u - cx * 0.6f, t - cy * 0.6f, d - bias)) * 0.5f;
            }

            float Tap(float u, float t, float d)
            {
                int x = (int)u, y = (int)t;
                if (x < 0 || y < 0 || x >= LightSize || y >= LightSize) return 1f;
                return lightMap[y * LightSize + x] < d ? 0f : 1f;
            }

            /// <summary>빛 하나의 번들거림 (GGX). 가운데가 너무 튀지 않게 빛의 크기만큼 넓힌다.</summary>
            float Gloss(float nx, float ny, float nz, float nv, float nl, Vec3f l, float rough, float widen)
            {
                if (nl <= 0f) return 0f;
                float hx = l.x + eye.x, hy = l.y + eye.y, hz = l.z + eye.z, k = 1f / (float)Math.Sqrt(hx * hx + hy * hy + hz * hz);
                float nh = V3.Clamp01((nx * hx + ny * hy + nz * hz) * k);
                float a = rough * rough, wide = Math.Min(1f, a + widen), t = nh * nh * (wide * wide - 1f) + 1f, h = a * 0.5f;
                return a * a / (t * t) * 0.25f / ((nl * (1f - h) + h) * ((nv + 1e-3f) * (1f - h) + h));
            }

            /// <summary>r 쪽을 보면 보이는 작업실: 위의 밝은 조명 상자, 어두운 지평선, 따뜻한 바닥, 오른쪽의 네온.</summary>
            static Rgb Studio(float x, float y, float z, float rough)
            {
                float soft = 0.08f + rough * 0.9f;
                // 어두운 방: 위는 옅게 밝고 지평선은 어둡고 바닥은 등빛을 받는다
                float up = Smooth(y * 1.1f + 0.1f), down = Smooth(-y * 1.4f - 0.05f + rough * 0.2f);
                float r = 0.030f + 0.24f * up + 0.42f * down, g = 0.026f + 0.21f * up + 0.27f * down, b = 0.030f + 0.21f * up + 0.15f * down;
                // 앞의 반사판
                float card = Smooth((-z + 0.15f + rough * 0.4f) / (0.9f + rough * 0.4f)) * Smooth((y + 0.45f + rough * 0.3f) / (1.1f + rough * 0.3f));
                r += 0.50f * card; g += 0.45f * card; b += 0.42f * card;
                // 조명 상자
                float d = x * BoxDir.x + y * BoxDir.y + z * BoxDir.z;
                if (d > 0.05f)
                {
                    float u = Math.Abs(x * BoxSide.x + y * BoxSide.y + z * BoxSide.z) / d, t = Math.Abs(x * BoxUp.x + y * BoxUp.y + z * BoxUp.z) / d;
                    float e = Smooth((0.62f + soft - u) / (2f * soft)) * Smooth((0.42f + soft - t) / (2f * soft)) * Math.Min(1f, d * 4f) / (1f + rough * 0.6f);
                    r += 4.4f * e; g += 3.8f * e; b += 3.0f * e;
                }
                // 네온 줄
                float n = x * 0.90f + z * 0.32f, q = (y - 0.18f) / (0.16f + soft * 0.5f);
                if (n > 0.3f)
                {
                    float e = Smooth((n - 0.55f + rough * 0.25f) / (0.25f + rough * 0.4f)) / (1f + q * q * q * q) / (1f + rough);
                    r += 1.25f * e; g += 0.17f * e; b += 0.30f * e;
                }
                return new Rgb(r, g, b);
            }

            // ───── 바닥 그림자와 마무리 ─────

            // 위에서 내려다본 자국을 뭉갠 것: 바닥에 가까운 곳일수록 짙다
            void MakeFloor()
            {
                const int n = FloorSize;
                var gx = new float[v.Length];
                var gz = new float[v.Length];
                var gy = new float[v.Length];
                float s = n * 0.5f / (radius * 1.7f), top = Math.Max(0.006f, radius * 0.7f);
                for (int i = 0; i < v.Length; i++)
                {
                    gx[i] = (v[i].x - lightMid.x) * s + n * 0.5f;
                    gz[i] = (v[i].z - lightMid.z) * s + n * 0.5f;
                    gy[i] = v[i].y - floorY;
                }
                var low = new float[n * n];
                Fill(low, float.MaxValue);
                Raster(gx, gz, gy, n, low, null, false, false, null);
                Raster(gx, gz, gy, n, low, null, true, false, null);
                floor = new float[n * n];
                for (int i = 0; i < low.Length; i++) floor[i] = low[i] == float.MaxValue ? 0f : V3.Clamp01(1.1f - low[i] / top);
                for (int pass = 0; pass < 2; pass++) floor = Blur(floor, n, 2);
            }

            static float[] Blur(float[] src, int n, int radius)
            {
                var a = new float[n * n];
                var o = new float[n * n];
                float k = 1f / (radius * 2 + 1);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        for (int d = -radius; d <= radius; d++)
                            if (x + d >= 0 && x + d < n) a[y * n + x] += src[y * n + x + d] * k;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        for (int d = -radius; d <= radius; d++)
                            if (y + d >= 0 && y + d < n) o[y * n + x] += a[(y + d) * n + x] * k;
                return o;
            }

            // 점 (i, j)를 지나는 눈길이 바닥에 닿는 자리의 그림자
            float FloorAt(int i, int j)
            {
                float x = ((i + 0.5f) * Super - w * 0.5f) * perPixel + midX, y = ((j + 0.5f) * Super - w * 0.5f) * perPixel + midY;
                float z = (y - floorY * cosP) / sinP, s = FloorSize * 0.5f / (radius * 1.7f);
                float u = (x - lightMid.x) * s + FloorSize * 0.5f - 1.2f - 0.5f, t = (z - lightMid.z) * s + FloorSize * 0.5f - 0.4f - 0.5f;
                int x0 = (int)Math.Floor(u), y0 = (int)Math.Floor(t);
                if (x0 < 0 || y0 < 0 || x0 >= FloorSize - 1 || y0 >= FloorSize - 1) return 0f;
                float fx = u - x0, fy = t - y0;
                int at = y0 * FloorSize + x0;
                float k = V3.Mix(V3.Mix(floor[at], floor[at + 1], fx), V3.Mix(floor[at + FloorSize], floor[at + FloorSize + 1], fx), fy);
                // 그림의 가장자리에서는 사라진다
                float ex = Math.Min(i, px - 1 - i) / (px * 0.07f), ey = Math.Min(j, px - 1 - j) / (px * 0.07f);
                return k * V3.Clamp01(ex) * V3.Clamp01(ey);
            }

            /// <summary>테두리와 바닥 그림자를 깔고 바이트로 옮긴다.</summary>
            byte[] Finish(float[] sum, float[] body)
            {
                var o = new byte[px * px * 4];
                int reach = Math.Max(1, (int)(px / 90f + 0.5f));
                for (int j = 0; j < px; j++)
                    for (int i = 0; i < px; i++)
                    {
                        int p = j * px + i, q = p * 4;
                        float r = sum[q], g = sum[q + 1], b = sum[q + 2], a = sum[q + 3];
                        if (body[p] < 0.999f)
                        {
                            // 가는 어두운 테두리와 바닥 그림자를 모델 뒤에 깐다
                            float line = 0f;
                            for (int y = Math.Max(0, j - reach); y <= Math.Min(px - 1, j + reach); y++)
                                for (int x = Math.Max(0, i - reach); x <= Math.Min(px - 1, i + reach); x++)
                                {
                                    float far = (float)Math.Sqrt((x - i) * (x - i) + (y - j) * (y - j));
                                    line = Math.Max(line, body[y * px + x] * V3.Clamp01(reach + 0.6f - far));
                                }
                            float under = 1f - (1f - line * 0.80f) * (1f - 0.62f * FloorAt(i, j));
                            under *= 1f - body[p];
                            r += under * 0.040f; g += under * 0.020f; b += under * 0.024f;
                            a += under;
                        }
                        if (a < 0.002f) continue;
                        float inv = 1f / a;
                        // 채도를 조금 올린다
                        const float vivid = 1.08f;
                        float grey = (r * 0.2126f + g * 0.7152f + b * 0.0722f) * inv;
                        o[q] = Byte(grey + (r * inv - grey) * vivid);
                        o[q + 1] = Byte(grey + (g * inv - grey) * vivid);
                        o[q + 2] = Byte(grey + (b * inv - grey) * vivid);
                        o[q + 3] = Byte(a);
                    }
                return o;
            }

            // ───── 작은 식 ─────

            static void Fill(float[] a, float value) { for (int i = 0; i < a.Length; i++) a[i] = value; }
            static float Smooth(float k) { k = V3.Clamp01(k); return k * k * (3f - 2f * k); }
            static float Linear(float c) { c = V3.Clamp01(c); return c * (c * (c * 0.305306011f + 0.682171111f) + 0.012522878f); }

            static byte Byte(float v) { return (byte)(V3.Clamp01(v) * 255f + 0.5f); }

            // 밝은 곳을 눌러 담고 화면 값으로 바꾼다
            static float Screen(float x)
            {
                x = Math.Max(0f, x) * 0.72f;
                float k = V3.Clamp01(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f));
                return Tables.Curve[(int)(k * (Tables.CurveSize - 1) + 0.5f)];
            }
        }

        // 표 두 장. 처음 쓸 때 한 번 만들고 다시는 바꾸지 않는다 (여러 스레드가 같이 와도 런타임이 한 번만 만든다)
        static class Tables
        {
            public const int CurveSize = 4096;
            public static readonly byte[] Noise = NoirTextures.NoiseTile();
            public static readonly float[] Curve = MakeCurve();

            static float[] MakeCurve()
            {
                var t = new float[CurveSize];
                for (int i = 0; i < t.Length; i++)
                {
                    float c = i / (float)(CurveSize - 1);
                    t[i] = c <= 0.0031308f ? c * 12.92f : 1.055f * (float)Math.Pow(c, 1f / 2.4f) - 0.055f;
                }
                return t;
            }
        }
    }
}
