// From Nothing - foliage cards: alpha-clipped CC0 leaf textures, wind sway, soft translucency, spherical
// (crown-shaped) normals baked into the mesh by TreeGenerator so a tree reads as one lit volume, URP PBR lighting.
Shader "FromNothing/Foliage"
{
    Properties
    {
        _BaseMap ("Leaves (RGBA, alpha = coverage)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.45
        _Smoothness ("Smoothness", Range(0,1)) = 0.25
        _Translucency ("Translucency", Range(0,2)) = 0.55
        _TranslucencyColor ("Translucency Color", Color) = (0.75, 0.9, 0.35, 1)
        _WindStrength ("Wind Strength", Range(0,6)) = 0.06
        _WindSpeed ("Wind Speed", Range(0,5)) = 1.3
        _WindScale ("Wind Phase Scale", Range(0,4)) = 1
        _Flutter ("Leaf Flutter", Range(0,0.2)) = 0.04
        _NormalUp ("Normals toward up (ground cover)", Range(0,1)) = 0
        _CoverFade ("Distance shrink end (m, 0 = off)", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _TranslucencyColor;
        half _Cutoff, _Smoothness, _Translucency, _WindStrength, _WindSpeed, _WindScale, _Flutter, _NormalUp;
        float _CoverFade;
    CBUFFER_END
    float4 _FN_GlobalWind;

    // Ground cover: instances shrink into the ground over the last quarter of their draw distance (no popping).
    float3 CoverShrink(float3 positionOS)
    {
        if (_CoverFade <= 0.0) return positionOS;
        float d = distance(UNITY_MATRIX_M._m03_m13_m23, _WorldSpaceCameraPos.xyz);
        return positionOS * saturate((_CoverFade - d) / (_CoverFade * 0.25));
    }

    // Hierarchical wind at time t: slow trunk sway (grows with height²), medium branch motion (grows with distance
    // from the trunk axis, phase varies around the crown), fast per-card leaf flutter (vertex colour.r = card phase).
    float3 FoliageWindAt(float3 positionOS, float3 positionWS, float phaseSeed, float time)
    {
        float globalMul = (_FN_GlobalWind.w > 0.0) ? _FN_GlobalWind.w : 1.0;
        float2 dir = (dot(_FN_GlobalWind.xz, _FN_GlobalWind.xz) > 0.0001) ? normalize(_FN_GlobalWind.xz) : float2(0.8, 0.6);
        float h = max(0.0, positionOS.y);
        float t = time * _WindSpeed;
        float objPhase = dot(UNITY_MATRIX_M._m03_m23, float2(0.13, 0.09)) * _WindScale;
        float sway = (sin(t + objPhase) * 0.7 + sin(t * 2.1 + objPhase * 1.3) * 0.3) * _WindStrength * globalMul * h * h * 0.02;
        positionWS.xz += dir * sway;
        float radial = length(positionOS.xz);
        float bPhase = atan2(positionOS.z, positionOS.x) * 2.0 + objPhase * 3.0;
        float branch = sin(t * 1.9 + bPhase + h * 0.3) * 0.6 + sin(t * 3.3 + bPhase * 1.7) * 0.4;
        float bAmp = radial * 0.012 * _WindStrength / max(_WindStrength, 0.02) * globalMul * saturate(h * 0.5);
        positionWS += float3(dir.x, 0.35, dir.y) * branch * bAmp;
        float fl = sin(t * 6.0 + phaseSeed * 40.0 + dot(positionWS, float3(1.7, 2.3, 1.1))) * _Flutter * globalMul;
        positionWS += float3(fl, fl * 0.6, -fl * 0.8);
        return positionWS;
    }
    float3 FoliageWind(float3 positionOS, float3 positionWS, float phaseSeed) { return FoliageWindAt(positionOS, positionWS, phaseSeed, _Time.y); }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FN_Atmosphere.hlsl"
            #include "FN_Canopy.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2; half4 color : TEXCOORD3; half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = FoliageWind(CoverShrink(v.positionOS.xyz), TransformObjectToWorld(CoverShrink(v.positionOS.xyz)), v.color.r);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);
                // colour.g = inner-crown darkening (self occlusion), colour.b = hue variation
                half3 albedo = tex.rgb * _BaseColor.rgb * lerp(0.55h, 1.0h, i.color.g);
                albedo *= lerp(half3(0.92, 1.0, 0.86), half3(1.08, 1.0, 1.05), i.color.b);
                half3 n = normalize(i.normalWS);
                n = normalize(lerp(n, half3(0, 1, 0), _NormalUp)); // ground cover shades like the ground it grows on

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogFactor;
                inputData.bakedGI = SampleSH(n) + SampleSH(-n) * 0.35 * _Translucency; // skylight through thin leaves: shaded canopy keeps colour
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = lerp(_Smoothness, 0.55, _FN_Weather.w * 0.6); // wet leaves: glossier
                s.occlusion = lerp(0.6h, 1.0h, i.color.g) * lerp(1.0h, FN_CanopySky(i.positionWS), 0.6h);
                s.alpha = 1;
                s.normalTS = half3(0, 0, 1);
                half4 c = UniversalFragmentPBR(inputData, s);

                // Simplified light transmission: thin leaves lit from behind glow softly (albedo-filtered, shadowed,
                // view-dependent forward scattering + a small diffuse transmission term). Never brighter than direct.
                Light main = GetMainLight(inputData.shadowCoord);
                half VdotL = saturate(dot(inputData.viewDirectionWS, -main.direction));
                half forward = pow(VdotL, 6.0h) * 0.8h + pow(VdotL, 2.0h) * 0.2h;
                half diffuseT = saturate(dot(-n, main.direction)) * 0.3h;
                half3 trans = albedo * _TranslucencyColor.rgb * main.color * main.shadowAttenuation * (forward + diffuseT) * _Translucency;
                c.rgb += trans * s.occlusion;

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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V SVert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 ws = FoliageWind(CoverShrink(v.positionOS.xyz), TransformObjectToWorld(CoverShrink(v.positionOS.xyz)), v.color.r);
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
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 SFrag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V DVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; float3 ws = FoliageWind(CoverShrink(v.positionOS.xyz), TransformObjectToWorld(CoverShrink(v.positionOS.xyz)), v.color.r); o.positionCS = TransformWorldToHClip(ws); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half DFrag(V i) : SV_Target {
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return i.positionCS.z; }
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
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            V NVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; float3 ws = FoliageWind(CoverShrink(v.positionOS.xyz), TransformObjectToWorld(CoverShrink(v.positionOS.xyz)), v.color.r); o.positionCS = TransformWorldToHClip(ws); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 NFrag(V i) : SV_Target {
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }

        // Motion vectors: wind deformation evaluated at the current and previous frame time; same alpha clip as the
        // other passes. Instanced decor uses the current matrix for both frames (static), GameObjects their previous M.
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ZWrite On ColorMask RG
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MVert
            #pragma fragment MFrag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct A { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 curCS : TEXCOORD1; float4 prevCS : TEXCOORD2; };
            V MVert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 os = CoverShrink(v.positionOS.xyz);
                float3 cur = FoliageWindAt(os, TransformObjectToWorld(os), v.color.r, _Time.y);
                float3 prevBase = mul(UNITY_PREV_MATRIX_M, float4(os, 1)).xyz;
                // Instanced draws have no valid previous matrix: fall back to the current one.
                if (any(abs(prevBase - TransformObjectToWorld(os)) > 50.0)) prevBase = TransformObjectToWorld(os);
                float3 prev = FoliageWindAt(os, prevBase, v.color.r, _LastTimeParameters.x);
                o.positionCS = TransformWorldToHClip(cur);
                o.curCS = mul(_NonJitteredViewProjMatrix, float4(cur, 1));
                o.prevCS = mul(_PrevViewProjMatrix, float4(prev, 1));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            float4 MFrag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return float4(CalcNdcMotionVectorFromCsPositions(i.curCS, i.prevCS), 0, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
