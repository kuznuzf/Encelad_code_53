Shader "Planet/HorizonLit"
{
    Properties
    {
        _BaseColor        ("Base Color", Color) = (0.9, 0.9, 1, 1)
        _SunColor         ("Sun Color", Color) = (1, 0.97, 0.92, 1)
        _SunIntensity     ("Sun Intensity", Float) = 5
        _SunDirection     ("Sun Direction (world, toward sun)", Vector) = (0.4, 0.7, 0.5, 0)
        _AmbientColor     ("Ambient Color", Color) = (0.05, 0.05, 0.05, 1)
        _HorizonSoftness  ("Horizon Softness", Range(0.001, 0.2)) = 0.03
        _HorizonEnabled   ("Horizon Enabled", Range(0, 1)) = 1
        _PlanetCenter     ("Planet Center (world)", Vector) = (0, 0, 0, 0)
        _HorizonTex       ("Horizon Texture", 2D) = "black" {}
        _HorizonTexA ("Horizon A (dirs 0..3)", 2D) = "black" {}
        _HorizonTexB ("Horizon B (dirs 4..7)", 2D) = "black" {}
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

            V VertDepth(A IN) { V OUT; OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz); return OUT; }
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

            TEXTURE2D(_HorizonTexA);
            SAMPLER(sampler_HorizonTexA);
            TEXTURE2D(_HorizonTexB);
            SAMPLER(sampler_HorizonTexB);

            float2 OctEncode(float3 n)
            {
                n /= (abs(n.x) + abs(n.y) + abs(n.z) + 1e-6);
                float2 p = n.xy;
                if (n.z < 0)
                {
                    p = float2((1 - abs(n.y)) * (n.x >= 0 ? 1 : -1),
                            (1 - abs(n.x)) * (n.y >= 0 ? 1 : -1));
                }
                return p * 0.5 + 0.5;
            }

            float HorizonAt8(int idx, float4 a, float4 b)
            {
                int i = idx & 7;
                if (i == 0) return a.x;
                if (i == 1) return a.y;
                if (i == 2) return a.z;
                if (i == 3) return a.w;
                if (i == 4) return b.x;
                if (i == 5) return b.y;
                if (i == 6) return b.z;
                return b.w;
            }

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _SunColor;
                float  _SunIntensity;
                float4 _SunDirection;
                float4 _AmbientColor;
                float  _HorizonSoftness;
                float  _HorizonEnabled;
                float4 _PlanetCenter;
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

            // Должен совпадать с baker-логикой
            float3 ComputeT1(float3 d)
            {
                float3 r = abs(d.x) < 0.9 ? float3(1, 0, 0) : float3(0, 0, 1);
                return normalize(cross(d, r));
            }

            float SampleHorizon(float4 hPacked, int idx)
            {
                idx = idx & 3;
                if (idx == 0) return hPacked.x;
                if (idx == 1) return hPacked.y;
                if (idx == 2) return hPacked.z;
                return hPacked.w;
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(_SunDirection.xyz);
                float3 d = normalize(IN.positionWS - _PlanetCenter.xyz);

                float shadow = 1.0;

                if (_HorizonEnabled > 0.5)
                {
                    float2 octUV = OctEncode(d);
                    float4 hA = SAMPLE_TEXTURE2D(_HorizonTexA, sampler_HorizonTexA, octUV);
                    float4 hB = SAMPLE_TEXTURE2D(_HorizonTexB, sampler_HorizonTexB, octUV);

                    float3 t1 = ComputeT1(d);
                    float3 t2 = cross(d, t1);

                    float L_radial = dot(L, d);
                    float3 L_tan   = L - d * L_radial;
                    float sun_elev = atan2(L_radial, length(L_tan) + 1e-6);
                    float sun_az   = atan2(dot(L_tan, t2), dot(L_tan, t1));

                    float az_norm = sun_az / 6.28318530718;
                    az_norm -= floor(az_norm);

                    float idx_f = az_norm * 8.0;
                    float frac  = idx_f - floor(idx_f);
                    int i0 = int(floor(idx_f)) & 7;
                    int i1 = (i0 + 1) & 7;

                    float hor0 = HorizonAt8(i0, hA, hB);
                    float hor1 = HorizonAt8(i1, hA, hB);
                    float horizon = lerp(hor0, hor1, frac);

                    shadow = smoothstep(horizon - _HorizonSoftness * 0.5,
                                        horizon + _HorizonSoftness * 0.5, sun_elev);
                }

                float ndl = saturate(dot(N, L));
                float3 sunCol = _SunColor.rgb * _SunIntensity;
                float3 lit = _BaseColor.rgb * (_AmbientColor.rgb + sunCol * ndl * shadow);
                return float4(lit, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}