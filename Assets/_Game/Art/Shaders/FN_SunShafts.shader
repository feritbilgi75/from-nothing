// From Nothing - screen-space sun shafts (SunShaftsFeature, Render Graph). Pass 0: depth-tested sky mask near the sun
// (quarter res). Pass 1: radial blur toward the sun. Pass 2: additive composite tinted by the sun radiance.
Shader "Hidden/FromNothing/SunShafts"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _SunScreen;   // xy: sun viewport position, z: aspect
        float4 _ShaftParams; // x: intensity, y: length, z: decay
        float4 _FN_SunRadiance;
        ENDHLSL

        Pass
        {
            Name "Mask"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    float sky = raw <= 1e-6 ? 1.0 : 0.0;
                #else
                    float sky = raw >= 1.0 - 1e-6 ? 1.0 : 0.0;
                #endif
                float2 d = (uv - _SunScreen.xy) * float2(_SunScreen.z, 1.0);
                float near = saturate(1.0 - length(d) / 0.55);
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
                // Only bright sky contributes (clouds in front of the sun darken it, so shafts break around them).
                return half4(sky * near * near * saturate(lum - 0.6).xxx, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "RadialBlur"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                const int N = 28;
                float2 uv = i.texcoord;
                float2 delta = (uv - _SunScreen.xy) * _ShaftParams.y / N;
                half3 acc = 0;
                half w = 1, wsum = 0;
                [unroll] for (int k = 0; k < N; k++)
                {
                    acc += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb * w;
                    wsum += w;
                    w *= _ShaftParams.z;
                    uv -= delta;
                }
                return half4(acc / wsum, 1);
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
                half3 s = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord).rgb;
                half3 tint = _FN_SunRadiance.rgb / max(1e-3, max(_FN_SunRadiance.r, max(_FN_SunRadiance.g, _FN_SunRadiance.b)));
                return half4(s * tint * _ShaftParams.x * 2.0, 0);
            }
            ENDHLSL
        }
    }
}
