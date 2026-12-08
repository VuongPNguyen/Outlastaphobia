// Outlastaphobia - distant city buildings with procedural windows, some of them lit.
// One material draws the whole skyline: every building is a box in a single combined mesh.
// Vertex colour: rgb = wall tint, a = random seed per building.
Shader "Outlastaphobia/City Building"
{
    Properties
    {
        _WindowSize ("Window cell size (width, floor height)", Vector) = (3.2, 3.5, 0, 0)
        _WindowFill ("Window fill of a cell (x, y)", Vector) = (0.62, 0.5, 0, 0)
        _LitFraction ("Fraction of windows lit", Range(0, 1)) = 0.3
        _GlassColor ("Dark glass", Color) = (0.03, 0.04, 0.07, 1)
        _WarmLight ("Warm window light", Color) = (1.0, 0.72, 0.36, 1)
        _CoolLight ("Cool window light", Color) = (0.62, 0.82, 1.0, 1)
        _LightBoost ("Window light strength", Range(0, 3)) = 1.2
        _WallTint ("Wall tint (multiplies the vertex colour)", Color) = (1, 1, 1, 1)
        _RoofColor ("Roof", Color) = (0.05, 0.05, 0.06, 1)
        _SunDir ("Sun direction (towards sun)", Vector) = (0.4, 0.08, 0.9, 0)
        _SunColor ("Sun colour", Color) = (1, 0.6, 0.35, 1)
        _AmbientColor ("Ambient", Color) = (0.16, 0.18, 0.3, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _WindowSize;
                float4 _WindowFill;
                half _LitFraction;
                half4 _GlassColor;
                half4 _WarmLight;
                half4 _CoolLight;
                half _LightBoost;
                half4 _WallTint;
                half4 _RoofColor;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half seed = i.color.a;

                // Simple fixed lighting: low sun on one side, cool ambient everywhere.
                half ndl = saturate(dot(n, normalize(_SunDir.xyz)));
                half3 light = _AmbientColor.rgb + _SunColor.rgb * ndl;
                half3 wall = i.color.rgb * _WallTint.rgb * light;

                half3 col;
                if (n.y > 0.5)
                {
                    col = _RoofColor.rgb * light * 2.0;
                }
                else
                {
                    // Horizontal coordinate along the face, vertical coordinate is height.
                    float u = i.positionWS.x * abs(n.z) + i.positionWS.z * abs(n.x);
                    float2 grid = float2(u, i.positionWS.y) / _WindowSize.xy + seed * 37.0;
                    float2 cell = floor(grid);
                    float2 f = frac(grid);
                    float2 aa = fwidth(grid);

                    float2 lo = (1.0 - _WindowFill.xy) * 0.5;
                    float2 hi = 1.0 - lo;
                    float2 m = smoothstep(lo - aa, lo + aa, f) * (1.0 - smoothstep(hi - aa, hi + aa, f));
                    half mask = m.x * m.y;

                    half r = hash21(cell + seed * 91.7);
                    half litChance = _LitFraction * (0.4 + 1.2 * frac(seed * 7.31));
                    half lit = step(r, litChance);
                    half3 lamp = lerp(_WarmLight.rgb, _CoolLight.rgb, step(0.72, hash21(cell * 1.7 + 3.1))) * _LightBoost;
                    lamp *= 0.55 + 0.45 * hash21(cell + 17.0);
                    half3 window = lerp(_GlassColor.rgb + light * 0.05, lamp, lit);

                    // Far away the grid is smaller than a pixel: fade to the average look instead of shimmering.
                    half detail = saturate(1.0 - max(aa.x, aa.y) * 1.6);
                    half3 avgLamp = lerp(_WarmLight.rgb, _CoolLight.rgb, 0.28) * _LightBoost * 0.78;
                    half3 avgWindow = lerp(_GlassColor.rgb, avgLamp, litChance);
                    half fill = _WindowFill.x * _WindowFill.y;
                    half3 nearCol = lerp(wall, window, mask);
                    half3 farCol = lerp(wall, avgWindow, fill);
                    col = lerp(farCol, nearCol, detail);
                }

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
