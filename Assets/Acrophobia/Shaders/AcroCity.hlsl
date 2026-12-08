// Outlastaphobia - helpers shared by the sky, building and street shaders of the Acrophobia level.
#ifndef OUTLASTAPHOBIA_ACRO_CITY_INCLUDED
#define OUTLASTAPHOBIA_ACRO_CITY_INCLUDED

// Where a direction lands on the panoramic sky photo. 'rotation' turns the photo round the vertical
// axis (in turns, 0..1) so its sun lines up with the level's sun.
float2 AcroSkyUV(float3 dir, float rotation)
{
    float u = atan2(dir.x, dir.z) * 0.15915494 + 0.5 + rotation;
    float v = asin(clamp(dir.y, -1.0, 1.0)) * 0.31830989 + 0.5;
    return float2(u, v);
}

// Baked city shadows. The shadow texture stores, for every spot in the city, the height above the
// street below which that spot lies in a building's shadow. One sample therefore shades streets,
// roofs and walls alike. 'rect' = (min x, min z, 1 / size x, 1 / size z) of the baked area.
// Returns 1 in sunlight and 0 in shadow.
half AcroCityShadow(TEXTURE2D_PARAM(tex, smp), float4 rect, float3 positionWS, float groundY)
{
    float2 uv = (positionWS.xz - rect.xy) * rect.zw;
    float shadowTop = SAMPLE_TEXTURE2D_LOD(tex, smp, uv, 0).r;
    return saturate((positionWS.y - groundY - shadowTop) * 1.25 + 1.0);
}

#endif
