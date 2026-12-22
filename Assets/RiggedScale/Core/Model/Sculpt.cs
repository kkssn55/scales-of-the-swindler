using System;
using System.Collections.Generic;

namespace RiggedScale.Core
{
    /// <summary>
    /// 거리 함수(SDF)로 빚는 살아 있는 모양: 쥐, 두꺼비, 손, 자루처럼 매끄럽게 이어지는 것. 음수가 속, 양수가 밖이다.
    /// 덩어리를 부드럽게 붙이고(Blend) 격자로 떠서(Mesh) 삼각형으로 만든다. 단위는 m.
    /// </summary>
    public static class Sculpt
    {
        public static float Ball(Vec3f p, Vec3f c, float r) { return V3.Dist(p, c) - r; }

        public static float Egg(Vec3f p, Vec3f c, float rx, float ry, float rz)
        {
            float x = (p.x - c.x) / rx, y = (p.y - c.y) / ry, z = (p.z - c.z) / rz;
            float k = (float)Math.Sqrt(x * x + y * y + z * z);
            float gx = x / rx, gy = y / ry, gz = z / rz;
            float g = (float)Math.Sqrt(gx * gx + gy * gy + gz * gz);
            return g < 1e-6f ? -Math.Min(rx, Math.Min(ry, rz)) : k * (k - 1f) / g;
        }

        /// <summary>굵기가 a에서 ra, b에서 rb인 둥근 막대.</summary>
        public static float Limb(Vec3f p, Vec3f a, Vec3f b, float ra, float rb)
        {
            Vec3f ab = V3.Sub(b, a), ap = V3.Sub(p, a);
            float k = V3.Clamp01(V3.Dot(ap, ab) / Math.Max(1e-12f, V3.Dot(ab, ab)));
            return V3.Dist(p, V3.Mad(a, ab, k)) - V3.Mix(ra, rb, k);
        }

        public static float Box(Vec3f p, Vec3f c, float hx, float hy, float hz, float round)
        {
            float x = Math.Abs(p.x - c.x) - hx + round, y = Math.Abs(p.y - c.y) - hy + round, z = Math.Abs(p.z - c.z) - hz + round;
            float ox = Math.Max(x, 0f), oy = Math.Max(y, 0f), oz = Math.Max(z, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy + oz * oz) + Math.Min(Math.Max(x, Math.Max(y, z)), 0f) - round;
        }

        /// <summary>y축으로 선 원기둥.</summary>
        public static float Can(Vec3f p, Vec3f c, float r, float half, float round)
        {
            float dx = p.x - c.x, dz = p.z - c.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz) - r + round, h = Math.Abs(p.y - c.y) - half + round;
            float od = Math.Max(d, 0f), oh = Math.Max(h, 0f);
            return (float)Math.Sqrt(od * od + oh * oh) + Math.Min(Math.Max(d, h), 0f) - round;
        }

        /// <summary>xz 평면에 누운 고리.</summary>
        public static float Ring(Vec3f p, Vec3f c, float r, float wire)
        {
            float dx = p.x - c.x, dz = p.z - c.z, q = (float)Math.Sqrt(dx * dx + dz * dz) - r, y = p.y - c.y;
            return (float)Math.Sqrt(q * q + y * y) - wire;
        }

        /// <summary>두 덩어리를 k만큼 부드럽게 붙인다.</summary>
        public static float Blend(float a, float b, float k)
        {
            float h = Math.Max(k - Math.Abs(a - b), 0f) / k;
            return Math.Min(a, b) - h * h * k * 0.25f;
        }

        /// <summary>a에서 b를 k만큼 부드럽게 파낸다.</summary>
        public static float Carve(float a, float b, float k) { return -Blend(-a, b, k); }

        /// <summary>
        /// 거리 함수를 삼각형으로 뜬다 (surface nets). cell은 격자 한 칸의 크기이고, 작을수록 곱고 느리다.
        /// 법선은 거리 함수의 기울기에서 얻으므로 격자가 성겨도 매끄럽다.
        /// </summary>
        public static MeshData Mesh(Func<Vec3f, float> sdf, Vec3f min, Vec3f max, float cell, Func<Vec3f, Vec3f, Paint> paint)
        {
            int nx = Math.Max(2, (int)Math.Ceiling((max.x - min.x) / cell)), ny = Math.Max(2, (int)Math.Ceiling((max.y - min.y) / cell)),
                nz = Math.Max(2, (int)Math.Ceiling((max.z - min.z) / cell));
            int sx = nx + 1, sy = ny + 1, sz = nz + 1;
            var d = new float[sx * sy * sz];
            for (int k = 0; k < sz; k++)
                for (int j = 0; j < sy; j++)
                    for (int i = 0; i < sx; i++)
                        d[(k * sy + j) * sx + i] = sdf(new Vec3f(min.x + i * cell, min.y + j * cell, min.z + k * cell));

            var m = new MeshData();
            var index = new int[nx * ny * nz];
            for (int i = 0; i < index.Length; i++) index[i] = -1;
            for (int k = 0; k < nz; k++)
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int at = (k * sy + j) * sx + i, inside = 0, crossings = 0;
                        float px = 0f, py = 0f, pz = 0f;
                        for (int c = 0; c < 8; c++) if (d[Corner(at, c, sx, sy)] < 0f) inside++;
                        if (inside == 0 || inside == 8) continue;
                        for (int e = 0; e < 12; e++)
                        {
                            int a = EdgeA[e], b = EdgeB[e];
                            float da = d[Corner(at, a, sx, sy)], db = d[Corner(at, b, sx, sy)];
                            if (da < 0f == db < 0f) continue;
                            float t = da / (da - db);
                            px += V3.Mix(a & 1, b & 1, t);
                            py += V3.Mix((a >> 1) & 1, (b >> 1) & 1, t);
                            pz += V3.Mix((a >> 2) & 1, (b >> 2) & 1, t);
                            crossings++;
                        }
                        var p = new Vec3f(min.x + (i + px / crossings) * cell, min.y + (j + py / crossings) * cell, min.z + (k + pz / crossings) * cell);
                        float h = cell * 0.35f;
                        Vec3f n = V3.Norm(new Vec3f(sdf(V3.Of(p.x + h, p.y, p.z)) - sdf(V3.Of(p.x - h, p.y, p.z)),
                            sdf(V3.Of(p.x, p.y + h, p.z)) - sdf(V3.Of(p.x, p.y - h, p.z)), sdf(V3.Of(p.x, p.y, p.z + h)) - sdf(V3.Of(p.x, p.y, p.z - h))));
                        // 떠낸 점을 면 위로 한 번 당겨 모서리가 덜 뭉개지게 한다
                        p = V3.Mad(p, n, -V3.Clamp(sdf(p), -cell * 0.5f, cell * 0.5f));
                        Paint c0 = paint(p, n);
                        // 틈: 바깥으로 조금 나간 곳이 생각보다 면에 가까우면 움푹한 곳이다
                        float open = V3.Clamp01(sdf(V3.Mad(p, n, cell * 3f)) / (cell * 3f));
                        c0.cavity *= 0.35f + 0.65f * open;
                        index[(k * ny + j) * nx + i] = m.Add(p, n, new Vec2f(p.x, p.z), c0);
                    }

            for (int k = 0; k < nz; k++)
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int at = (k * sy + j) * sx + i;
                        bool here = d[at] < 0f;
                        if (j > 0 && k > 0 && here != d[at + 1] < 0f)
                            Face(m, index, nx, ny, here, Cell(i, j, k, nx, ny), Cell(i, j - 1, k, nx, ny), Cell(i, j - 1, k - 1, nx, ny), Cell(i, j, k - 1, nx, ny));
                        if (i > 0 && k > 0 && here != d[at + sx] < 0f)
                            Face(m, index, nx, ny, here, Cell(i, j, k, nx, ny), Cell(i, j, k - 1, nx, ny), Cell(i - 1, j, k - 1, nx, ny), Cell(i - 1, j, k, nx, ny));
                        if (i > 0 && j > 0 && here != d[at + sx * sy] < 0f)
                            Face(m, index, nx, ny, here, Cell(i, j, k, nx, ny), Cell(i - 1, j, k, nx, ny), Cell(i - 1, j - 1, k, nx, ny), Cell(i, j - 1, k, nx, ny));
                    }
            return m;
        }

        static readonly int[] EdgeA = { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 };
        static readonly int[] EdgeB = { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };

        static int Corner(int at, int c, int sx, int sy) { return at + (c & 1) + ((c >> 1) & 1) * sx + ((c >> 2) & 1) * sx * sy; }
        static int Cell(int i, int j, int k, int nx, int ny) { return (k * ny + j) * nx + i; }

        static void Face(MeshData m, int[] index, int nx, int ny, bool outward, int a, int b, int c, int d)
        {
            int p = index[a], q = index[b], r = index[c], s = index[d];
            if (p < 0 || q < 0 || r < 0 || s < 0) return;
            if (outward) m.Quad(p, q, r, s);
            else m.Quad(p, s, r, q);
        }
    }

    /// <summary>모델과 텍스처가 같이 쓰는 잡음. 같은 자리는 늘 같은 값이다.</summary>
    public static class Noise
    {
        static float Hash(int x, int y, int z)
        {
            uint h = unchecked((uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u);
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
        }

        /// <summary>격자 잡음 (0~1). period를 주면 그 칸 수마다 되풀이한다 (타일 텍스처).</summary>
        public static float At(float x, float y, float z, int period = 0)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float r = 0f;
            for (int k = 0; k < 2; k++)
            {
                float a = V3.Mix(V3.Mix(Wrap(ix, iy, iz + k, period), Wrap(ix + 1, iy, iz + k, period), fx),
                    V3.Mix(Wrap(ix, iy + 1, iz + k, period), Wrap(ix + 1, iy + 1, iz + k, period), fx), fy);
                r += a * (k == 0 ? 1f - fz : fz);
            }
            return r;
        }

        static float Wrap(int x, int y, int z, int period)
        {
            if (period > 0) { x = ((x % period) + period) % period; y = ((y % period) + period) % period; }
            return Hash(x, y, z);
        }

        /// <summary>겹친 잡음 (0~1).</summary>
        public static float Fbm(float x, float y, float z, int octaves, int period = 0)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * At(x, y, z + i * 17.3f, period);
                total += amp;
                x *= 2f; y *= 2f; z *= 2f;
                amp *= 0.5f;
                if (period > 0) period *= 2;
            }
            return sum / total;
        }
    }
}
