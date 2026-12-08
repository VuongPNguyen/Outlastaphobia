// Outlastaphobia - city buildings in daylight, from photographed facade textures.
// Unlit and cheap: the sun is fixed, shadows come from one baked texture (see AcroCity.hlsl),
// and glass picks up a blurred reflection of the sky photo.
// Vertex colour: rgb = tint per building.
Shader "Outlastaphobia/City Facade"
{
    Properties
    {
        _BaseMap ("Facade", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _GlassLevel ("Glass is darker than (0 = no glass)", Range(0, 1)) = 0.4
        _GlassStrength ("Reflection strength", Range(0, 1)) = 0.6
        [NoScaleOffset] _SkyTex ("Sky panorama", 2D) = "grey" {}
        _SkyRotation ("Sky rotation (turns)", Range(0, 1)) = 0
        _StreetReflection ("Reflection of the streets", Color) = (0.2, 0.21, 0.23, 1)
        [NoScaleOffset] _ShadowTex ("Baked shadow heights", 2D) = "black" {}
        _ShadowRect ("Shadow area (min x, min z, 1/size x, 1/size z)", Vector) = (-720, -710, 0.000694, 0.000694)
        _GroundY ("Street height", Float) = -200
        _SunDir ("Sun direction (towards sun)", Vector) = (0.55, 0.74, -0.38, 0)
        _SunColor ("Sun colour", Color) = (1, 0.96, 0.88, 1)
        _AmbientSky ("Light from the sky", Color) = (0.5, 0.58, 0.72, 1)
        _AmbientGround ("Light bounced off the streets", Color) = (0.3, 0.3, 0.3, 1)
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
            #include "AcroCity.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SkyTex);
            SAMPLER(sampler_SkyTex);
            TEXTURE2D(_ShadowTex);
            SAMPLER(sampler_ShadowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                half _GlassLevel;
                half _GlassStrength;
                float _SkyRotation;
                half4 _StreetReflection;
                float4 _ShadowRect;
                float _GroundY;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientSky;
                half4 _AmbientGround;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 color : TEXCOORD3;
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
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color.rgb * _Tint.rgb;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;

                // Sunlight, cut off by the baked shadows. Step off the wall a little so a building
                // does not shade itself.
                half ndl = saturate(dot(n, normalize(_SunDir.xyz)));
                half shadow = AcroCityShadow(TEXTURE2D_ARGS(_ShadowTex, sampler_ShadowTex), _ShadowRect, i.positionWS + n * 1.5, _GroundY);

                // Sky light from above, street bounce from below; walls deep in a street get less of the sky.
                half up = n.y * 0.5 + 0.5;
                half open = lerp(saturate((i.positionWS.y - _GroundY) * 0.014 + 0.35), 1.0, saturate(n.y));
                half3 ambient = lerp(_AmbientGround.rgb, _AmbientSky.rgb, up) * open;
                half3 col = tex * i.color * (ambient + _SunColor.rgb * (ndl * shadow));

                // Glass: the darker parts of the photo reflect the sky (or the streets, seen from above).
                half lum = dot(tex, half3(0.3, 0.59, 0.11));
                half glass = saturate((_GlassLevel - lum) * 5.0) * saturate((tex.b - tex.r) * 8.0 + 0.5) * _GlassStrength;
                float3 view = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 r = reflect(view, n);
                half3 sky = SAMPLE_TEXTURE2D_LOD(_SkyTex, sampler_SkyTex, AcroSkyUV(r, _SkyRotation), 4).rgb;
                half3 mirror = lerp(_StreetReflection.rgb, sky, smoothstep(-0.08, 0.12, r.y));
                half grazing = 1.0 - saturate(dot(-view, n));
                half fresnel = 0.3 + 0.7 * grazing * grazing;
                col = lerp(col, mirror, glass * fresnel);

                // Fog per pixel: a wall can be hundreds of metres tall, too far for fog interpolated between its corners.
                col = MixFog(col, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
