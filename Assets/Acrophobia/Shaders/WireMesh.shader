// Outlastaphobia - anti-aliased wire mesh / lattice drawn procedurally from UVs.
// Used for the hoist cage panels, safety fencing and the long faces of the hoist mast.
//   Pattern 0: square grid.   Pattern 1: diamond grid.   Pattern 2: truss (rails + X bracing).
Shader "Outlastaphobia/Wire Mesh"
{
    Properties
    {
        _Color ("Wire colour", Color) = (0.55, 0.57, 0.6, 1)
        [Enum(Grid, 0, Diamond, 1, Truss, 2)] _Pattern ("Pattern", Float) = 0
        _Cells ("Cells per UV unit (x, y)", Vector) = (20, 20, 0, 0)
        _Thickness ("Wire thickness (fraction of a cell)", Range(0.01, 0.4)) = 0.1
        _SunDir ("Sun direction (towards sun)", Vector) = (0.4, 0.08, 0.9, 0)
        _SunColor ("Sun colour", Color) = (1, 0.6, 0.35, 1)
        _AmbientColor ("Ambient", Color) = (0.3, 0.32, 0.45, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Pattern;
                float4 _Cells;
                half _Thickness;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv * _Cells.xy;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Coverage of a line whose centre is at distance 'd' (in cells), with half thickness 't'.
            half Line(float d, float t, float aa)
            {
                return 1.0 - smoothstep(t - aa, t + aa, d);
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 uv = i.uv;
                float2 w = fwidth(uv);
                float aa = max(w.x, w.y);
                float t = _Thickness * 0.5;
                half coverage;
                half average;

                if (_Pattern < 0.5)
                {
                    float2 g = abs(frac(uv) - 0.5);
                    coverage = max(Line(0.5 - g.x, t, w.x), Line(0.5 - g.y, t, w.y));
                    average = _Thickness * 2.0;
                }
                else if (_Pattern < 1.5)
                {
                    float2 r = float2(uv.x + uv.y, uv.x - uv.y) * 0.7071;
                    float2 g = abs(frac(r) - 0.5);
                    coverage = max(Line(0.5 - g.x, t, aa), Line(0.5 - g.y, t, aa));
                    average = _Thickness * 2.0;
                }
                else
                {
                    // Truss: two vertical rails, a horizontal strut per cell and X bracing.
                    float2 f = frac(uv);
                    half rails = max(Line(f.x, t * 1.6, w.x), Line(1.0 - f.x, t * 1.6, w.x));
                    half strut = max(Line(f.y, t, w.y), Line(1.0 - f.y, t, w.y));
                    half diagA = Line(abs(f.x - f.y) * 0.7071, t, aa);
                    half diagB = Line(abs(f.x + f.y - 1.0) * 0.7071, t, aa);
                    coverage = max(max(rails, strut), max(diagA, diagB));
                    average = _Thickness * 4.5;
                }

                // Once a cell is smaller than about a pixel, use the average coverage (no shimmer).
                half farBlend = saturate(aa * 2.5 - 0.5);
                half alpha = lerp(coverage, saturate(average), farBlend);

                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
                half ndl = saturate(dot(n, normalize(_SunDir.xyz)));
                half3 col = _Color.rgb * (_AmbientColor.rgb + _SunColor.rgb * ndl);
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
