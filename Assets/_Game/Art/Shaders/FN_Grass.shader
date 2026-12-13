// From Nothing - instanced grass blades (opaque geometry, no alpha: no overdraw, no alpha aliasing, TAA-friendly).
// Patch meshes are built by GroundCoverMeshes.cs: vertex colour r = height along the blade (0 root .. 1 tip),
// g = per-blade random, b = dryness bias, a = stiffness. Per-instance variation comes from the instance origin.
// Lighting: URP main light + shadows, SH ambient, SSAO, view-dependent transmission; normals bend toward the
// ground normal so a lawn shades like a surface rather than as thousands of thin cards.
Shader "FromNothing/Grass"
{
    Properties
    {
        _RootColor ("Root colour", Color) = (0.11, 0.14, 0.045, 1)
        _TipColor ("Tip colour (lush)", Color) = (0.36, 0.45, 0.14, 1)
        _DryColor ("Tip colour (dry)", Color) = (0.56, 0.49, 0.25, 1)
        _Dryness ("Global dryness", Range(0, 1)) = 0.25
        _Translucency ("Translucency", Range(0, 2)) = 0.6
        _WindBend ("Wind bend (m at tip per m height)", Range(0, 1)) = 0.25
        _NormalUp ("Normal toward up", Range(0, 1)) = 0.75
        _CoverFade ("Distance shrink end (m, 0 = off)", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.18
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _RootColor, _TipColor, _DryColor;
        half _Dryness, _Translucency, _WindBend, _NormalUp, _Smoothness;
        float _CoverFade;
    CBUFFER_END
    float4 _FN_GlobalWind;

    float GHash(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
    float GNoise(float2 p)
    {
        float2 i = floor(p), f = frac(p); float2 u = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(GHash(i), GHash(i + float2(1, 0)), u.x), lerp(GHash(i + float2(0, 1)), GHash(i + float2(1, 1)), u.x), u.y);
    }

    // World position of a blade vertex: distance shrink, wind bend (gusts travel across the field), sway.
    float3 GrassWorld(float3 posOS, half4 col, out float3 origin)
    {
        origin = UNITY_MATRIX_M._m03_m13_m23;
        float d = distance(origin, _WorldSpaceCameraPos.xyz);
        if (_CoverFade > 0.0) posOS *= saturate((_CoverFade - d) / (_CoverFade * 0.3));
        float3 ws = TransformObjectToWorld(posOS);
        float h = col.r;
        float2 dir = dot(_FN_GlobalWind.xz, _FN_GlobalWind.xz) > 1e-4 ? normalize(_FN_GlobalWind.xz) : float2(0.8, 0.6);
        float strength = _FN_GlobalWind.w > 0 ? _FN_GlobalWind.w : 1.0;
        float gust = GNoise(ws.xz * 0.06 - dir * _Time.y * 1.6);
        float sway = sin(_Time.y * (2.2 + col.g) + dot(ws.xz, float2(0.9, 1.3)) + col.g * 6.28) * 0.35;
        float bend = (gust * 0.9 + 0.15 + sway * 0.4) * strength * _WindBend * (1.2 - col.a * 0.6);
        float tipH = ws.y - origin.y;
        float2 off = dir * bend * h * h * max(tipH, 0.0) * 2.0;
        ws.xz += off;
        ws.y -= dot(off, off) * 0.5 / max(tipH + 0.05, 0.05); // keep blade length roughly constant
        return ws;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FN_Atmosphere.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2; half3 tint : TEXCOORD3;
            };

            V Vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 origin;
                float3 ws = GrassWorld(v.positionOS.xyz, v.color, origin);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                // Per-instance + per-blade colour: lush/dry patches (world noise), blade-to-blade variation.
                float patch = GNoise(origin.xz / 31.0 + 7.7) * 0.6 + GNoise(origin.xz / 9.0 + 2.3) * 0.4;
                float dry = saturate(_Dryness + (patch - 0.5) * 0.9 + (v.color.b - 0.5) * 0.5 + (v.color.g - 0.5) * 0.25);
                half3 tip = lerp(_TipColor.rgb, _DryColor.rgb, dry);
                tip *= 0.85 + 0.3 * v.color.g;
                o.tint = tip;
                return o;
            }

            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half h = i.color.r;
                half3 albedo = lerp(_RootColor.rgb, i.tint, smoothstep(-0.2, 0.7, h));
                // Blade normals are horizontal-ish; without flipping per face, bend them toward the ground normal so
                // both faces light like the lawn surface they form (no black back faces).
                half3 n = normalize(i.normalWS);
                n = normalize(lerp(n, half3(0, 1, 0), _NormalUp));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light main = GetMainLight(shadowCoord);
                float2 ssuv = GetNormalizedScreenSpaceUV(i.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(ssuv);
                half selfShadow = lerp(0.62h, 1.0h, h);                       // blades shade each other near the root
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half ndl = saturate(dot(n, main.direction));
                half3 direct = main.color * main.shadowAttenuation * ndl * ao.directAmbientOcclusion;
                half3 ambient = SampleSH(n) * ao.indirectAmbientOcclusion;
                half back = pow(saturate(dot(V, -main.direction)), 4.0h) * 0.8h + saturate(dot(-n, main.direction)) * 0.25h;
                half3 trans = main.color * main.shadowAttenuation * back * _Translucency * h;
                half3 H = normalize(main.direction + V);
                half spec = pow(saturate(dot(n, H)), 24.0h) * _Smoothness * 0.25h;
                half3 color = albedo * (direct + ambient + trans) * selfShadow + main.color * main.shadowAttenuation * spec * h;
                color = FN_ApplyAtmosphere(color, i.positionWS);
                return half4(color, 1);
            }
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
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V DVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; float3 org; o.positionCS = TransformWorldToHClip(GrassWorld(v.positionOS.xyz, v.color, org)); return o; }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            V NVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; float3 org; o.positionCS = TransformWorldToHClip(GrassWorld(v.positionOS.xyz, v.color, org)); o.n = normalize(lerp(TransformObjectToWorldNormal(v.normalOS), float3(0, 1, 0), 0.7)); return o; }
            half4 NFrag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
