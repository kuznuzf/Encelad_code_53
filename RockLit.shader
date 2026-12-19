Shader "Planet/RockLit"
{
    Properties
    {
        _BaseColor        ("Base Color", Color) = (0.65, 0.68, 0.74, 1)
        _SunColor         ("Sun Color", Color) = (1, 0.97, 0.92, 1)
        _SunIntensity     ("Sun Intensity", Float) = 5
        _SunDirection     ("Sun Direction (world, toward sun)", Vector) = (0.4, 0.7, 0.5, 0)
        _AmbientColor     ("Ambient Color", Color) = (0.05, 0.05, 0.05, 1)
        _NoiseScale       ("Noise Scale", Float) = 0.03
        _NoiseStrength    ("Noise Strength", Range(0, 1)) = 0.35
        _NoiseDetail      ("Noise Detail (octaves)", Range(1, 6)) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        // ---------- Depth prepass ----------
        Pass
        {
            Name "DepthForwardOnly"
            Tags { "LightMode"="DepthForwardOnly" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };

            V VertDepth(A IN)
            {
                V OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            float4 FragDepth(V IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------- Forward ----------
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="ForwardOnly" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _SunColor;
                float  _SunIntensity;
                float4 _SunDirection;
                float4 _AmbientColor;
                float  _NoiseScale;
                float  _NoiseStrength;
                float  _NoiseDetail;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.positionWS = GetAbsolutePositionWS(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float valueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = hash31(i + float3(0,0,0));
                float n100 = hash31(i + float3(1,0,0));
                float n010 = hash31(i + float3(0,1,0));
                float n110 = hash31(i + float3(1,1,0));
                float n001 = hash31(i + float3(0,0,1));
                float n101 = hash31(i + float3(1,0,1));
                float n011 = hash31(i + float3(0,1,1));
                float n111 = hash31(i + float3(1,1,1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);
                return lerp(nxy0, nxy1, u.z);
            }

            float fbm(float3 p, int octaves)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < octaves; k++)
                {
                    v += a * valueNoise(p);
                    p *= 2.03;
                    a *= 0.5;
                }
                return v;
            }

            float3 NoiseGradient(float3 p, int octaves)
            {
                const float e = 0.5;
                float f0 = fbm(p, octaves);
                float fx = fbm(p + float3(e, 0, 0), octaves);
                float fy = fbm(p + float3(0, e, 0), octaves);
                float fz = fbm(p + float3(0, 0, e), octaves);
                return float3(fx - f0, fy - f0, fz - f0) / e;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(_SunDirection.xyz);

                float3 p = IN.positionWS * _NoiseScale;
                float3 g = NoiseGradient(p, (int)_NoiseDetail);
                float3 nPerturbed = normalize(N - _NoiseStrength * (g - N * dot(g, N)));

                float ndl = saturate(dot(nPerturbed, L));
                float3 sunCol = _SunColor.rgb * _SunIntensity;
                float3 lit = _BaseColor.rgb * (_AmbientColor.rgb + sunCol * ndl);
                return float4(lit, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}