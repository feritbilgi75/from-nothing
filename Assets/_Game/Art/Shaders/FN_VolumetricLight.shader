// From Nothing - shadow-aware volumetric sunlight (VolumetricLightFeature). Pass 0: half-resolution ray march from the
// camera to the scene depth (max 160 m) through the height-fog medium, sampling the main-light cascaded shadow map at
// every step (trees, terrain and buildings occlude the light), Henyey-Greenstein phase, per-pixel interleaved-gradient
// jitter. Pass 1: 9-tap depth-aware blur. Pass 2: additive composite tinted by the sun radiance.
Shader "Hidden/FromNothing/VolumetricLight"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #define _MAIN_LIGHT_SHADOWS_CASCADE 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _VLParams;      // x: intensity, y: max distance, z: steps, w: anisotropy g
        float4 _FN_SunDir, _FN_SunRadiance, _FN_HeightFog, _FN_HazeColor, _FN_Weather;

        float VLPhase(float c, float g) { float g2 = g * g; return (1 - g2) / (4 * 3.14159 * pow(max(1e-3, 1 + g2 - 2 * g * c), 1.5)); }
        float IGN(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
        ENDHLSL

        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float raw = SampleSceneDepth(uv);
                float3 wpos = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 cam = _WorldSpaceCameraPos.xyz;
                float3 ray = wpos - cam;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-3);
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 1e-6;
                #else
                    bool sky = raw >= 1.0 - 1e-6;
                #endif
                float len = sky ? _VLParams.y : min(dist, _VLParams.y);
                int steps = (int)_VLParams.z;
                float stepLen = len / steps;
                float jitter = IGN(i.positionCS.xy + _Time.y * 37.0);
                float3 L = _FN_SunDir.xyz;
                float phase = VLPhase(dot(dir, L), _VLParams.w);
                float T = 1.0, scatter = 0.0;
                float b = max(_FN_HeightFog.z, 1e-3);
                [loop] for (int s = 0; s < steps; s++)
                {
                    float3 p = cam + dir * ((s + jitter) * stepLen);
                    // Medium: thin haze everywhere + exponential ground mist (same parameters as the height fog).
                    float density = _FN_HazeColor.a * 0.6 + _FN_HeightFog.x * exp(-(p.y - _FN_HeightFog.y) * b);
                    float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
                    scatter += T * density * shadow * stepLen;
                    T *= exp(-density * stepLen);
                }
                float sunUp = saturate(_FN_SunDir.y * 6.0 + 0.2) * (1.0 - _FN_Weather.y * 0.8);
                return half4(scatter * phase * _VLParams.x * sunUp, T, 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Blur"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float d0 = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float acc = 0, wsum = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y) * _BlitTexture_TexelSize.xy * 1.5;
                    float d = LinearEyeDepth(SampleSceneDepth(uv + o), _ZBufferParams);
                    float w = exp(-abs(d - d0) / max(d0 * 0.05, 0.5));
                    acc += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + o).r * w;
                    wsum += w;
                }
                return half4(acc / max(wsum, 1e-4), 0, 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composite"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                half s = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord).r;
                return half4(_FN_SunRadiance.rgb * s, 0);
            }
            ENDHLSL
        }
    }
}
