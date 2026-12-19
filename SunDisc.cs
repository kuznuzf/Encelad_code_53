using UnityEngine;
using UnityEngine.Rendering;

public class SunDisc : MonoBehaviour
{
    Camera _cam;
    Vector3 _toSun;
    float _distance;

    public static SunDisc Create(Camera cam, Vector3 toSun, float distance,
                                 float angularRadiusRad, float intensity)
    {
        var go = new GameObject("SunDisc");
        var sd = go.AddComponent<SunDisc>();
        sd._cam = cam;
        sd._toSun = toSun.normalized;
        sd._distance = Mathf.Min(distance, cam.farClipPlane * 0.9f);
        sd.Build(angularRadiusRad, intensity);
        return sd;
    }

    void Build(float angularRadiusRad, float intensity)
    {
        float halfSize = _distance * Mathf.Tan(Mathf.Max(1e-4f, angularRadiusRad));

        var mesh = new Mesh { name = "SunDiscMesh" };
        mesh.vertices = new[]
        {
            new Vector3(-halfSize, -halfSize, 0f),
            new Vector3( halfSize, -halfSize, 0f),
            new Vector3( halfSize,  halfSize, 0f),
            new Vector3(-halfSize,  halfSize, 0f),
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(1f, 1f), new Vector2(0f, 1f),
        };
        // Двусторонний квад
        mesh.triangles = new[]
        {
            0, 1, 2,  0, 2, 3,
            0, 2, 1,  0, 3, 2,
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var mf = gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        var mr = gameObject.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        var tex = CreateRadialTexture(128);

        var sh = Shader.Find("HDRP/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Texture");
        if (sh == null)
        {
            Debug.LogError("[SunDisc] Unlit shader not found");
            return;
        }

        var mat = new Material(sh) { name = "SunDiscMat" };

        Color hdr = new Color(1f, 0.90f, 0.70f, 1f) * Mathf.Max(0.01f, intensity);
        hdr.a = 1f;

        mat.SetColor("_UnlitColor", hdr);
        mat.SetColor("_BaseColor", hdr);
        mat.SetColor("_EmissiveColor", hdr);

        mat.SetTexture("_UnlitColorMap", tex);
        mat.SetTexture("_BaseColorMap", tex);
        mat.SetTexture("_EmissiveColorMap", tex);

        // HDRP/Unlit прозрачность + additive
        mat.SetFloat("_SurfaceType", 1f);
        mat.SetFloat("_BlendMode", 1f);   // 0 Alpha, 1 Additive
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_ZTestGBuffer", 4f); // LEqual
        mat.SetFloat("_ZTest", 4f);
        mat.SetFloat("_CullMode", 0f);     // Off
        mat.SetFloat("_DoubleSidedEnable", 1f);

        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_BLENDMODE_ADD");
        mat.EnableKeyword("_DOUBLESIDED_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        mr.sharedMaterial = mat;
        UpdateTransform();
    }

    void LateUpdate()
    {
        if (_cam != null) UpdateTransform();
    }

    void UpdateTransform()
    {
        transform.position = _cam.transform.position + _toSun * _distance;

        // Квад радиально-симметричен, поэтому roll не важен — главное не выродиться
        Vector3 up = Mathf.Abs(Vector3.Dot(_toSun, Vector3.up)) > 0.99f
                     ? Vector3.forward : Vector3.up;
        // Нормаль квада -Z смотрит на камеру, когда +Z = _toSun
        transform.rotation = Quaternion.LookRotation(_toSun, up);
    }

    static Texture2D CreateRadialTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color coreCol = new Color(1f, 0.98f, 0.92f);
        Color haloCol = new Color(1f, 0.55f, 0.18f);
        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / size * 2f - 1f;
                float fy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(fx * fx + fy * fy);

                Color c = new Color(0, 0, 0, 0);
                if (r < 1f)
                {
                    float core = 1f - Mathf.SmoothStep(0.10f, 0.32f, r);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
                    float alpha = Mathf.Clamp01(core + halo * 0.85f);
                    Color rgb = Color.Lerp(haloCol, coreCol, Mathf.Clamp01(core));
                    c = new Color(rgb.r, rgb.g, rgb.b, alpha);
                }
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }
}