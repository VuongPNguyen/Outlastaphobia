// Outlastaphobia - Megalophobia level: the Sentinel's skin (and eyes and teeth).
// The colour is painted into the sculpted meshes' vertex colours (rgb, with ambient occlusion baked in);
// vertex alpha masks the emission (the irises). Lighting is fixed and cheap, like the city: a low sun,
// soft "wrap" light that goes reddish where it fades (waxy, slightly translucent skin), sky/ground
// ambient, a soft fill from the sky in front of it, a rim of light where the sun is behind it, and a small sheen.
Shader "Outlastaphobia/Giant Skin"
{
    Properties
    {
        _Tint ("Tint (multiplies the vertex colour)", Color) = (1, 1, 1, 1)
        _SunDir ("Sun direction (towards sun)", Vector) = (0.4, 0.08, 0.9, 0)
        _SunColor ("Sun colour", Color) = (1, 0.6, 0.35, 1)
        _AmbientColor ("Sky ambient", Color) = (0.16, 0.18, 0.3, 1)
        _GroundAmbient ("Ground ambient", Color) = (0.12, 0.09, 0.09, 1)
        _FillDir ("Fill light direction (towards the light)", Vector) = (0, 0.6, -1, 0)
        _FillColor ("Fill light (the glow of the sky and the city)", Color) = (0.3, 0.3, 0.38, 1)
        _Wrap ("Wrap lighting", Range(0, 1)) = 0.5
        _ScatterColor ("Colour where the light fades", Color) = (0.75, 0.25, 0.2, 1)
        _RimColor ("Rim light", Color) = (1, 0.55, 0.4, 1)
        _RimPower ("Rim tightness", Range(1, 10)) = 4
        _Gloss ("Sheen tightness", Range(2, 256)) = 18
        _SpecStrength ("Sheen strength", Range(0, 2)) = 0.12
        [HDR] _EmissionColor ("Emission (masked by vertex alpha)", Color) = (0, 0, 0, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "Skin"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientColor;
                half4 _GroundAmbient;
                float4 _FillDir;
                half4 _FillColor;
                half _Wrap;
                half4 _ScatterColor;
                half4 _RimColor;
                half _RimPower;
                half _Gloss;
                half _SpecStrength;
                half4 _EmissionColor;
                half _Cull;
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

            half4 frag(Varyings i, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                n = frontFace ? n : -n;
                half3 l = normalize(_SunDir.xyz);
                half3 vdir = normalize(GetCameraPositionWS() - i.positionWS);

                half ndl = dot(n, l);
                half wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                // Where the light fades the skin goes slightly red, as if light came through it.
                half fade = saturate(1.0 - abs(ndl + 0.15) * 2.2);
                half3 sun = _SunColor.rgb * wrap * lerp(half3(1, 1, 1), _ScatterColor.rgb * 1.6, fade * 0.55);
                half3 ambient = lerp(_GroundAmbient.rgb, _AmbientColor.rgb, n.y * 0.5 + 0.5);

                half3 albedo = i.color.rgb * _Tint.rgb;
                half fillWrap = saturate(dot(n, normalize(_FillDir.xyz)) * 0.5 + 0.5);
                half3 fill = _FillColor.rgb * fillWrap * fillWrap;
                half3 col = albedo * (ambient + sun + fill);

                // Rim: the low sun is behind the giant, so its outline glows when you look towards the sun.
                half facing = 1.0 - saturate(dot(n, vdir));
                half backlit = saturate(dot(-vdir, l) * 0.6 + 0.4);
                col += _RimColor.rgb * albedo * pow(facing, _RimPower) * backlit * 1.4;

                half3 h = normalize(l + vdir);
                col += _SunColor.rgb * pow(saturate(dot(n, h)), _Gloss) * _SpecStrength * saturate(ndl * 4.0);

                col += _EmissionColor.rgb * i.color.a;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
