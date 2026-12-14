// From Nothing - natural rock: triplanar CC0 rock texture, moss on upward faces, optional mineral veins
// (ore deposits read apart by colour, sheen and pattern). URP PBR lighting.
Shader "FromNothing/Rock"
{
    Properties
    {
        _RockAlbedo ("Rock Albedo", 2D) = "white" {}
        _RockNormal ("Rock Normal", 2D) = "bump" {}
        _RockARM ("Rock AO/Rough/Metal", 2D) = "white" {}
        _RockTint ("Rock Tint", Color) = (1,1,1,1)
        _RockScale ("Rock Texture Size (m)", Float) = 2.5
        _MossAlbedo ("Moss Albedo", 2D) = "white" {}
        _MossTint ("Moss Tint", Color) = (0.85, 0.95, 0.75, 1)
        _MossAmount ("Moss Amount", Range(0,1)) = 0
        _OreColor ("Vein Color", Color) = (0.25, 0.68, 0.55, 1)
        _OreColor2 ("Vein Color 2", Color) = (0.12, 0.4, 0.3, 1)
        _OreAmount ("Vein Amount", Range(0,1)) = 0
        _OreScale ("Vein Scale", Float) = 1.6
        _OreSmoothness ("Vein Smoothness", Range(0,1)) = 0.6
        _OreMetallic ("Vein Metallic", Range(0,1)) = 0.2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _RockTint, _MossTint, _OreColor, _OreColor2;
        float _RockScale, _MossAmount, _OreAmount, _OreScale, _OreSmoothness, _OreMetallic;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FN_Atmosphere.hlsl"

            TEXTURE2D(_RockAlbedo); SAMPLER(sampler_RockAlbedo);
            TEXTURE2D(_RockNormal); TEXTURE2D(_RockARM); TEXTURE2D(_MossAlbedo);

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionOS : TEXCOORD2; half fog : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V Vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash31(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash31(i), Hash31(i + float3(1,0,0)), f.x), lerp(Hash31(i + float3(0,1,0)), Hash31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash31(i + float3(0,0,1)), Hash31(i + float3(1,0,1)), f.x), lerp(Hash31(i + float3(0,1,1)), Hash31(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 nGeo = normalize(i.normalWS);
                float3 bw = pow(abs(nGeo), 4); bw /= (bw.x + bw.y + bw.z);
                float3 p = i.positionWS / _RockScale;
                half3 albedo = SAMPLE_TEXTURE2D(_RockAlbedo, sampler_RockAlbedo, p.zy).rgb * bw.x + SAMPLE_TEXTURE2D(_RockAlbedo, sampler_RockAlbedo, p.xz).rgb * bw.y + SAMPLE_TEXTURE2D(_RockAlbedo, sampler_RockAlbedo, p.xy).rgb * bw.z;
                half3 arm = SAMPLE_TEXTURE2D(_RockARM, sampler_RockAlbedo, p.zy).rgb * bw.x + SAMPLE_TEXTURE2D(_RockARM, sampler_RockAlbedo, p.xz).rgb * bw.y + SAMPLE_TEXTURE2D(_RockARM, sampler_RockAlbedo, p.xy).rgb * bw.z;
                half2 tx = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockAlbedo, p.zy)).xy;
                half2 ty = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockAlbedo, p.xz)).xy;
                half2 tz = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockAlbedo, p.xy)).xy;
                half3 n = normalize(nGeo + (half3(0, tx.y, tx.x) * sign(nGeo.x) * bw.x + half3(ty.x, 0, ty.y) * sign(nGeo.y) * bw.y + half3(tz.x, tz.y, 0) * sign(nGeo.z) * bw.z));
                albedo *= _RockTint.rgb;
                half smooth = 1 - arm.g, metal = 0;

                // Mineral veins (object space so they stay put on the deposit): ridged noise bands + speckles.
                if (_OreAmount > 0.001)
                {
                    float3 q = i.positionOS * _OreScale;
                    float band = 1 - abs(Noise3(q) * 2 - 1);
                    band = pow(saturate(band), 6);
                    float speck = step(0.82, Noise3(q * 6.3));
                    float vein = saturate(band * 1.6 + speck * 0.8) * _OreAmount * 1.4;
                    vein = saturate(vein) * (0.65 + 0.35 * arm.r);
                    half3 oc = lerp(_OreColor2.rgb, _OreColor.rgb, Noise3(q * 3.1));
                    albedo = lerp(albedo, oc, vein);
                    smooth = lerp(smooth, _OreSmoothness, vein);
                    metal = lerp(0, _OreMetallic, vein);
                }

                // Moss on upward-facing surfaces, breaking up with noise.
                if (_MossAmount > 0.001)
                {
                    half up = saturate((nGeo.y - 0.25) * 2.2);
                    half mn = Noise3(i.positionWS * 1.7) * 0.6 + Noise3(i.positionWS * 5.0) * 0.4;
                    half moss = saturate((up * _MossAmount * 1.6 - (1 - mn) * 0.7) * 3);
                    half3 mc = SAMPLE_TEXTURE2D(_MossAlbedo, sampler_RockAlbedo, i.positionWS.xz / 1.6).rgb * _MossTint.rgb;
                    albedo = lerp(albedo, mc, moss);
                    smooth = lerp(smooth, 0.12, moss);
                }

                InputData d = (InputData)0;
                d.positionWS = i.positionWS; d.positionCS = i.positionCS; d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fog; d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                half wetR = _FN_Weather.w * saturate(n.y * 1.5 + 0.3); albedo *= lerp(1.0h, 0.7h, wetR); smooth = lerp(smooth, max(smooth, 0.6), wetR);
                s.albedo = albedo; s.metallic = metal; s.smoothness = saturate(smooth); s.occlusion = arm.r; s.alpha = 1; s.normalTS = half3(0,0,1);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = FN_ApplyAtmosphere(c.rgb, i.positionWS);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SVert
            #pragma fragment SFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V SVert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - ws);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 SFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V DVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half DFrag(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NVert
            #pragma fragment NFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            V NVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 NFrag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
