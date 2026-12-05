// Outlastaphobia - glowing floor guides drawn on top of everything, so they stay visible
// while the screen is faded to black.
//   Style 0: a path strip with chevrons that scroll towards +V (the walking direction).
//   Style 1: a pulsing ring (the "stand here" marker).
Shader "Outlastaphobia/Overlay Guide"
{
    Properties
    {
        _Color ("Color", Color) = (0.2, 0.9, 1, 1)
        [Enum(Path, 0, Ring, 1)] _Style ("Style", Float) = 0
        _Length ("Path length in metres (Style 0)", Float) = 3
        _Speed ("Animation speed", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay+2" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OverlayGuide"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Style;
                half _Length;
                half _Speed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half alpha;
                if (_Style < 0.5)
                {
                    // Path: soft side edges, bright border lines, chevrons every 0.5 m.
                    half side = abs(i.uv.x - 0.5) * 2.0;                 // 0 centre .. 1 edge
                    half border = smoothstep(0.80, 0.90, side) * (1.0 - smoothstep(0.96, 1.0, side));
                    half metres = i.uv.y * _Length;
                    half chevron = frac((metres - side * 0.22) * 2.0 - _Time.y * _Speed);
                    half arrow = smoothstep(0.0, 0.08, chevron) * (1.0 - smoothstep(0.30, 0.38, chevron));
                    arrow *= 1.0 - smoothstep(0.55, 0.75, side);
                    half ends = smoothstep(0.0, 0.03, i.uv.y) * (1.0 - smoothstep(0.97, 1.0, i.uv.y));
                    alpha = saturate(border + arrow * 0.8 + 0.08 * (1.0 - side)) * ends;
                }
                else
                {
                    // Ring: a steady outer circle and a second one that pulses outwards.
                    half r = length(i.uv - 0.5) * 2.0;
                    half outer = smoothstep(0.80, 0.86, r) * (1.0 - smoothstep(0.94, 1.0, r));
                    half phase = frac(_Time.y * _Speed);
                    half pulse = smoothstep(phase - 0.08, phase, r) * (1.0 - smoothstep(phase, phase + 0.08, r));
                    pulse *= (1.0 - phase) * step(r, 0.8);
                    half core = (1.0 - smoothstep(0.0, 0.8, r)) * 0.15;
                    alpha = saturate(outer + pulse + core);
                }
                return half4(_Color.rgb, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
