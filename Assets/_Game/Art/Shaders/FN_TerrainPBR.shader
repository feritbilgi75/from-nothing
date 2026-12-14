// From Nothing - PBR terrain: 8 CC0 texture layers (Poly Haven) blended per vertex (uv0/uv1 weights from
// ChunkMeshBuilder), height-aware transitions, triplanar rock on cliffs, world-space macro variation to hide tiling.
// Lighting is URP's physically based model (shadows, SSAO, fog, additional lights).
Shader "FromNothing/TerrainPBR"
{
    Properties
    {
        [Header(Grass)] _GrassAlbedo ("Albedo", 2D) = "white" {} _GrassNormal ("Normal", 2D) = "bump" {} _GrassARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Forest floor)] _ForestAlbedo ("Albedo", 2D) = "white" {} _ForestNormal ("Normal", 2D) = "bump" {} _ForestARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Dry sand)] _SandAlbedo ("Albedo", 2D) = "white" {} _SandNormal ("Normal", 2D) = "bump" {} _SandARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Wet sand)] _WetAlbedo ("Albedo", 2D) = "white" {} _WetNormal ("Normal", 2D) = "bump" {} _WetARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Rock)] _RockAlbedo ("Albedo", 2D) = "white" {} _RockNormal ("Normal", 2D) = "bump" {} _RockARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Mud)] _MudAlbedo ("Albedo", 2D) = "white" {} _MudNormal ("Normal", 2D) = "bump" {} _MudARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Snow)] _SnowAlbedo ("Albedo", 2D) = "white" {} _SnowNormal ("Normal", 2D) = "bump" {} _SnowARM ("AO Rough Metal", 2D) = "white" {}
        [Header(Sea floor)] _SeaAlbedo ("Albedo", 2D) = "white" {} _SeaNormal ("Normal", 2D) = "bump" {} _SeaARM ("AO Rough Metal", 2D) = "white" {}

        [Header(Tiling metres per repeat)]
        _Tiling0 ("Grass, Forest, Sand, Wet", Vector) = (3.5, 4, 4, 4)
        _Tiling1 ("Rock, Mud, Snow, Sea", Vector) = (9, 3, 5, 6)
        [Header(Tints)]
        _Tint0 ("Grass", Color) = (1,1,1,1)
        _Tint1 ("Forest", Color) = (1,1,1,1)
        _Tint2 ("Sand", Color) = (1,1,1,1)
        _Tint3 ("Wet sand", Color) = (1,1,1,1)
        _Tint4 ("Rock", Color) = (1,1,1,1)
        _Tint5 ("Mud", Color) = (1,1,1,1)
        _Tint6 ("Snow", Color) = (1,1,1,1)
        _Tint7 ("Sea floor", Color) = (1,1,1,1)
        _NormalStrength ("Normal Strength", Range(0,2)) = 1
        _BlendSharpness ("Height Blend Sharpness", Range(0.05,1)) = 0.3
        _MacroScale ("Macro Variation Scale (m)", Float) = 45
        _MacroStrength ("Macro Variation Strength", Range(0,0.5)) = 0.16
        _DryTint ("Dry Grass Tint", Color) = (1.08, 1.0, 0.78, 1)
        _Saturation ("Saturation", Range(0,2)) = 1.05
        _FarClipRadius ("Far terrain: hide within (m)", Float) = 0
        [NoScaleOffset] _ForestDisp ("Forest floor height (POM experiment)", 2D) = "gray" {}
        _PomScale ("POM depth (m)", Range(0, 0.1)) = 0.035
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _Tiling0, _Tiling1;
        half4 _Tint0, _Tint1, _Tint2, _Tint3, _Tint4, _Tint5, _Tint6, _Tint7;
        half _NormalStrength, _BlendSharpness, _MacroScale, _MacroStrength, _Saturation;
        half4 _DryTint;
        float _FarClipRadius;
        float _PomScale;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FN_Atmosphere.hlsl"
            #include "FN_Canopy.hlsl"
            #include "FN_GroundCover.hlsl"
            #pragma multi_compile_fragment _ FN_TERRAIN_POM

            TEXTURE2D(_GrassAlbedo); TEXTURE2D(_GrassNormal); TEXTURE2D(_GrassARM);
            TEXTURE2D(_ForestAlbedo); TEXTURE2D(_ForestNormal); TEXTURE2D(_ForestARM); TEXTURE2D(_ForestDisp);
            TEXTURE2D(_SandAlbedo); TEXTURE2D(_SandNormal); TEXTURE2D(_SandARM);
            TEXTURE2D(_WetAlbedo); TEXTURE2D(_WetNormal); TEXTURE2D(_WetARM);
            TEXTURE2D(_RockAlbedo); TEXTURE2D(_RockNormal); TEXTURE2D(_RockARM);
            TEXTURE2D(_MudAlbedo); TEXTURE2D(_MudNormal); TEXTURE2D(_MudARM);
            TEXTURE2D(_SnowAlbedo); TEXTURE2D(_SnowNormal); TEXTURE2D(_SnowARM);
            TEXTURE2D(_SeaAlbedo); TEXTURE2D(_SeaNormal); TEXTURE2D(_SeaARM);
            SAMPLER(sampler_GrassAlbedo); // shared sampler (trilinear + anisotropic from the grass texture importer)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float4 w0         : TEXCOORD0;
                float4 w1         : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 w0         : TEXCOORD2;
                float4 w1         : TEXCOORD3;
                half4  color      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.w0 = v.w0; o.w1 = v.w1; o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // --- small value noise for macro variation (world space, seamless across chunks)
            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
            }

            struct Layer { half3 albedo; half3 arm; half2 nxy; };

            Layer SampleTop(TEXTURE2D_PARAM(albedoTex, s), TEXTURE2D(normalTex), TEXTURE2D(armTex), float2 uv)
            {
                Layer l;
                l.albedo = SAMPLE_TEXTURE2D(albedoTex, s, uv).rgb;
                l.arm = SAMPLE_TEXTURE2D(armTex, s, uv).rgb;
                l.nxy = UnpackNormal(SAMPLE_TEXTURE2D(normalTex, s, uv)).xy;
                return l;
            }

            #define LAYER(name, uv) SampleTop(TEXTURE2D_ARGS(_##name##Albedo, sampler_GrassAlbedo), _##name##Normal, _##name##ARM, uv)

            half4 Frag(Varyings i) : SV_Target
            {
                float3 ws = i.positionWS;
                // Far-terrain mesh: hidden where the detailed chunks are loaded.
                if (_FarClipRadius > 0) clip(length(ws.xz - _WorldSpaceCameraPos.xz) - _FarClipRadius);
                float3 nGeo = normalize(i.normalWS);
                float2 xz = ws.xz;

                float w[8] = { i.w0.x, i.w0.y, i.w0.z, i.w0.w, i.w1.x, i.w1.y, i.w1.z, i.w1.w };
                // Break straight biome borders with world noise (soft, 6-10 m features).
                float bn = VNoise(xz / 7.0) - 0.5;
                w[0] *= 1 + bn * 0.6; w[1] *= 1 - bn * 0.6; w[2] *= 1 + bn * 0.4; w[3] *= 1 - bn * 0.4;

                Layer L[8];
                [unroll] for (int k0 = 0; k0 < 8; k0++) { int k = k0; L[k].albedo = 0.5; L[k].arm = half3(1, 0.8, 0); L[k].nxy = 0; }

                [branch] if (w[0] > 0.004)
                {
                    L[0] = LAYER(Grass, xz / _Tiling0.x);
                    // Anti-tiling: a rotated, 2.7x larger copy mixed in by world noise and with distance.
                    float2 ruv = float2(xz.x * 0.809 - xz.y * 0.588, xz.x * 0.588 + xz.y * 0.809) / (_Tiling0.x * 2.7);
                    Layer g2 = LAYER(Grass, ruv);
                    float camD = length(ws - _WorldSpaceCameraPos.xyz);
                    half m = saturate(VNoise(xz / 11.0) * 1.4 - 0.2) * 0.55 + saturate((camD - 25.0) / 80.0) * 0.35;
                    L[0].albedo = lerp(L[0].albedo, g2.albedo, m);
                    L[0].arm = lerp(L[0].arm, g2.arm, m);
                    L[0].nxy = lerp(L[0].nxy, g2.nxy, m * 0.5);
                    // Bare soil / litter where the instanced sward thins out (same field as the grass placement),
                    // so the ground reads as soil between tufts instead of a uniform green carpet.
                    half cover = FN_GrassCover(xz);
                    [branch] if (cover < 0.98)
                    {
                        Layer soil = LAYER(Forest, xz / (_Tiling0.y * 0.8));
                        half k = (1.0 - cover) * 0.8;
                        L[0].albedo = lerp(L[0].albedo, soil.albedo * half3(1.05, 0.98, 0.9), k);
                        L[0].arm = lerp(L[0].arm, soil.arm, k);
                        L[0].nxy = lerp(L[0].nxy, soil.nxy, k);
                    }
                }
                [branch] if (w[1] > 0.004)
                {
                    float2 fuv = xz / _Tiling0.y;
                    #if defined(FN_TERRAIN_POM)
                    // Parallax occlusion mapping experiment (forest floor only, < 12 m): march the height map along the
                    // view direction in the top projection (tangent = +X, bitangent = +Z). Visual depth only.
                    float pomDist = length(ws - _WorldSpaceCameraPos.xyz);
                    [branch] if (pomDist < 12.0)
                    {
                        float3 Vw = normalize(_WorldSpaceCameraPos.xyz - ws);
                        float2 dirUV = -Vw.xz / max(Vw.y, 0.25) * (_PomScale / _Tiling0.y) * saturate(1.0 - pomDist / 12.0);
                        const int PSTEPS = 12;
                        float layer = 1.0 / PSTEPS, depth = 0.0;
                        float2 cur = fuv;
                        float hgt = 1.0 - SAMPLE_TEXTURE2D_LOD(_ForestDisp, sampler_GrassAlbedo, cur, 0).r;
                        [loop] for (int pi = 0; pi < PSTEPS && depth < hgt; pi++)
                        {
                            cur += dirUV * layer; depth += layer;
                            hgt = 1.0 - SAMPLE_TEXTURE2D_LOD(_ForestDisp, sampler_GrassAlbedo, cur, 0).r;
                        }
                        fuv = cur;
                    }
                    #endif
                    L[1] = LAYER(Forest, fuv);
                }
                [branch] if (w[2] > 0.004) L[2] = LAYER(Sand, xz / _Tiling0.z);
                [branch] if (w[3] > 0.004) L[3] = LAYER(Wet, xz / _Tiling0.w);
                [branch] if (w[5] > 0.004) L[5] = LAYER(Mud, xz / _Tiling1.y);
                [branch] if (w[6] > 0.004) L[6] = LAYER(Snow, xz / _Tiling1.z);
                [branch] if (w[7] > 0.004) L[7] = LAYER(Sea, xz / _Tiling1.w);

                // Rock: triplanar so cliffs are not stretched.
                half3 rockNormalWS = nGeo;
                [branch] if (w[4] > 0.004)
                {
                    float3 bw = pow(abs(nGeo), 4); bw /= (bw.x + bw.y + bw.z);
                    float3 p = ws / _Tiling1.x;
                    Layer lx = LAYER(Rock, p.zy), ly = LAYER(Rock, p.xz), lz = LAYER(Rock, p.xy);
                    L[4].albedo = lx.albedo * bw.x + ly.albedo * bw.y + lz.albedo * bw.z;
                    L[4].arm = lx.arm * bw.x + ly.arm * bw.y + lz.arm * bw.z;
                    // UDN triplanar normal blend
                    half3 tx = half3(lx.nxy, 0), ty = half3(ly.nxy, 0), tz = half3(lz.nxy, 0);
                    half3 nx = half3(0, tx.y, tx.x) * sign(nGeo.x);
                    half3 ny = half3(ty.x, 0, ty.y) * sign(nGeo.y);
                    half3 nz = half3(tz.x, tz.y, 0) * sign(nGeo.z);
                    rockNormalWS = normalize(nGeo + (nx * bw.x + ny * bw.y + nz * bw.z) * _NormalStrength);
                    L[4].nxy = 0;
                    // Geology: tilted sedimentary banding + large-scale hue provinces so mountain faces are not
                    // one flat grey (world space, no visible repetition across ranges).
                    float strata = ws.y / 6.5 + (VNoise(xz / 90.0) - 0.5) * 6.0 + dot(xz, float2(0.004, -0.003));
                    half band = 0.5 + 0.5 * sin(strata * 6.2831) * (0.6 + 0.4 * VNoise(xz / 23.0));
                    half prov = VNoise(xz / 260.0 + 13.1);
                    half3 geoTint = lerp(half3(1.06, 0.98, 0.88), half3(0.9, 0.95, 1.02), prov);
                    L[4].albedo *= geoTint * lerp(0.82h, 1.12h, band);
                }

                // Height-aware blend: AO (≈ cavity/height) lets grains, stones and grass tufts poke through.
                half hmax = 0;
                half hw[8];
                [unroll] for (int k1 = 0; k1 < 8; k1++) { int k = k1; hw[k] = w[k] > 0.004 ? w[k] + L[k].arm.r * 0.5 * saturate(w[k] * 4) : 0; hmax = max(hmax, hw[k]); }
                half sum = 0;
                [unroll] for (int k2 = 0; k2 < 8; k2++) { int k = k2; hw[k] = max(hw[k] - (hmax - _BlendSharpness), 0); sum += hw[k]; }
                sum = max(sum, 1e-4);

                half4 tints[8] = { _Tint0, _Tint1, _Tint2, _Tint3, _Tint4, _Tint5, _Tint6, _Tint7 };
                half3 albedo = 0, arm = 0; half2 nxy = 0;
                [unroll] for (int k3 = 0; k3 < 8; k3++)
                {
                    half f = hw[k3] / sum;
                    albedo += L[k3].albedo * tints[k3].rgb * f;
                    arm += L[k3].arm * f;
                    nxy += L[k3].nxy * f;
                }
                half rockF = hw[4] / sum;

                // Dry meadows lean warmer; macro value noise hides texture repetition at distance.
                half moisture = i.color.a;
                albedo *= i.color.rgb; // far terrain: canopy tint where woodland is (1 on detailed chunks)
                albedo *= lerp(half3(1, 1, 1), _DryTint.rgb, saturate((0.55 - moisture) * 2.0) * (hw[0] / sum));
                half macro = VNoise(xz / _MacroScale) * 0.65 + VNoise(xz / (_MacroScale * 0.31)) * 0.35;
                albedo *= 1 + (macro - 0.5) * 2 * _MacroStrength;
                // Macro hue variation on vegetated ground: lusher green patches vs. drier straw patches.
                half hueN = VNoise(xz / (_MacroScale * 1.7) + 31.7);
                half veg = (hw[0] + hw[1]) / sum;
                albedo *= lerp(half3(1, 1, 1), lerp(half3(0.90, 1.03, 0.88), half3(1.07, 0.99, 0.86), hueN), veg);
                // Weather wetness (rain): porous ground darkens and gets glossier; rock less so.
                half wet = _FN_Weather.w * (1 - rockF * 0.5) * saturate(nGeo.y * 1.5);
                albedo *= lerp(1.0h, 0.62h, wet);
                arm.g = lerp(arm.g, arm.g * 0.45h, wet);
                // Puddles: during/after rain, flat soft ground collects water in low-frequency patches (cosmetic:
                // geometry and gameplay unchanged). Dark, mirror-smooth, normal detail flattened.
                half puddle = _FN_Weather.w * smoothstep(0.985, 0.998, nGeo.y) * (1 - rockF)
                            * smoothstep(0.62, 0.72, VNoise(xz / 5.5 + 3.3) * 0.75 + VNoise(xz / 1.7) * 0.25);
                albedo = lerp(albedo, albedo * 0.35h + half3(0.01, 0.012, 0.012), puddle);
                arm.g = lerp(arm.g, 0.04h, puddle);
                nxy *= 1 - puddle;
                half lum = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = max(0, lerp(lum.xxx, albedo, _Saturation));

                // Planar layers: tangent = +X, bitangent = +Z on the top projection.
                // Close-range detail normal (MF4): a second, ~4x finer sample of the soil normal map, rotated to avoid
                // alignment with the base layer, faded out by 18 m (no cost-free shimmer at distance).
                float camDist = length(ws - _WorldSpaceCameraPos.xyz);
                half detailFade = saturate(1.0 - camDist / 18.0) * (1.0 - rockF);
                [branch] if (detailFade > 0.01)
                {
                    float2 duv = float2(xz.x * 0.866 + xz.y * 0.5, -xz.x * 0.5 + xz.y * 0.866) / 0.95;
                    half3 dn = UnpackNormal(SAMPLE_TEXTURE2D(_ForestNormal, sampler_GrassAlbedo, duv));
                    nxy += dn.xy * 0.45 * detailFade;
                }
                half3 nTop = normalize(nGeo + half3(nxy.x, 0, nxy.y) * _NormalStrength);
                half3 n = normalize(lerp(nTop, rockNormalWS, rockF));

                InputData inputData = (InputData)0;
                inputData.positionWS = ws;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(ws);
                inputData.shadowCoord = TransformWorldToShadowCoord(ws);
                inputData.fogCoord = i.fogFactor;
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                // Micro-shadowing: cavities (AO map) also occlude direct light a little, so soil, pebbles and grass
                // roots keep their depth under the sun (UniversalFragmentPBR applies occlusion to indirect only).
                s.albedo = albedo * lerp(1.0h, arm.r, 0.35h);
                s.metallic = 0;
                s.specular = 0;
                s.smoothness = saturate(1 - arm.g);
                s.occlusion = arm.r * FN_CanopySky(i.positionWS);
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);

                half4 color = UniversalFragmentPBR(inputData, s);
                color.rgb = FN_ApplyAtmosphere(color.rgb, ws);
                return half4(color.rgb, 1);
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };
            V ShadowVert(A v)
            {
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
            half4 ShadowFrag(V i) : SV_Target { return 0; }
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
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V DVert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V NVert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 NFrag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
