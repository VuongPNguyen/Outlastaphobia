// Outlastaphobia - cloth that flutters in the wind (flags, tarps, caution tape).
// UV.x = 0 at the fixed edge and 1 at the free edge. The global float _OlaGust (0..1),
// set by HeightAmbience, makes every cloth in the scene whip harder during a gust.
Shader "Outlastaphobia/Wind Cloth"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.42, 0.05, 1)
        _StripeColor ("Stripe colour", Color) = (0.05, 0.05, 0.05, 1)
        _Stripes ("Stripe count along the cloth (0 = plain)", Float) = 0
        _Amplitude ("Flutter amplitude (m)", Float) = 0.08
        _Waves ("Waves along the cloth", Float) = 7
        _Speed ("Flutter speed", Float) = 9
        _SunDir ("Sun direction (towards sun)", Vector) = (0.4, 0.08, 0.9, 0)
        _SunColor ("Sun colour", Color) = (1, 0.6, 0.35, 1)
        _AmbientColor ("Ambient", Color) = (0.3, 0.32, 0.45, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _StripeColor;
                half _Stripes;
                half _Amplitude;
                half _Waves;
                half _Speed;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientColor;
            CBUFFER_END

            float _OlaGust;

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

                float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
                float phase = worldOrigin.x * 1.7 + worldOrigin.z * 2.3;
                float strength = 0.45 + 0.9 * _OlaGust;
                float free = v.uv.x;                                  // 0 at the fixed edge
                float t = _Time.y * _Speed * (0.8 + 0.5 * _OlaGust);
                float wave = sin(free * _Waves - t + phase + v.uv.y * 1.9)
                           + 0.45 * sin(free * _Waves * 2.3 - t * 1.7 + phase * 1.3);
                float offset = wave * _Amplitude * free * strength;
                float slope = cos(free * _Waves - t + phase + v.uv.y * 1.9) * _Waves * _Amplitude * free * strength;

                float3 pos = v.positionOS.xyz + v.normalOS * offset;
                pos.y -= free * free * 0.04 * (1.0 - _OlaGust);       // the free end hangs a little in calm air

                // Tilt the normal by the wave slope so the folds catch the light.
                float3 normal = normalize(v.normalOS - float3(1, 0, 0) * slope * 0.6);

                o.positionCS = TransformObjectToHClip(pos);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 base = _Color.rgb;
                if (_Stripes > 0.5)
                {
                    half s = frac((i.uv.x * _Stripes + i.uv.y * 0.9));
                    base = lerp(_Color.rgb, _StripeColor.rgb, step(0.5, s));
                }

                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
                half ndl = dot(n, normalize(_SunDir.xyz));
                // Thin cloth: light also shows through from behind.
                half lightAmount = saturate(ndl) + saturate(-ndl) * 0.45;
                half3 col = base * (_AmbientColor.rgb + _SunColor.rgb * lightAmount);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
