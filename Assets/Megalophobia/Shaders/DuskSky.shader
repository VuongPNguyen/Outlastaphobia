// Outlastaphobia - procedural dusk skybox: colour gradient, low sun with glow,
// thin streak clouds near the horizon and stars overhead. No textures.
Shader "Outlastaphobia/Dusk Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.04, 0.06, 0.18, 1)
        _MidColor ("Mid sky", Color) = (0.25, 0.22, 0.42, 1)
        _HorizonColor ("Horizon", Color) = (0.95, 0.48, 0.25, 1)
        _GroundColor ("Below horizon (haze)", Color) = (0.20, 0.17, 0.24, 1)
        _SunDir ("Sun direction (towards sun)", Vector) = (0.4, 0.08, 0.9, 0)
        _SunColor ("Sun colour", Color) = (1, 0.72, 0.4, 1)
        _SunSize ("Sun disc size", Range(0.005, 0.1)) = 0.035
        _GlowPower ("Sun glow tightness", Range(1, 64)) = 10
        _CloudColor ("Cloud colour", Color) = (0.55, 0.3, 0.32, 1)
        _CloudAmount ("Cloud amount", Range(0, 1)) = 0.5
        _StarBrightness ("Star brightness", Range(0, 2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float4 _SunDir;
                half4 _SunColor;
                half _SunSize;
                half _GlowPower;
                half4 _CloudColor;
                half _CloudAmount;
                half _StarBrightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float3 sunDir = normalize(_SunDir.xyz);
                half y = dir.y;

                // Gradient: horizon -> mid -> zenith, and haze below the horizon.
                half3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.22, y));
                col = lerp(col, _ZenithColor.rgb, smoothstep(0.15, 0.75, y));
                col = lerp(col, _GroundColor.rgb, smoothstep(0.0, -0.18, y));

                // Sun glow hugs the horizon, plus a small disc.
                half d = dot(dir, sunDir);
                half horizonBand = 1.0 - smoothstep(0.0, 0.45, abs(y));
                half glow = pow(saturate(d), _GlowPower);
                col += _SunColor.rgb * glow * (0.35 + 0.65 * horizonBand);
                half disc = smoothstep(1.0 - _SunSize * _SunSize, 1.0 - _SunSize * _SunSize * 0.5, d);
                col = lerp(col, _SunColor.rgb * 1.6, disc);

                // Streak clouds: noise stretched along the horizon, lit warmer on the sun side.
                float az = atan2(dir.x, dir.z);
                float2 cuv = float2(az * 2.5, y * 16.0);
                half clouds = valueNoise(cuv) * 0.65 + valueNoise(cuv * 2.7 + 11.3) * 0.35;
                half cloudBand = smoothstep(0.02, 0.10, y) * (1.0 - smoothstep(0.22, 0.42, y));
                half cloudMask = smoothstep(1.0 - _CloudAmount * 0.75, 1.0, clouds) * cloudBand;
                half3 cloudCol = lerp(_CloudColor.rgb, _SunColor.rgb, saturate(d) * 0.7);
                col = lerp(col, cloudCol, cloudMask * 0.75);

                // Stars: one per cell of a coarse 3D grid, only high in the sky and away from the glow.
                float3 sp = dir * 90.0;
                float3 cell = floor(sp);
                float3 local = frac(sp) - 0.5;
                half h = hash31(cell);
                half star = step(0.985, h) * (1.0 - smoothstep(0.05, 0.22, length(local)));
                star *= 0.6 + 0.4 * sin(_Time.y * (1.5 + h * 4.0) + h * 40.0);
                star *= smoothstep(0.18, 0.6, y) * (1.0 - saturate(glow * 4.0)) * (1.0 - cloudMask);
                col += star * _StarBrightness;

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
