// Outlastaphobia - soft textured sprite for particles (mist, wind streaks), light beams and
// lamp halos. Works as a particle material (texture x vertex colour) and, with Billboard on,
// as a camera-facing glow on a plain quad. Optional blinking for aircraft warning lights.
Shader "Outlastaphobia/Soft Sprite"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [Enum(AlphaBlend, 10, Additive, 1)] _DstBlend ("Blend", Float) = 10
        [Toggle] _Billboard ("Billboard (face the camera)", Float) = 0
        _Blink ("Blink (period s, on fraction; 0 = steady)", Vector) = (0, 0.5, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                half _DstBlend;
                half _Billboard;
                float4 _Blink;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
                if (_Billboard > 0.5)
                {
                    // Keep the quad's size but turn it towards the eye.
                    float3 scale = float3(
                        length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x)),
                        length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y)), 1.0);
                    float3 originVS = TransformWorldToView(originWS);
                    float3 positionVS = originVS + float3(v.positionOS.xy * scale.xy, 0);
                    o.positionCS = TransformWViewToHClip(positionVS);
                }
                else
                {
                    o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                }

                half4 color = v.color * _Color;
                if (_Blink.x > 0.0)
                {
                    float phase = frac(originWS.x * 0.137 + originWS.z * 0.071);
                    color.a *= step(frac(_Time.y / _Blink.x + phase), _Blink.y);
                }

                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.color;
                if (_DstBlend < 1.5)
                {
                    // Additive: fog should dim the glow, not tint it.
                    col.rgb = MixFogColor(col.rgb, half3(0, 0, 0), i.fogFactor);
                }
                else
                {
                    col.rgb = MixFog(col.rgb, i.fogFactor);
                }
                return col;
            }
            ENDHLSL
        }
    }
}
