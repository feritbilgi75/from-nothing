#ifndef FN_STYLIZED_COMMON_INCLUDED
#define FN_STYLIZED_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _VertexColorStrength;
    half _WrapLighting;
    half _ShadowStrength;
    half _AmbientStrength;
    half4 _ShadowTint;
    half _WindStrength;
    half _WindSpeed;
    half _WindScale;
    half _HighlightAmount;
    half4 _HighlightColor;
CBUFFER_END

// Global wind direction/strength set by the environment controller (xz = direction, w = global multiplier).
float4 _FN_GlobalWind;

// Gentle foliage sway. Displacement grows with object-space height so trunks / bases stay planted.
float3 FN_ApplyWind(float3 positionOS, float3 positionWS)
{
    if (_WindStrength <= 0.0001) return positionWS;
    float globalMul = (_FN_GlobalWind.w > 0.0) ? _FN_GlobalWind.w : 1.0;
    float2 dir = (dot(_FN_GlobalWind.xz, _FN_GlobalWind.xz) > 0.0001) ? normalize(_FN_GlobalWind.xz) : float2(0.8, 0.6);
    float height = max(0.0, positionOS.y);
    float phase = dot(positionWS.xz, float2(0.17, 0.11)) * _WindScale;
    float t = _Time.y * _WindSpeed;
    float sway = sin(t + phase) * 0.6 + sin(t * 2.3 + phase * 1.7) * 0.25;
    float flutter = sin(t * 7.0 + dot(positionWS, float3(3.1, 2.3, 4.7))) * 0.08;
    float amount = _WindStrength * globalMul * height * height * 0.04;
    positionWS.xz += dir * (sway * amount) + flutter * amount;
    positionWS.y += flutter * amount * 0.5;
    return positionWS;
}

#endif
