using UnityEngine;

[CreateAssetMenu(fileName = "PlanetConfig", menuName = "Planet/Config")]
public class PlanetConfig : ScriptableObject
{
    [Header("Shape")]
    public float radius          = 252100f;
    public float noiseScale      = 25f;
    public float noiseAmplitude  = 60f;       // ← было 635, теперь только микро-деталь

    [Header("DEM")]
    public Texture2D demHeightmap;            // назначить в инспекторе
    public float demAmplitude      = 500f;    // ±height в метрах (из Python-скрипта выше)
    public bool  demFlipY          = false;   // инвертировать V, если кратеры "вверх ногами"
    public bool  demInvert         = false;   // если белый = низ, чёрный = верх
    public bool  demEnabled        = true;

    [Header("LOD")]
    public float loadAngleDeg    = 26f;
    public int   maxLevel        = 8;
    public float growth          = 1.2f;
    public int   subdivBias      = 3;

    [Header("Chunks")]
    public int   baseSubdiv      = 4;
    public float updateInterval  = 0.15f;   // сек между перестройками LOD
    public bool  asyncBuild      = true;

    [Header("HUD Map")]
    public bool      hudEnabled       = true;
    public Texture2D mapTexture;               // Mercator-карта (опционально)
    public float     hudWidth         = 360f;  // ширина карты в пикселях (при 1080p)
    public float     hudMargin        = 16f;
    public float     hudLonOffsetDeg  = 0f;    // 0 если центр текстуры = lon 0°, 180 если слева lon 0°
    public bool      hudFlipV         = false; // перевернуть север/юг

    [Header("Horizon Mapping")]
    public bool  horizonEnabled    = true;
    public int   horizonTexSize    = 1536;  // 1024 / 1536 / 2048 — квадрат
    public int   horizonSteps      = 20;    // больше шагов = точнее горизонт
    public float horizonMaxAngle   = 0.12f;
    public float horizonSoftness   = 0.05f;
    public bool  horizonUseCache   = true;

    [Header("Rocks")]
    public bool rocksUseCache = true;
    public int   rockCount      = 420;
    public int   rockSeed       = 42;
    public float rockMinRadius  = 450f;   // было 50 — теперь 150
    public float rockMaxRadius  = 1600f;   // было 250 — теперь 600
    public float rockMinHeight  = 80f;    // было 30 — теперь 80
    public float rockMaxHeight  = 140f;   // было 150 — теперь 400
    public float rockMaxSlope   = 0.1f;
    
    [Header("Sun Disc")]
    public bool  sunDiscEnabled       = true;
    public float sunAngularRadiusDeg  = 0.2f;  // видимый радиус ореола (реальный диск ~0.05°, но для наглядности больше)
    public float sunDistance          = 480000f;
    public float sunIntensity         = 1f;    // HDR-множитель; крутить при необходимости
}
