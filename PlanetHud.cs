using UnityEngine;

public class PlanetHud : MonoBehaviour
{
    PlanetWalker _walker;
    PlanetConfig _config;
    Texture2D _mapTex;
    Texture2D _markerTex;
    GUIStyle _labelStyle;
    GUIStyle _compassStyle;
    Texture2D _nightTex;
    Color32[] _nightPixels;
    Vector3 _sunDir;

    public void Initialize(PlanetWalker walker, PlanetConfig config, Vector3 sunDir)
    {
        _walker = walker;
        _config = config;
        _sunDir = sunDir.normalized;

        _mapTex = config.mapTexture;
        if (_mapTex == null)
        {
            string[] names = { "EnceladusMap", "Enceladus Map", "EnceladusMercator", "EnceladusMapMercator" };
            foreach (var n in names)
            {
                _mapTex = Resources.Load<Texture2D>(n);
                if (_mapTex != null) break;
            }
        }
        if (_mapTex == null)
        {
            _mapTex = BuildPlaceholderFromDemOrGrid();
            Debug.Log("[PlanetHud] Mercator texture not found, using DEM/grid placeholder.");
        }

        _markerTex = BuildMarkerTexture(64);
    }

    void OnGUI()
    {
        if (_walker == null || _config == null || !_config.hudEnabled) return;
        if (Event.current.type != EventType.Repaint) return;

        EnsureStyles();

        float scale = Mathf.Max(1f, Screen.height / 1080f);
        float mapW = Mathf.Min(_config.hudWidth * scale, Screen.width * 0.4f);
        float mapH = mapW * 0.5f; // Mercator 2:1
        float margin = _config.hudMargin * scale;
        Rect mapRect = new Rect(Screen.width - mapW - margin, margin, mapW, mapH);

        // Панель-подложка
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(mapRect.x - 4, mapRect.y - 4,
                                 mapRect.width + 8, mapRect.height + 30),
                        Texture2D.whiteTexture);
        GUI.color = Color.white;

        // Карта
        GUI.DrawTexture(mapRect, _mapTex, ScaleMode.StretchToFill, true);
        DrawNightOverlay(mapRect, _sunDir);

        // --- Координаты игрока ---
        Vector3 d = _walker.CurrentDir;
        float lat = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f));
        float lon = Mathf.Atan2(d.x, d.z);
        float latDeg = lat * Mathf.Rad2Deg;
        float lonDeg = lon * Mathf.Rad2Deg;

        // --- Курс в географической системе (0=N, 90=E) ---
        // Берём проекцию взгляда на касательную плоскость и разлагаем по
        // локальным north/east, определённым через широту/долготу.
        float sinLat = Mathf.Sin(lat), cosLat = Mathf.Cos(lat);
        Vector3 geoNorth = new Vector3(-sinLat * Mathf.Sin(lon), cosLat, -sinLat * Mathf.Cos(lon));
        Vector3 geoEast  = new Vector3(Mathf.Cos(lon), 0f, -Mathf.Sin(lon));

        Vector3 fwd = _walker.HorizontalForward;
        float hx = Vector3.Dot(fwd, geoEast);
        float hy = Vector3.Dot(fwd, geoNorth);
        float headingDeg = Mathf.Atan2(hx, hy) * Mathf.Rad2Deg;

        // --- Угол, под которым локальный север виден на карте Меркатора ---
        // На Меркаторе меридиан к полюсу сходится, поэтому локальный "вверх"
        // карты не совпадает с гео-севером. Вектор к северному полюсу в (u,v)
        // поворачивает стрелку на угол -lon (в экранных координатах).
        float mapNorthTiltDeg = Mathf.Atan2(Mathf.Sin(lon), cosLat * Mathf.Cos(lon)) * Mathf.Rad2Deg;
        float markerRotation = headingDeg + mapNorthTiltDeg;

        // Mercator UV
        const float MAX_LAT = 85.05112878f * Mathf.Deg2Rad;
        float latC = Mathf.Clamp(lat, -MAX_LAT, MAX_LAT);
        float lonOff = _config.hudLonOffsetDeg * Mathf.Deg2Rad;
        float u = Mathf.Repeat((lon + lonOff) / (2f * Mathf.PI) + 0.5f, 1f);
        float mercY = Mathf.Log(Mathf.Tan(Mathf.PI * 0.25f + latC * 0.5f));
        float v = 0.5f + mercY / (2f * Mathf.PI); // 0 юг .. 1 север
        if (_config.hudFlipV) v = 1f - v;

        float px = mapRect.x + u * mapRect.width;
        float py = mapRect.y + (1f - v) * mapRect.height;
        px = Mathf.Clamp(px, mapRect.x + 4, mapRect.xMax - 4);
        py = Mathf.Clamp(py, mapRect.y + 4, mapRect.yMax - 4);



        // Маркер
        float ms = 22f * scale;
        Matrix4x4 oldM = GUI.matrix;
        GUIUtility.RotateAroundPivot(markerRotation, new Vector2(px, py));
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(px - ms * 0.5f, py - ms * 0.5f, ms, ms), _markerTex);
        GUI.matrix = oldM;

        // Компасные метки
        GUI.Label(new Rect(mapRect.center.x - 10, mapRect.y + 1, 20, 18), "N", _compassStyle);
        GUI.Label(new Rect(mapRect.center.x - 10, mapRect.yMax - 19, 20, 18), "S", _compassStyle);
        GUI.Label(new Rect(mapRect.x + 2, mapRect.center.y - 9, 20, 18), "W", _compassStyle);
        GUI.Label(new Rect(mapRect.xMax - 22, mapRect.center.y - 9, 20, 18), "E", _compassStyle);

        // Текст координат
        string latS = Mathf.Abs(latDeg).ToString("F1") + "° " + (latDeg >= 0 ? "N" : "S");
        string lonS = Mathf.Abs(lonDeg).ToString("F1") + "° " + (lonDeg >= 0 ? "E" : "W");
        GUI.Label(new Rect(mapRect.x, mapRect.yMax + 4, mapRect.width, 24),
                  $"Lat {latS}   Lon {lonS}", _labelStyle);
    }

    void DrawNightOverlay(Rect mapRect, Vector3 sunDir)
    {
        // 64×32 — достаточно для мягкой маски, потом билинейно растянется
        const int nw = 128, nh = 64;
        var tex = _nightTex;
        if (tex == null)
        {
            tex = new Texture2D(nw, nh, TextureFormat.RGBA32, false, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            _nightTex = tex;
        }
        var px = _nightPixels;
        if (px == null || px.Length != nw * nh) px = _nightPixels = new Color32[nw * nh];

        const float MAX_LAT = 85.05112878f * Mathf.Deg2Rad;
        for (int y = 0; y < nh; y++)
        {
            float v = (y + 0.5f) / nh;
            float mercY = (v - 0.5f) * 2f * Mathf.PI;
            float lat = 2f * Mathf.Atan(Mathf.Exp(mercY)) - Mathf.PI * 0.5f;
            lat = Mathf.Clamp(lat, -MAX_LAT, MAX_LAT);
            float sinLat = Mathf.Sin(lat), cosLat = Mathf.Cos(lat);

            for (int x = 0; x < nw; x++)
            {
                float u = (x + 0.5f) / nw;
                float lon = (u - 0.5f) * 2f * Mathf.PI;
                Vector3 d = new Vector3(cosLat * Mathf.Sin(lon), sinLat, cosLat * Mathf.Cos(lon));
                float ndl = Vector3.Dot(d, sunDir);

                // Тень начинается чуть раньше терминатора: полутень 20°
                float shade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, -0.05f, ndl));
                byte a = (byte)Mathf.RoundToInt(shade * 190f); // 0..190 из 255
                px[y * nw + x] = new Color32(0, 0, 8, a);      // тёмно-синяя
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);

        GUI.color = Color.white;
        GUI.DrawTexture(mapRect, tex, ScaleMode.StretchToFill, true);
    }

    void EnsureStyles()
    {
        if (_labelStyle != null) return;
        float scale = Mathf.Max(1f, Screen.height / 1080f);

        _labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.RoundToInt(15 * scale),
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
        };
        _labelStyle.normal.textColor = Color.white;

        _compassStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.RoundToInt(14 * scale),
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
        };
        _compassStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
    }

    // ---------- Процедурные текстуры ----------

    static Texture2D BuildMarkerTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector2 tip = new Vector2(0.5f, 0.92f);
        Vector2 left = new Vector2(0.22f, 0.18f);
        Vector2 right = new Vector2(0.78f, 0.18f);
        Vector2 c = new Vector2(0.5f, 0.45f);

        Vector2 tipO = c + (tip - c) * 1.22f;
        Vector2 leftO = c + (left - c) * 1.22f;
        Vector2 rightO = c + (right - c) * 1.22f;

        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                Color col = new Color(0, 0, 0, 0);

                if (PointInTri(p, tipO, leftO, rightO))
                    col = new Color(0f, 0f, 0f, 0.9f);

                if (PointInTri(p, tip, left, right))
                    col = new Color(1f, 0.28f, 0.08f, 1f);

                if ((p - c).sqrMagnitude < 0.012f)
                    col = new Color(1f, 0.95f, 0.7f, 1f);

                px[y * size + x] = col;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float s1 = Cross2(b - a, p - a);
        float s2 = Cross2(c - b, p - b);
        float s3 = Cross2(a - c, p - c);
        bool neg = (s1 < 0) || (s2 < 0) || (s3 < 0);
        bool pos = (s1 > 0) || (s2 > 0) || (s3 > 0);
        return !(neg && pos);
    }

    static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    Texture2D BuildPlaceholderFromDemOrGrid()
    {
        int outW = 384, outH = 192;
        var data = (_walker != null && _walker.planetGenerator != null)
                   ? _walker.planetGenerator.Data : null;

        if (data == null)
            return BuildGridTexture(outW, outH);

        const int sw = 256, sh = 128;
        var heights = new float[sw * sh];
        float min = float.MaxValue, max = float.MinValue;

        for (int y = 0; y < sh; y++)
        {
            float v = (y + 0.5f) / sh; // 0 юг .. 1 север
            float mercY = (v - 0.5f) * 2f * Mathf.PI;
            float lat = 2f * Mathf.Atan(Mathf.Exp(mercY)) - Mathf.PI * 0.5f;
            float sinLat = Mathf.Sin(lat), cosLat = Mathf.Cos(lat);

            for (int x = 0; x < sw; x++)
            {
                float u = (x + 0.5f) / sw;
                float lon = (u - 0.5f) * 2f * Mathf.PI;
                Vector3 d = new Vector3(cosLat * Mathf.Sin(lon), sinLat, cosLat * Mathf.Cos(lon));
                float h = data.GetSurfaceRadiusAt(d, true);
                heights[y * sw + x] = h;
                if (h < min) min = h;
                if (h > max) max = h;
            }
        }

        float span = Mathf.Max(1e-3f, max - min);
        var tex = new Texture2D(outW, outH, TextureFormat.RGB24, false, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[outW * outH];

        Color lowCol = new Color(0.05f, 0.08f, 0.18f);
        Color highCol = new Color(0.88f, 0.94f, 1f);

        for (int y = 0; y < outH; y++)
        {
            int sy = Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / outH * sh), 0, sh - 1);
            for (int x = 0; x < outW; x++)
            {
                int sx = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) / outW * sw), 0, sw - 1);
                float t = (heights[sy * sw + sx] - min) / span;
                Color c = Color.Lerp(lowCol, highCol, t);
                px[y * outW + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    static Texture2D BuildGridTexture(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        Color bg = new Color(0.04f, 0.06f, 0.12f);
        Color line = new Color(0.3f, 0.4f, 0.6f, 1f);
        Color eq = new Color(0.5f, 0.7f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = bg;
                float u = (x + 0.5f) / w;
                float v = (y + 0.5f) / h;
                // вертикальные меридианы каждые 30°
                float gu = Mathf.Abs(Mathf.Repeat(u * 12f, 1f) - 0.5f);
                if (gu > 0.48f) c = line;
                // параллели каждые 30° по Меркатору (аппроксимация)
                float gv = Mathf.Abs(Mathf.Repeat(v * 6f, 1f) - 0.5f);
                if (gv > 0.47f) c = line;
                // экватор
                if (Mathf.Abs(v - 0.5f) < 0.008f) c = eq;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }
}