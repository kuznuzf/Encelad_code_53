using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Initialize()
    {
        // ---------- Камера ----------
        var cam = Camera.main;
        if (cam == null)
        {
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            cam = camGO.AddComponent<Camera>();
            camGO.AddComponent<AudioListener>();
        }
        if (cam.GetComponent<HDAdditionalCameraData>() == null)
            cam.gameObject.AddComponent<HDAdditionalCameraData>();

        cam.nearClipPlane   = 0.5f;
        cam.farClipPlane    = 600000f;

        // HDRP: рендерить небо (иначе будет плоский цвет)
        var hdCam = cam.GetComponent<HDAdditionalCameraData>();
        hdCam.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;

        // ---------- PlanetWalker ----------
        var walker = cam.GetComponent<PlanetWalker>();
        if (walker == null)
            walker = cam.gameObject.AddComponent<PlanetWalker>();

        // ---------- Конфиг ----------
        var config = ScriptableObject.CreateInstance<PlanetConfig>();
        config.demHeightmap   = Resources.Load<Texture2D>("EnceladusDEM");
        if (config.demHeightmap == null)
            Debug.LogError("[Bootstrap] DEM не найден в Resources!");
        config.mapTexture = Resources.Load<Texture2D>("EnceladusMap");
        if (config.mapTexture == null)
            Debug.LogError("[Bootstrap] mapTexture не найден в Resources!");
        config.demAmplitude   = 2536.1f / 4;
        config.noiseAmplitude = 0f;
        walker.planetRadius   = config.radius;
        walker.startDirection = Vector3.up;

        cam.transform.position = Vector3.up * (config.radius + walker.eyeHeight);
        cam.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

        // ---------- Солнце ----------
        Vector3 toSun = new Vector3(0.4f, 0.7f, 0.5f).normalized;
        CreateSun(toSun);
        if (config.sunDiscEnabled)
            SunDisc.Create(cam, toSun, config.sunDistance,
                           config.sunAngularRadiusDeg * Mathf.Deg2Rad,
                           config.sunIntensity);

        // ---------- Скайбокс (космос) ----------
        CreateSpaceSky();

        // ---------- Материал (Horizon Lit) ----------
        var horizonShader = Shader.Find("Planet/HorizonLit");
        if (horizonShader == null)
        {
            Debug.LogError("[Bootstrap] Planet/HorizonLit shader not found");
            return;
        }
        var mat = new Material(horizonShader);
        mat.SetColor("_BaseColor", new Color(0.91f, 0.91f, 0.91f, 1f));
        mat.SetColor("_SunColor",         new Color(1f, 0.97f, 0.92f, 1f));
        mat.SetFloat("_SunIntensity",     config.sunIntensity);
        mat.SetVector("_SunDirection",    new Vector4(toSun.x, toSun.y, toSun.z, 0f));
        mat.SetColor("_AmbientColor",     new Color(0.05f, 0.05f, 0.05f, 1f));
        mat.SetFloat("_HorizonSoftness",  config.horizonSoftness);
        mat.SetFloat("_HorizonEnabled",   config.horizonEnabled ? 1f : 0f);
        mat.SetVector("_PlanetCenter",    Vector4.zero);

        var rockShader = Shader.Find("Planet/RockLit");
        var rockMat = mat;
        if (rockShader != null)
        {
            rockMat = new Material(rockShader);
            rockMat.SetColor("_BaseColor", new Color(0.65f, 0.68f, 0.74f, 1f));
            rockMat.SetColor("_SunColor", new Color(1f, 0.97f, 0.92f, 1f));
            rockMat.SetFloat("_SunIntensity", config.sunIntensity);
            rockMat.SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            rockMat.SetColor("_AmbientColor", new Color(0.05f, 0.05f, 0.05f, 1f));
            rockMat.SetFloat("_NoiseScale", 0.03f);       // частота шума (на 1 м мира)
            rockMat.SetFloat("_NoiseStrength", 0.35f);    // амплитуда искажения нормали
            rockMat.SetFloat("_NoiseDetail", 4f);         // 3–5 октав
        }

        // ---------- Планета ----------
        var planetGO = new GameObject("Planet");
        var gen = planetGO.AddComponent<PlanetGenerator>();
        gen.Initialize(config, cam.transform, mat, rockMat);
        walker.planetGenerator = gen;  
        var hudGO = new GameObject("PlanetHud");
        var hud = hudGO.AddComponent<PlanetHud>();
        hud.Initialize(walker, config, toSun);
        cam.transform.position = Vector3.up * (gen.Data.GetSurfaceRadiusAt(Vector3.up, true) + walker.eyeHeight);
        cam.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

        Debug.Log($"[Bootstrap] Planet r={config.radius}");

        // ---------- Bake horizon texture ----------
        if (config.horizonEnabled)
        {
            // Ключ инвалидации: размер текстуры, шаги, maxAngle, амплитуда DEM и его размер.
            string demSig = config.demHeightmap != null
                ? $"{config.demHeightmap.width}x{config.demHeightmap.height}_{config.demAmplitude:F0}_{config.demFlipY}_{config.demInvert}"
                : "nod";
            string cacheKey = $"{config.horizonTexSize}_{config.horizonSteps}_{config.horizonMaxAngle:F3}_{demSig}";

            float t0 = Time.realtimeSinceStartup;
            HorizonBaker.Bake(gen.Data,
                            config.horizonTexSize,
                            config.horizonSteps,
                            config.horizonMaxAngle,
                            cacheKey,
                            config.horizonUseCache,
                            out var texA, out var texB);
            mat.SetTexture("_HorizonTexA", texA);
            mat.SetTexture("_HorizonTexB", texB);
            Debug.Log($"[Bootstrap] Horizon ready in {Time.realtimeSinceStartup - t0:F2}s " +
                    $"key={cacheKey}");
        }
        else
        {
            mat.SetTexture("_HorizonTexA", Texture2D.blackTexture);
            mat.SetTexture("_HorizonTexB", Texture2D.blackTexture);
        }
    }

    static void CreateSun(Vector3 toSun)
    {
        var sunGO = new GameObject("Sun");
        var sun = sunGO.AddComponent<Light>();
        sun.type  = LightType.Directional;
        sun.color = new Color(1f, 0.97f, 0.92f);

        sun.transform.rotation = Quaternion.LookRotation(-toSun);

        var hd = sunGO.AddComponent<HDAdditionalLightData>();
        hd.SetIntensity(5f, LightUnit.Lux);
        hd.EnableShadows(true);
    }

    static void CreateSpaceSky()
    {
        // HDRP-небо задаётся через Volume + VisualEnvironment.
        // RenderSettings.skybox в HDRP напрямую не управляет небом.
        var volGO = new GameObject("SpaceSkyVolume");
        var vol   = volGO.AddComponent<Volume>();
        vol.isGlobal = true;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        vol.profile = profile;

        // VisualEnvironment: skyType = GradientSky
        var venv = profile.Add<VisualEnvironment>(true);
        venv.skyType.value = (int)SkyType.Gradient;

        // GradientSky: очень тёмные цвета = космос
        var grad = profile.Add<GradientSky>(true);
        grad.top.value    = new Color(0.003f, 0.003f, 0.008f, 1f);
        grad.middle.value = new Color(0.005f, 0.005f, 0.012f, 1f);
        grad.bottom.value = new Color(0.002f, 0.002f, 0.005f, 1f);
    }
}