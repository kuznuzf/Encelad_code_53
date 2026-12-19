using UnityEngine;

public static class Noise3D
{
    static float Hash(int x, int y, int z, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 144665);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f * 2f - 1f;   // [-1, 1]
        }
    }

    static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static float Sample(float x, float y, float z, int seed = 1337)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
        float xf = x - xi, yf = y - yi, zf = z - zi;
        float u = Fade(xf), v = Fade(yf), w = Fade(zf);

        float c000 = Hash(xi,     yi,     zi,     seed);
        float c100 = Hash(xi + 1, yi,     zi,     seed);
        float c010 = Hash(xi,     yi + 1, zi,     seed);
        float c110 = Hash(xi + 1, yi + 1, zi,     seed);
        float c001 = Hash(xi,     yi,     zi + 1, seed);
        float c101 = Hash(xi + 1, yi,     zi + 1, seed);
        float c011 = Hash(xi,     yi + 1, zi + 1, seed);
        float c111 = Hash(xi + 1, yi + 1, zi + 1, seed);

        float c00 = Lerp(c000, c100, u);
        float c10 = Lerp(c010, c110, u);
        float c01 = Lerp(c001, c101, u);
        float c11 = Lerp(c011, c111, u);
        return Lerp(Lerp(c00, c10, v), Lerp(c01, c11, v), w);
    }

    /// <summary>Аналог fbm_3d из Python: 4 октавы, persistence 0.5, lacunarity 2.0.</summary>
    public static float Fbm(float x, float y, float z,
                            int octaves = 4, float persistence = 0.5f,
                            float lacunarity = 2.0f, int seed = 1337)
    {
        float total = 0f, amp = 1f, freq = 1f;
        for (int i = 0; i < octaves; i++)
        {
            total += amp * Sample(x * freq, y * freq, z * freq, seed + i * 7919);
            freq *= lacunarity;
            amp *= persistence;
        }
        return total;
    }
}