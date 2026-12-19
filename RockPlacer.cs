using System.Collections.Generic;
using UnityEngine;

public static class RockPlacer
{
    public static List<RockData> Place(PlanetData planet, PlanetConfig cfg)
    {
        var result = new List<RockData>();
        if (cfg.rockCount <= 0) return result;

        var rng = new System.Random(cfg.rockSeed);
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));

        for (int i = 0; i < cfg.rockCount; i++)
        {
            float z = 1f - (i + 0.5f) * 2f / cfg.rockCount;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            float theta = golden * i + ((float)rng.NextDouble() - 0.5f) * 0.05f;
            Vector3 d = new Vector3(r * Mathf.Cos(theta), r * Mathf.Sin(theta), z).normalized;

            // уклон
            Vector3 refVec = Mathf.Abs(d.x) < 0.9f ? Vector3.right : Vector3.forward;
            Vector3 t1 = Vector3.Cross(d, refVec).normalized;
            Vector3 t2 = Vector3.Cross(d, t1);

            const float eps = 0.003f;
            float rp1 = planet.GetSurfaceRadiusAt((d + eps * t1).normalized, true);
            float rm1 = planet.GetSurfaceRadiusAt((d - eps * t1).normalized, true);
            float rp2 = planet.GetSurfaceRadiusAt((d + eps * t2).normalized, true);
            float rm2 = planet.GetSurfaceRadiusAt((d - eps * t2).normalized, true);

            Vector3 p1 = (d + eps * t1).normalized * rp1;
            Vector3 p0a = (d - eps * t1).normalized * rm1;
            Vector3 p2 = (d + eps * t2).normalized * rp2;
            Vector3 p0b = (d - eps * t2).normalized * rm2;

            Vector3 n = Vector3.Cross(p1 - p0a, p2 - p0b).normalized;
            if (Vector3.Dot(n, d) < 0f) n = -n;
            float slope = 1f - Mathf.Clamp(Vector3.Dot(n, d), 0f, 1f);
            if (slope > cfg.rockMaxSlope) continue;

            // случайные размеры
            float radius = Mathf.Lerp(cfg.rockMinRadius, cfg.rockMaxRadius,
                                      Mathf.Pow((float)rng.NextDouble(), 2f)); // смещение к малым
            float height = Mathf.Lerp(cfg.rockMinHeight, cfg.rockMaxHeight,
                                      (float)rng.NextDouble());
            float taper  = Mathf.Lerp(0.08f, 0.25f, (float)rng.NextDouble());
            int sides    = rng.Next(5, 9);

            result.Add(new RockData
            {
                dir       = d,
                radius    = radius,
                height    = height,
                sideTaper = taper,
                sides     = sides,
                seed      = cfg.rockSeed + i * 7919,
            });
        }

        return result;
    }
}