// Outlastaphobia - darkens the edges of the view, drawn on top of everything (no depth test).
// Used by the Megalophobia level instead of shaking the camera: each heavy step makes the edges of the
// view pulse darker, and the vignette tightens as the giant gets closer. Works per eye in VR, because it
// uses the screen position inside the eye being drawn.
Shader "Outlastaphobia/Overlay Vignette"
{
    Properties
    {
        _Color ("Color", Color) = (0, 0, 0, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0
        _Inner ("Inner radius at full intensity", Range(0, 1.4)) = 0.35
        _Outer ("Outer radius (fully dark)", Range(0.2, 2)) = 1.25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Overlay"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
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
                half _Intensity;
                half _Inner;
                half _Outer;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // 0 at the centre of this eye's view, 1 at the middle of each edge, ~1.41 in the corners.
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float r = length((uv - 0.5) * 2.0);
                // Low intensity only darkens the far edges; high intensity closes in towards the centre.
                // (inner always stays below _Outer, so smoothstep never divides by zero.)
                half inner = lerp(_Outer - 0.2, _Inner, _Intensity);
                half dark = smoothstep(inner, _Outer, r) * _Intensity;
                return half4(_Color.rgb, saturate(dark) * _Color.a);
            }
            ENDHLSL
        }
    }
}
