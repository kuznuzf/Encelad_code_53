using UnityEngine;

public static class RockVoxelGenerator
{
    /// <summary>
    /// Генерирует битмаску n×n×n. 
    /// polygon — основание (XZ), height — высота в вокселях.
    /// </summary>
    public static byte[] Generate(Vector3[] polygon, int n, float heightVoxels, int seed,
                                  float noiseFreq = 0.18f, float noiseAmp = 0.35f)
    {
        var mask = new byte[n * n * n];
        var rng = new System.Random(seed);

        // Центр основания в вокселях
        float cx = n * 0.5f, cz = n * 0.5f;
        float maxR = 0.5f * n;
        float topY = Mathf.Min(heightVoxels, n - 1);

        // Шум: 3D value noise на сетке
        var noise = new float[n * n * n];
        for (int z = 0; z < n; z++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            noise[(z * n + y) * n + x] = Fbm(x * noiseFreq, y * noiseFreq, z * noiseFreq, seed);
        }

        for (int z = 0; z < n; z++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            // Нормированные координаты в XZ: [-1, 1]
            float px = (x + 0.5f - cx) / maxR;
            float pz = (z + 0.5f - cz) / maxR;

            // Призма: внутри многоугольника?
            if (!InsidePolygon(px, pz, polygon)) continue;

            // Высота: 0..topY
            if (y > topY) continue;

            // Шум у края: "съедает" воксели у границы и сверху
            float edgeDist = SignedDistance(px, pz, polygon); // отрицательно внутри
            float edgeFade = Mathf.Clamp01(-edgeDist * 2.5f); // 1 в центре, 0 на границе

            float n01 = noise[(z * n + y) * n + x] * 0.5f + 0.5f; // 0..1
            // Плавное уменьшение высоты к краю
            float heightLimit = topY * (0.55f + 0.45f * edgeFade);
            // Шум добавляет/убирает
            heightLimit += (n01 - 0.5f) * noiseAmp * n;

            if (y > heightLimit) continue;

            // Дополнительно шум у боковой границы
            float sideNoise = (n01 - 0.5f) * noiseAmp;
            if (edgeFade < 0.15f && n01 < 0.5f) continue;

            mask[(z * n + y) * n + x] = 1;
        }

        return mask;
    }

    static bool InsidePolygon(float x, float z, Vector3[] poly)
    {
        // Ray casting для выпуклого/невыпуклого
        bool inside = false;
        int n = poly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xi = poly[i].x, zi = poly[i].z;
            float xj = poly[j].x, zj = poly[j].z;
            bool intersect = ((zi > z) != (zj > z)) &&
                             (x < (xj - xi) * (z - zi) / (zj - zi + 1e-9f) + xi);
            if (intersect) inside = !inside;
        }
        return inside;
    }

    static float SignedDistance(float x, float z, Vector3[] poly)
    {
        // Для выпуклого: max(dot(p - v_i, n_i)) < 0 внутри
        float maxD = float.NegativeInfinity;
        int n = poly.Length;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float ex = poly[j].x - poly[i].x;
            float ez = poly[j].z - poly[i].z;
            float nx = ez, nz = -ex; // нормаль наружу для CCW
            float len = Mathf.Sqrt(nx * nx + nz * nz) + 1e-9f;
            nx /= len; nz /= len;
            float d = (x - poly[i].x) * nx + (z - poly[i].z) * nz;
            if (d > maxD) maxD = d;
        }
        return maxD;
    }

    static float Fbm(float x, float y, float z, int seed)
    {
        float v = 0f, a = 0.5f;
        for (int k = 0; k < 4; k++)
        {
            v += a * ValueNoise(x, y, z, seed + k * 7919);
            x *= 2.03f; y *= 2.03f; z *= 2.03f;
            a *= 0.5f;
        }
        return v * 2f - 1f;
    }

    static float ValueNoise(float x, float y, float z, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
        float fx = x - xi, fy = y - yi, fz = z - zi;
        float u = fx * fx * (3f - 2f * fx);
        float v = fy * fy * (3f - 2f * fy);
        float w = fz * fz * (3f - 2f * fz);

        float h000 = Hash(xi, yi, zi, seed);
        float h100 = Hash(xi+1, yi, zi, seed);
        float h010 = Hash(xi, yi+1, zi, seed);
        float h110 = Hash(xi+1, yi+1, zi, seed);
        float h001 = Hash(xi, yi, zi+1, seed);
        float h101 = Hash(xi+1, yi, zi+1, seed);
        float h011 = Hash(xi, yi+1, zi+1, seed);
        float h111 = Hash(xi+1, yi+1, zi+1, seed);

        float x00 = Mathf.Lerp(h000, h100, u);
        float x10 = Mathf.Lerp(h010, h110, u);
        float x01 = Mathf.Lerp(h001, h101, u);
        float x11 = Mathf.Lerp(h011, h111, u);
        return Mathf.Lerp(Mathf.Lerp(x00, x10, v), Mathf.Lerp(x01, x11, v), w);
    }

    static float Hash(int x, int y, int z, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 144665);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }
}