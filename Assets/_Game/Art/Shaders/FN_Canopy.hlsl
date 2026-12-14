#ifndef FN_CANOPY_INCLUDED
#define FN_CANOPY_INCLUDED
// Canopy sky-visibility (Fundamental Realism experiment): a world-space map of woodland canopy cover built from tree
// placements. Below the canopy the sky is largely hidden, so indirect (ambient + reflected sky) light is reduced while
// direct sunlight keeps its shadow-mapped gaps. Inert unless _FN_CanopyParams.w > 0.
TEXTURE2D(_FN_CanopyMap); SAMPLER(sampler_FN_CanopyMap);
float4 _FN_CanopyParams; // xy = map origin (world xz), z = 1 / map size (m), w = strength (0 = off)
float4 _FN_CanopyHeight; // x = crown base height above ground used for the fade, y = fade length

half FN_CanopySky(float3 positionWS)
{
    if (_FN_CanopyParams.w <= 0.0) return 1.0h;
    float2 uv = (positionWS.xz - _FN_CanopyParams.xy) * _FN_CanopyParams.z;
    if (any(uv < 0.0) || any(uv > 1.0)) return 1.0h;
    float4 m = SAMPLE_TEXTURE2D_LOD(_FN_CanopyMap, sampler_FN_CanopyMap, uv, 0);
    // r = canopy cover, g = ground height (normalised by params in b/a): points high inside/above the crowns see the sky
    float above = saturate((positionWS.y - (m.g * 256.0 - 64.0) - _FN_CanopyHeight.x) / max(_FN_CanopyHeight.y, 0.01));
    return (half)(1.0 - m.r * _FN_CanopyParams.w * (1.0 - above));
}
#endif
