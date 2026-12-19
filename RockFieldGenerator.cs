using UnityEngine;

public static class RockFieldGenerator
{
    /// <summary>
    /// Генерирует скалярное поле n×n×n для скалы.
    /// polygon — основание в [-1,1], height — высота в нормированных единицах (0..2).
    /// Возвращает float[n*n*n], где значение > 0 — внутри камня.
    /// </summary>
    public static float[] Generate(Vector3[] polygon, int n, float heightNorm, int seed,
                                   float noiseFreq = 0.35f, float noiseAmp = 0.25f)
    {
        var field = new float[n * n * n];
        float cx = (n - 1) * 0.5f;
        float cz = (n - 1) * 0.5f;
        float cy = 0f;
        float half = (n - 1) * 0.5f;

        // 3D шум на сетке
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
            // Нормированные координаты в [-1, 1]
            float px = (x - cx) / half;
            float py = (cy - y) / half;
            float pz = (z - cz) / half;

            // 1) ограничение по высоте (верх скалы)
            float heightLimit = heightNorm / 2f;   // heightNorm в [0, 2]
            float heightMask = heightLimit - py;   // > 0 если ниже верха

            // 2) основание: отрицательное расстояние до многоугольника в XZ
            float sdPoly = -SignedDistance(px, pz, polygon); // > 0 внутри полигона
            // Плавный переход у краёв основания
            float baseMask = sdPoly * 1.5f;

            // 3) сужение к верху (sideTaper): радиус основания уменьшается с высотой
            float taper = Mathf.Clamp01(py / Mathf.Max(1e-4f, heightLimit));
            float radiusScale = 1f - 0.25f * taper;   // верх уже на 25%
            // Пересчитываем sd с учётом taper
            float sdTaper = -SignedDistance(px / radiusScale, pz / radiusScale, polygon) * 1.5f;

            // Комбинируем поля: min (пересечение)
            float f = Mathf.Min(heightMask, Mathf.Min(baseMask, sdTaper));

            // 4) шум
            float nval = noise[(z * n + y) * n + x];
            f += nval * noiseAmp;
            // Гарантируем отрицательное поле у нижней границы и на верхней/боковых
            float edgeFade = 1f;
            if (y == 0) edgeFade = -1f;
            else if (y == 1) edgeFade = 0.2f;   // плавный переход
            else if (y >= n - 1) edgeFade = -1f;
            // по X/Z — если на границе поля, тоже отрицательное
            if (x == 0 || x == n - 1 || z == 0 || z == n - 1) edgeFade = Mathf.Min(edgeFade, -0.5f);
            
            f = Mathf.Min(f, edgeFade * 0.5f);

            field[(z * n + y) * n + x] = f;
        }

        return field;
    }

    static float SignedDistance(float x, float z, Vector3[] poly)
    {
        float maxD = float.NegativeInfinity;
        int n = poly.Length;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float ex = poly[j].x - poly[i].x;
            float ez = poly[j].z - poly[i].z;
            float nx = ez, nz = -ex;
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
