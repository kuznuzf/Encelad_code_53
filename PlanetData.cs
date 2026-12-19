using System.Collections.Generic;
using UnityEngine;

public class PlanetData
{
    public float radius;
    public float noiseScale;
    public float noiseAmplitude;
    public bool  horizonEnabled;
    public int   horizonDirs;
    public int   horizonSteps;
    public float horizonMaxAngle;

    // DEM
    ushort[] _demData;
    int _demWidth, _demHeight;
    float _demAmplitude;
    bool _hasDem, _demFlipY, _demInvert;
    const float DemBlurRadius = 1.5f;   // 1.5 texel ≈ 200–400 м

    public PlanetData(PlanetConfig config)
    {
        radius         = config.radius;
        noiseScale     = config.noiseScale;
        noiseAmplitude = config.noiseAmplitude;
        horizonEnabled  = config.horizonEnabled;
        horizonSteps    = config.horizonSteps;
        horizonMaxAngle = config.horizonMaxAngle;

        // DEM
        if (config.demEnabled && config.demHeightmap != null)
        {
            var tex = config.demHeightmap;
            _demWidth  = tex.width;
            _demHeight = tex.height;
            _demAmplitude = config.demAmplitude;
            _demFlipY     = config.demFlipY;
            _demInvert    = config.demInvert;

            try
            {
                var raw = tex.GetRawTextureData<ushort>();
                _demData = raw.ToArray();
                _hasDem = true;
                Debug.Log($"[PlanetData] DEM loaded: {_demWidth}×{_demHeight} " +
                          $"({_demData.Length * 2 / (1024 * 1024)} MB) amplitude=±{_demAmplitude}m");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[PlanetData] DEM load failed: {e.Message}. " +
                               "Проверьте формат текстуры (нужен R16) и Read/Write Enabled.");
                _hasDem = false;
            }
        }
    }

    // ---------- DEM sampling ----------

    float SampleDEMHorizon(Vector3 d)
    {
        const float r = 2.5f;
        float lat = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
        float lon = Mathf.Atan2(d.x, d.z);
        float u = lon / (2f * Mathf.PI) + 0.5f;
        float v = lat / Mathf.PI + 0.5f;
        if (_demFlipY) v = 1f - v;

        float du = r / _demWidth;
        float dv = r / _demHeight;

        float h  = SampleDEMAt(u,      v     );
        h       += SampleDEMAt(u + du, v     );
        h       += SampleDEMAt(u - du, v     );
        h       += SampleDEMAt(u,      v + dv);
        h       += SampleDEMAt(u,      v - dv);
        return h * 0.2f;
    }

    float SampleDEMSmooth(Vector3 d)
    {
        // 4 sub-samples по квадрату ±r текселей, усредняем → мягкий blur
        const float r = DemBlurRadius / 1f; // в текселях (u/v пространство)
        float lat = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
        float lon = Mathf.Atan2(d.x, d.z);
        float u = lon / (2f * Mathf.PI) + 0.5f;
        float v = lat / Mathf.PI + 0.5f;
        if (_demFlipY) v = 1f - v;

        float du = r / _demWidth;
        float dv = r / _demHeight;

        float h  = SampleDEMAt(u,      v     );
        h       += SampleDEMAt(u + du, v     );
        h       += SampleDEMAt(u - du, v     );
        h       += SampleDEMAt(u,      v + dv);
        h       += SampleDEMAt(u,      v - dv);
        return h * 0.2f;
    }

    float SampleDEMAt(float u, float v)
    {
        // wrap U, clamp V
        u = u - Mathf.Floor(u);
        v = Mathf.Clamp01(v);

        float fx = u * _demWidth  - 0.5f;
        float fy = v * _demHeight - 0.5f;

        int x0 = Mathf.FloorToInt(fx);
        int y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0;
        float ty = fy - y0;

        int x1 = x0 + 1;
        x0 = ((x0 % _demWidth) + _demWidth) % _demWidth;
        x1 = ((x1 % _demWidth) + _demWidth) % _demWidth;
        int y0c = Mathf.Clamp(y0,     0, _demHeight - 1);
        int y1c = Mathf.Clamp(y0 + 1, 0, _demHeight - 1);

        float h00 = _demData[y0c * _demWidth + x0];
        float h10 = _demData[y0c * _demWidth + x1];
        float h01 = _demData[y1c * _demWidth + x0];
        float h11 = _demData[y1c * _demWidth + x1];

        float hTop = h00 + (h10 - h00) * tx;
        float hBot = h01 + (h11 - h01) * tx;
        float h    = hTop + (hBot - hTop) * ty;

        float hn = h / 65535f;
        if (_demInvert) hn = 1f - hn;
        return (hn - 0.5f) * 2f * _demAmplitude;
    }

    // ---------- Основная функция ----------

    public float GetSurfaceRadiusAt(Vector3 d, bool forHorizon)
    {
        float nx = d.x * noiseScale, ny = d.y * noiseScale, nz = d.z * noiseScale;
        float noise = Noise3D.Fbm(nx, ny, nz) * noiseAmplitude;
        float demH = _hasDem ? (forHorizon ? SampleDEMHorizon(d) : SampleDEMSmooth(d)) : 0f;
        return radius + demH + noise;
    }
}