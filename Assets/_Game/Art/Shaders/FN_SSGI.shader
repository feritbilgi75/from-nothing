// From Nothing - screen-space diffuse GI proof of concept (ScreenEffectsFeature). Not physically complete GI.
// Pass 0 downsample colour, 1 gather (6 cosine-distributed rays x 10 screen-space steps over <= 3 m, hits pick up the
// lit scene colour), 2 depth-aware blur, 3 composite (indirect x albedo estimate), 4 copy.
Shader "Hidden/FromNothing/SSGI"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
        float4 _GIParams; // x intensity, y radius (m)
        TEXTURE2D_X(_GITex);
        float IGN(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
        ENDHLSL

        Pass
        {
            Name "Downsample"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord); }
            ENDHLSL
        }

        Pass
        {
            Name "Gather"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (raw <= 1e-6) return 0;
                #else
                    if (raw >= 1.0 - 1e-6) return 0;
                #endif
                float3 P = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 N = normalize(SampleSceneNormals(uv));
                float3 T = normalize(abs(N.y) < 0.99 ? cross(N, float3(0, 1, 0)) : cross(N, float3(1, 0, 0)));
                float3 B = cross(N, T);
                float noise = IGN(i.positionCS.xy);
                float3 acc = 0; float hits = 0;
                const int RAYS = 6, STEPS = 10;
                [loop] for (int r = 0; r < RAYS; r++)
                {
                    float a = (r + noise) / RAYS * 6.2831853;
                    float u = frac(noise * 7.13 + r * 0.618);
                    float sinT = sqrt(u), cosT = sqrt(1 - u);                 // cosine-weighted
                    float3 dir = normalize(T * cos(a) * sinT + B * sin(a) * sinT + N * cosT);
                    [loop] for (int s = 1; s <= STEPS; s++)
                    {
                        float t = _GIParams.y * (s / (float)STEPS) * (s / (float)STEPS);
                        float3 q = P + dir * t + N * 0.05;
                        float4 cs = mul(UNITY_MATRIX_VP, float4(q, 1));
                        float2 suv = cs.xy / cs.w * 0.5 + 0.5;
                        #if UNITY_UV_STARTS_AT_TOP
                            suv.y = 1 - suv.y;
                        #endif
                        if (any(suv < 0) || any(suv > 1)) break;
                        float sceneEye = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, suv, 0).r, _ZBufferParams);
                        float rayEye = cs.w;
                        if (rayEye > sceneEye + 0.02 && rayEye < sceneEye + 0.6)
                        {
                            acc += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, suv, 0).rgb;
                            hits += 1;
                            break;
                        }
                    }
                }
                return half4(acc / RAYS, hits / RAYS);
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
                float3 n0 = SampleSceneNormals(uv);
                half4 acc = 0; float wsum = 0;
                [unroll] for (int y = -2; y <= 2; y++)
                [unroll] for (int x = -2; x <= 2; x++)
                {
                    float2 o = float2(x, y) * _BlitTexture_TexelSize.xy * 1.5;
                    float d = LinearEyeDepth(SampleSceneDepth(uv + o), _ZBufferParams);
                    float w = exp(-abs(d - d0) / max(d0 * 0.04, 0.3)) * saturate(dot(SampleSceneNormals(uv + o), n0) * 2 - 1);
                    acc += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + o) * w;
                    wsum += w;
                }
                return acc / max(wsum, 1e-4);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composite"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord).rgb;
                half4 gi = SAMPLE_TEXTURE2D_X(_GITex, sampler_LinearClamp, i.texcoord);
                // Albedo estimate from the lit colour's chromaticity (no G-buffer in forward): keeps colour bleeding
                // tinted by the receiving surface without re-adding its own brightness.
                half lum = max(dot(c, half3(0.2126, 0.7152, 0.0722)), 1e-3);
                half3 albedo = saturate(c / lum * 0.35);
                return half4(c + gi.rgb * albedo * _GIParams.x, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Copy"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord); }
            ENDHLSL
        }
    }
}
