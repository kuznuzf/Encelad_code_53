using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

public static class HorizonBaker
{
    public static void Bake(PlanetData planet, int size, int steps, float maxAngle,
                            string cacheKey, bool useCache,
                            out Texture2D texA, out Texture2D texB)
    {
        string pathA = Path.Combine(Application.persistentDataPath, $"horizonA_{cacheKey}.exr");
        string pathB = Path.Combine(Application.persistentDataPath, $"horizonB_{cacheKey}.exr");

        if (useCache && File.Exists(pathA) && File.Exists(pathB))
        {
            texA = LoadExr(pathA);
            texB = LoadExr(pathB);
            if (texA != null && texB != null)
            {
                Debug.Log($"[HorizonBaker] Loaded from cache: {pathA}, {pathB}");
                return;
            }
        }

        texA = NewTex(size, "HorizonA");
        texB = NewTex(size, "HorizonB");

        var colsA = new Color[size * size];
        var colsB = new Color[size * size];

        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x + 0.5f) / size * 2f - 1f;
                float py = (y + 0.5f) / size * 2f - 1f;
                Vector3 d = OctDecode(px, py);

                float r0 = planet.GetSurfaceRadiusAt(d, true);
                Vector3 refVec = Mathf.Abs(d.x) < 0.9f ? Vector3.right : Vector3.forward;
                Vector3 t1 = Vector3.Cross(d, refVec).normalized;
                Vector3 t2 = Vector3.Cross(d, t1);

                float[] h = new float[8];
                for (int k = 0; k < 8; k++)
                {
                    float phi = 2f * Mathf.PI * k / 8f;
                    Vector3 g = t1 * Mathf.Cos(phi) + t2 * Mathf.Sin(phi);
                    h[k] = SampleDir(d, g, r0, planet, steps, maxAngle);
                }

                colsA[y * size + x] = new Color(h[0], h[1], h[2], h[3]);
                colsB[y * size + x] = new Color(h[4], h[5], h[6], h[7]);
            }
        });

        texA.SetPixels(colsA); texA.Apply(false, false);
        texB.SetPixels(colsB); texB.Apply(false, false);

        if (useCache)
        {
            SaveExr(texA, pathA);
            SaveExr(texB, pathB);
            Debug.Log($"[HorizonBaker] Saved to cache: {pathA}, {pathB}");
        }
    }

    static Texture2D NewTex(int size, string name)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
        tex.name = name;
        tex.wrapModeU = TextureWrapMode.Clamp;
        tex.wrapModeV = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    static void SaveExr(Texture2D tex, string path)
    {
        byte[] bytes = tex.EncodeToEXR(Texture2D.EXRFlags.CompressZIP);
        if (bytes != null && bytes.Length > 0)
            File.WriteAllBytes(path, bytes);
    }

    static Texture2D LoadExr(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        var tex = new Texture2D(2, 2, TextureFormat.RGBAHalf, false, true);
        if (!tex.LoadImage(bytes, true)) return null;
        tex.wrapModeU = TextureWrapMode.Clamp;
        tex.wrapModeV = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    static Vector3 OctDecode(float px, float py)
    {
        float nz = 1f - Mathf.Abs(px) - Mathf.Abs(py);
        float nx, ny;
        if (nz < 0f)
        {
            nx = (1f - Mathf.Abs(py)) * (px >= 0f ? 1f : -1f);
            ny = (1f - Mathf.Abs(px)) * (py >= 0f ? 1f : -1f);
        }
        else { nx = px; ny = py; }
        return new Vector3(nx, ny, nz).normalized;
    }

    static float SampleDir(Vector3 d, Vector3 g, float r0, PlanetData planet,
                           int steps, float maxAngle)
    {
        float best = -Mathf.PI * 0.5f;
        for (int s = 1; s <= steps; s++)
        {
            float tLin = (float)s / steps;
            float alpha = maxAngle * tLin;
            float ca = Mathf.Cos(alpha), sa = Mathf.Sin(alpha);
            Vector3 dp = (d * ca + g * sa).normalized;
            float rp = planet.GetSurfaceRadiusAt(dp, true);
            float elev = Mathf.Atan2(rp * ca - r0, rp * sa);
            if (elev > best) best = elev;
        }
        return best;
    }
}