// Outlastaphobia - daylight skybox from a panoramic sky photo (equirectangular).
// Below the horizon the photo is replaced by haze, which is also the scene's fog colour,
// so the far end of the city melts into the sky.
Shader "Outlastaphobia/Photo Sky"
{
    Properties
    {
        [NoScaleOffset] _SkyTex ("Sky panorama", 2D) = "grey" {}
        _SkyRotation ("Rotation (turns)", Range(0, 1)) = 0
        _Exposure ("Exposure", Range(0.2, 2)) = 1
        _HorizonColor ("Haze at and below the horizon", Color) = (0.71, 0.73, 0.8, 1)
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
            #include "AcroCity.hlsl"

            TEXTURE2D(_SkyTex);
            SAMPLER(sampler_SkyTex);

            CBUFFER_START(UnityPerMaterial)
                float _SkyRotation;
                half _Exposure;
                half4 _HorizonColor;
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

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                // The sky is always magnified, so read the top mip (this also hides the seam behind the viewer).
                half3 col = SAMPLE_TEXTURE2D_LOD(_SkyTex, sampler_SkyTex, AcroSkyUV(d, _SkyRotation), 0).rgb * _Exposure;
                half haze = smoothstep(0.09, -0.01, d.y);
                col = lerp(col, _HorizonColor.rgb, haze);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
