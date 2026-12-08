// Outlastaphobia - the city floor far below: a street grid with sodium street lights and
// tiny moving car lights (white headlights, red tail lights). Everything is procedural,
// so the "traffic" costs one draw call and no scripts.
Shader "Outlastaphobia/Megalophobia City Ground"
{
    Properties
    {
        _BlockSize ("City block size (m)", Float) = 60
        _StreetWidth ("Street width (m)", Float) = 14
        _GridOffset ("Grid offset (x, z)", Vector) = (30, -20, 0, 0)
        _BlockColor ("Block ground", Color) = (0.035, 0.035, 0.045, 1)
        _StreetColor ("Asphalt", Color) = (0.07, 0.07, 0.08, 1)
        _LampColor ("Street lamp", Color) = (1.0, 0.62, 0.25, 1)
        _HeadColor ("Headlights", Color) = (1.0, 0.96, 0.85, 1)
        _TailColor ("Tail lights", Color) = (1.0, 0.1, 0.06, 1)
        _CarSpacing ("Car spacing (m)", Float) = 26
        _CarSpeed ("Car speed (m/s)", Float) = 11
        _CarDensity ("Car density", Range(0, 1)) = 0.55
        _SiteRect ("Construction site (centre x, centre z, half x, half z)", Vector) = (0, 10, 23, 23)
        _SiteColor ("Site dirt", Color) = (0.12, 0.09, 0.06, 1)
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
                float _BlockSize;
                float _StreetWidth;
                float4 _GridOffset;
                half4 _BlockColor;
                half4 _StreetColor;
                half4 _LampColor;
                half4 _HeadColor;
                half4 _TailColor;
                float _CarSpacing;
                float _CarSpeed;
                half _CarDensity;
                float4 _SiteRect;
                half4 _SiteColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Lights of the cars on one street. 'across' = signed distance from the street centre line,
            // 'along' = coordinate along the street, 'id' = which street this is.
            half3 Traffic(float across, float along, float id)
            {
                half3 sum = 0;
                for (int lane = 0; lane < 2; lane++)
                {
                    float dir = lane == 0 ? 1.0 : -1.0;          // the two lanes drive opposite ways
                    float laneCentre = dir * 2.6;
                    float t = along / _CarSpacing - dir * _Time.y * _CarSpeed / _CarSpacing + hash21(float2(id, lane)) * 7.0;
                    float car = floor(t);
                    float f = frac(t) - 0.5;                     // -0.5 .. 0.5 along one spacing
                    float present = step(hash21(float2(car, id * 3.7 + lane)), _CarDensity);
                    float lateral = (across - laneCentre) / 1.3;
                    float lengthwise = f * _CarSpacing / 3.2;    // car is ~4.5 m long
                    float body = saturate(1.0 - lateral * lateral) * saturate(1.0 - lengthwise * lengthwise);
                    // Front of the car (direction of travel) is white, the back is red.
                    float front = smoothstep(-0.2, 0.5, lengthwise * dir);
                    half3 lightCol = lerp(_TailColor.rgb * 0.8, _HeadColor.rgb, front);
                    // A soft pool of light on the road ahead of the car.
                    float ahead = (lengthwise * dir - 1.6) / 2.2;
                    float pool = saturate(1.0 - lateral * lateral * 0.5) * saturate(1.0 - ahead * ahead) * 0.18;
                    sum += present * (lightCol * body * 1.6 + _HeadColor.rgb * pool);
                }
                return sum;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz - _GridOffset.xy;
                float2 g = p / _BlockSize;
                float2 id = floor(g + 0.5);
                // Signed distance (m) from the nearest street centre line on each axis.
                float2 d = (g - id) * _BlockSize;
                float halfW = _StreetWidth * 0.5;
                float2 aa = fwidth(p);

                float streetX = 1.0 - smoothstep(halfW - aa.x, halfW + aa.x, abs(d.x)); // street running along z
                float streetZ = 1.0 - smoothstep(halfW - aa.y, halfW + aa.y, abs(d.y)); // street running along x
                float street = saturate(streetX + streetZ);

                half3 col = lerp(_BlockColor.rgb, _StreetColor.rgb, street);

                // Construction site: bare dirt with a few work-light pools.
                float2 s = abs(i.positionWS.xz - _SiteRect.xy) - _SiteRect.zw;
                float site = 1.0 - smoothstep(-1.0, 1.0, max(s.x, s.y));
                half3 siteCol = _SiteColor.rgb * (0.7 + 0.6 * hash21(floor(i.positionWS.xz / 3.0)));
                float2 lampCell = floor(i.positionWS.xz / 15.0);
                float2 lampPos = (lampCell + 0.3 + 0.4 * float2(hash21(lampCell), hash21(lampCell + 5.0))) * 15.0;
                float lampDist = length(i.positionWS.xz - lampPos);
                siteCol += _HeadColor.rgb * exp(-lampDist * lampDist / 14.0) * step(0.55, hash21(lampCell + 9.0)) * 0.9;
                col = lerp(col, siteCol, site * (1.0 - street));

                // Street lamps: pools of orange light every 22 m along both kerbs.
                float lampsX = (0.5 + 0.5 * cos(p.y / 22.0 * 6.2832)) * exp(-pow(abs(abs(d.x) - halfW + 1.0), 2.0) / 9.0);
                float lampsZ = (0.5 + 0.5 * cos(p.x / 22.0 * 6.2832)) * exp(-pow(abs(abs(d.y) - halfW + 1.0), 2.0) / 9.0);
                col += _LampColor.rgb * (pow(lampsX, 3.0) * streetX + pow(lampsZ, 3.0) * streetZ) * 0.55;

                // Dashed centre line.
                float dashX = step(abs(d.x), 0.18) * step(0.5, frac(p.y / 6.0)) * streetX * (1.0 - streetZ);
                float dashZ = step(abs(d.y), 0.18) * step(0.5, frac(p.x / 6.0)) * streetZ * (1.0 - streetX);
                col += (dashX + dashZ) * 0.12;

                // Traffic, hidden inside junctions so the two directions do not overlap.
                col += Traffic(d.x, p.y, id.x) * streetX * (1.0 - streetZ);
                col += Traffic(d.y, p.x, id.y + 100.0) * streetZ * (1.0 - streetX);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
