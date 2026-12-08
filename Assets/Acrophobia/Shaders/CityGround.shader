// Outlastaphobia - the city floor far below, in daylight: photographed asphalt with lane markings,
// zebra crossings, pavements with street trees, car parks, parks, and traffic that actually moves.
// Everything except the two photo textures is drawn procedurally, so the whole street level is one
// draw call with no scripts. Building shadows come from the baked shadow texture (see AcroCity.hlsl).
Shader "Outlastaphobia/City Ground"
{
    Properties
    {
        [NoScaleOffset] _RoadTex ("Road (two lanes, markings run along V)", 2D) = "grey" {}
        [NoScaleOffset] _PaveTex ("Paving", 2D) = "grey" {}
        [NoScaleOffset] _BlockTex ("Block kinds (0 built, 0.5 car park, 1 park)", 2D) = "black" {}
        _BlockTexInfo ("Block texture (index offset, 1 / count)", Vector) = (10.5, 0.047619, 0, 0)
        _BlockSize ("City block size (m)", Float) = 60
        _StreetWidth ("Street width (m)", Float) = 14
        _Sidewalk ("Pavement width (m)", Float) = 3.2
        _GridOffset ("Grid offset (x, z)", Vector) = (30, -20, 0, 0)
        _PaveColor ("Pavement tint", Color) = (0.74, 0.73, 0.7, 1)
        _LotColor ("Paved lot tint", Color) = (0.5, 0.5, 0.5, 1)
        _GrassColor ("Grass", Color) = (0.3, 0.42, 0.17, 1)
        _TreeColor ("Tree crowns", Color) = (0.17, 0.3, 0.1, 1)
        _CarSpacing ("Car spacing (m)", Float) = 24
        _CarSpeed ("Car speed (m/s)", Float) = 11
        _CarDensity ("Car density", Range(0, 1)) = 0.55
        _SiteRect ("Construction site (centre x, centre z, half x, half z)", Vector) = (0, 10, 23, 23)
        _SiteColor ("Site dirt", Color) = (0.56, 0.47, 0.36, 1)
        [NoScaleOffset] _ShadowTex ("Baked shadow heights", 2D) = "black" {}
        _ShadowRect ("Shadow area (min x, min z, 1/size x, 1/size z)", Vector) = (-720, -710, 0.000694, 0.000694)
        _SunDir ("Sun direction (towards sun)", Vector) = (0.55, 0.74, -0.38, 0)
        _SunColor ("Sun colour", Color) = (1, 0.96, 0.88, 1)
        _AmbientSky ("Light from the sky", Color) = (0.5, 0.58, 0.72, 1)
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

            TEXTURE2D(_RoadTex);
            SAMPLER(sampler_RoadTex);
            TEXTURE2D(_PaveTex);
            SAMPLER(sampler_PaveTex);
            TEXTURE2D(_BlockTex);
            SAMPLER(sampler_BlockTex);
            TEXTURE2D(_ShadowTex);
            SAMPLER(sampler_ShadowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BlockTexInfo;
                float _BlockSize;
                float _StreetWidth;
                float _Sidewalk;
                float4 _GridOffset;
                half4 _PaveColor;
                half4 _LotColor;
                half4 _GrassColor;
                half4 _TreeColor;
                float _CarSpacing;
                float _CarSpeed;
                half _CarDensity;
                float4 _SiteRect;
                half4 _SiteColor;
                float4 _ShadowRect;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientSky;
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // 1 inside a rectangle of the given half-size centred on the origin, with soft edges 'aa' wide.
            half RectMask(float2 q, float2 halfSize, float aa)
            {
                float2 m = saturate((halfSize - abs(q)) / aa + 0.5);
                return m.x * m.y;
            }

            half3 CarPaint(float r)
            {
                float k = frac(r * 53.0);
                // Mostly white, black and grey, as on a real street; a few colours.
                half3 c = half3(0.84, 0.84, 0.82);                    // white
                c = k > 0.30 ? half3(0.07, 0.07, 0.08) : c;           // black
                c = k > 0.52 ? half3(0.47, 0.49, 0.51) : c;           // silver
                c = k > 0.72 ? half3(0.24, 0.25, 0.27) : c;           // dark grey
                c = k > 0.84 ? half3(0.40, 0.09, 0.07) : c;           // dark red
                c = k > 0.90 ? half3(0.10, 0.16, 0.30) : c;           // navy
                c = k > 0.96 ? half3(0.80, 0.62, 0.10) : c;           // taxi yellow
                return c;
            }

            // A car seen from above: paint, with a dark band of glass round the roof.
            // 'q' = metres from the car's centre (x across, y along), 'heading' = +1 / -1 along y.
            half3 CarTop(float2 q, float halfLength, float heading, float r, float aa, out half body)
            {
                body = RectMask(q, float2(0.92, halfLength), aa);
                float2 cabinCentre = float2(0.0, -0.22 * heading);
                half cabin = RectMask(q - cabinCentre, float2(0.8, halfLength * 0.52), aa);
                half roof = RectMask(q - cabinCentre, float2(0.7, halfLength * 0.3), aa);
                half3 paint = CarPaint(r);
                return lerp(paint, half3(0.05, 0.06, 0.08), saturate(cabin - roof) * 0.85);
            }

            // Tree crowns along a pavement. 'q' = (across the street, along the street).
            half StreetTree(float2 q, float sid, float treeLine, float cross, float halfW)
            {
                float s = q.x < 0.0 ? -1.0 : 1.0;
                float cell = floor(q.y / 9.0);
                float h = hash21(float2(cell, sid + s * 31.0));
                float centre = (cell + 0.5) * 9.0 + (h - 0.5) * 3.0;
                float dist = length(float2(q.x - s * treeLine, q.y - centre));
                float radius = 1.7 + h * 0.9;
                return (1.0 - smoothstep(radius - 0.7, radius, dist)) * step(0.22, h) * step(halfW + 7.0, abs(cross));
            }

            // Tree crowns scattered over a park. 'q' = world position on the ground.
            half ParkTree(float2 q)
            {
                float2 cell = floor(q / 11.0);
                float h = hash21(cell);
                float2 centre = (cell + 0.25 + 0.5 * float2(h, frac(h * 17.0))) * 11.0;
                float radius = 2.4 + frac(h * 7.0) * 1.8;
                return (1.0 - smoothstep(radius - 0.9, radius, length(q - centre))) * step(0.35, frac(h * 29.0));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 pw = i.positionWS.xz;
                float2 p = pw - _GridOffset.xy;
                float2 g = p / _BlockSize;
                float2 id = floor(g + 0.5);
                float2 d = (g - id) * _BlockSize;       // signed distance (m) to the nearest street centre line, per axis
                float halfW = _StreetWidth * 0.5;
                float2 dpdx = ddx(pw);
                float2 dpdy = ddy(pw);
                float aa = max(max(abs(dpdx.x) + abs(dpdy.x), abs(dpdx.y) + abs(dpdy.y)), 0.02); // metres per pixel
                half detail = saturate(2.2 - aa * 1.4); // small things fade out once a pixel covers more than a metre

                // Work in the frame of the nearest street: 'across' it, 'along' it, and how far the next crossing is.
                bool zStreet = abs(d.x) < abs(d.y);
                float across = zStreet ? d.x : d.y;
                float along = zStreet ? p.y : p.x;
                float cross = zStreet ? d.y : d.x;
                float sid = zStreet ? id.x : id.y + 100.0;
                float2 gx = zStreet ? dpdx : dpdx.yx;
                float2 gy = zStreet ? dpdy : dpdy.yx;
                float2 sunFlat = normalize(_SunDir.xz);
                float2 awayFromSun = zStreet ? -sunFlat : -sunFlat.yx;   // in the street's frame
                float shadowPerMetre = _SunDir.y > 0.05 ? sqrt(1.0 - _SunDir.y * _SunDir.y) / _SunDir.y : 0.0;

                float edge = abs(across) - halfW;       // negative on the carriageway
                half onRoad = 1.0 - smoothstep(-aa * 0.5, aa * 0.5, edge);
                half junction = step(abs(cross), halfW);

                // ---- carriageway: the road photo twice across (four lanes), plain asphalt in the junctions
                float tileW = halfW;
                float2 uvLane = float2(across / tileW + 1.0, along / (tileW * 2.0));
                float2 uvPlain = float2(0.2 + abs(frac(pw.x * 0.031) - 0.5) * 0.2, pw.y / (tileW * 2.0));
                float2 uvRoad = junction > 0.5 ? uvPlain : uvLane;
                float2 rdx = junction > 0.5 ? float2(dpdx.x * 0.0062, dpdx.y / (tileW * 2.0)) : float2(gx.x / tileW, gx.y / (tileW * 2.0));
                float2 rdy = junction > 0.5 ? float2(dpdy.x * 0.0062, dpdy.y / (tileW * 2.0)) : float2(gy.x / tileW, gy.y / (tileW * 2.0));
                half3 road = SAMPLE_TEXTURE2D_GRAD(_RoadTex, sampler_RoadTex, uvRoad, rdx, rdy).rgb;

                // Zebra crossings on each approach to a junction.
                float approach = abs(cross) - halfW;
                half zebra = step(1.0, approach) * step(approach, 4.2) * step(0.5, frac(across / 1.1 + 0.25)) * step(abs(across), halfW - 0.6);
                road = lerp(road, half3(0.74, 0.74, 0.72), zebra * (1.0 - junction) * detail * 0.85);

                // ---- everything that is not carriageway
                half3 pave = SAMPLE_TEXTURE2D(_PaveTex, sampler_PaveTex, pw / 6.0).rgb;
                half grain = dot(pave, half3(0.33, 0.33, 0.34)) * 1.25;      // about 1, with the photo's blotches

                float2 blockId = floor(g + 1.0);
                half kind = SAMPLE_TEXTURE2D_LOD(_BlockTex, sampler_BlockTex, (blockId + _BlockTexInfo.x) * _BlockTexInfo.y, 0).r;
                float inner = min(abs(d.x), abs(d.y)) - halfW - _Sidewalk;   // positive inside the block, past the pavement

                half3 lot = _LotColor.rgb * grain;
                half treeCrown = 0.0;
                half treeShade = 0.0;
                half3 parkedCol = 0.0;
                half parked = 0.0;
                half parkedShade = 0.0;

                if (kind > 0.75)
                {
                    // Park: grass, a gravel path round the edge, trees.
                    half mottle = 0.8 + 0.4 * hash21(floor(pw / 2.5));
                    lot = _GrassColor.rgb * grain * mottle;
                    half path = step(abs(inner - 5.0), 1.1);
                    lot = lerp(lot, half3(0.62, 0.57, 0.47) * grain, path);
                    half keepOff = step(4.5, inner);
                    treeCrown = ParkTree(pw) * keepOff;
                    treeShade = ParkTree(pw + sunFlat * (4.5 * shadowPerMetre)) * keepOff;
                }
                else if (kind > 0.25)
                {
                    // Car park: dark asphalt, rows of parked cars with a lane between each pair of rows.
                    lot = half3(0.2, 0.2, 0.21) * grain;
                    float2 q = float2(d.x, d.y);
                    float row = frac(q.y / 16.0) * 16.0;                     // 0..16 m: two rows of bays, then a lane
                    float bay = row < 5.2 ? 2.6 : 7.8;
                    float bayHeading = row < 5.2 ? 1.0 : -1.0;
                    float slot = floor(q.x / 2.7);
                    float r = hash21(float2(slot, floor(q.y / 16.0) * 2.0 + bayHeading) + blockId * 7.3);
                    float2 local = float2(q.x - (slot + 0.5) * 2.7, row - bay);
                    half bays = step(row, 10.4) * step(3.0, inner) * detail;
                    half present = bays * step(0.3, r);
                    half body;
                    parkedCol = CarTop(local, 2.2, bayHeading, r, aa, body);
                    parked = body * present;
                    float2 off = -sunFlat * (1.3 * shadowPerMetre);
                    parkedShade = RectMask(local - off, float2(1.0, 2.3), aa + 0.4) * present;
                    half divider = step(0.47, abs(frac(q.x / 2.7) - 0.5)) * bays;
                    lot = lerp(lot, half3(0.7, 0.7, 0.68), divider * 0.7);
                }

                half3 walk = _PaveColor.rgb * grain;
                half3 ground = lerp(walk, lot, smoothstep(-aa * 0.5, aa * 0.5, inner));
                // Kerb: a pale stone edge between road and pavement.
                half kerb = (1.0 - smoothstep(0.3, 0.3 + aa, abs(edge - 0.15))) * detail;
                ground = lerp(ground, half3(0.8, 0.79, 0.76) * grain, kerb * 0.6);

                half3 col = lerp(ground, road, onRoad);

                // Street trees stand in the pavement on both sides.
                float treeLine = halfW + _Sidewalk * 0.5;
                float2 q2 = float2(across, along);
                half streetTree = StreetTree(q2, sid, treeLine, cross, halfW);
                half streetShade = StreetTree(q2 - awayFromSun * (4.0 * shadowPerMetre), sid, treeLine, cross, halfW);
                treeCrown = max(treeCrown, streetTree);
                treeShade = max(treeShade, streetShade);

                // ---- the construction site at the foot of the tower
                float2 s = abs(pw - _SiteRect.xy) - _SiteRect.zw;
                float siteEdge = max(s.x, s.y);
                half site = 1.0 - smoothstep(-aa * 0.5, aa * 0.5, siteEdge);
                half ruts = 0.82 + 0.3 * hash21(floor(pw / 1.6)) * grain;
                half3 siteCol = _SiteColor.rgb * grain * ruts;
                // Gravel haul road and a concrete pad.
                siteCol = lerp(siteCol, half3(0.6, 0.6, 0.58) * grain, step(abs(pw.x - _SiteRect.x + 15.0), 3.2));
                half hoarding = step(abs(siteEdge + 0.4), 0.35);
                siteCol = lerp(siteCol, half3(0.16, 0.3, 0.5), hoarding);
                col = lerp(col, siteCol, site);
                treeCrown *= 1.0 - site;
                treeShade *= 1.0 - site;

                // ---- traffic: one car at most can cover this pixel, in the lane the pixel lies in
                float laneIndex = clamp(floor(across / 3.5), -2.0, 1.0);
                float heading = laneIndex >= 0.0 ? 1.0 : -1.0;               // drive on the right
                float laneSeed = hash21(float2(sid, laneIndex + 7.0));
                float speed = _CarSpeed * (0.75 + 0.5 * laneSeed);
                float t = (along - heading * _Time.y * speed) / _CarSpacing + laneSeed * 13.0;
                float carId = floor(t);
                float carSeed = hash21(float2(carId, sid * 3.7 + laneIndex));
                half moving = step(carSeed, _CarDensity) * onRoad * step(halfW + 5.0, abs(cross)) * detail * (1.0 - site);
                float2 carLocal = float2(across - (laneIndex + 0.5) * 3.5, (frac(t) - 0.5) * _CarSpacing);
                float carHalfLength = 2.05 + 0.6 * frac(carSeed * 17.0);
                half carBody;
                half3 carCol = CarTop(carLocal, carHalfLength, heading, carSeed, aa, carBody);
                half carShade = RectMask(carLocal - awayFromSun * (1.3 * shadowPerMetre), float2(1.0, carHalfLength + 0.1), aa + 0.4) * moving;
                carBody *= moving;

                // ---- light
                half sun = AcroCityShadow(TEXTURE2D_ARGS(_ShadowTex, sampler_ShadowTex), _ShadowRect, i.positionWS, i.positionWS.y);
                half small = max(max(treeShade, carShade), parkedShade);
                half3 light = _AmbientSky.rgb + _SunColor.rgb * (_SunDir.y * sun * (1.0 - 0.8 * small));
                col *= light;

                half3 topLight = _AmbientSky.rgb + _SunColor.rgb * (_SunDir.y * sun);
                half3 crown = _TreeColor.rgb * (0.75 + 0.5 * hash21(floor(pw / 0.9))) * topLight;
                col = lerp(col, crown, treeCrown);
                col = lerp(col, parkedCol * topLight, parked);
                col = lerp(col, carCol * topLight, carBody);

                // Fog per pixel: the quad is kilometres wide, so fog interpolated between its corners would be wrong.
                col = MixFog(col, ComputeFogFactor(TransformWorldToHClip(i.positionWS).z));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
