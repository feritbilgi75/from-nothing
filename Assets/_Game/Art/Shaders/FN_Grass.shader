// From Nothing - Grass 4.0: instanced, opaque, narrow curved blades (GroundCoverMeshes.cs).
// Vertex data: colour r = height along blade (0 root .. 1 tip), g = blade random, b = dryness bias, a = stiffness;
// uv.x = across the blade (0..1), uv.y = along; tangent.xyz = blade side vector (for the rounded cross-section normal).
// Shading: rounded blade normal (midrib), longitudinal veins and edge darkening, biome/moisture-driven colour palette
// (dark green, muted green, yellow-green, olive, dry straw, brown), root occlusion, transmission, controlled sheen.
// Motion vectors: the wind is evaluated at this and the previous frame's time so TAA sees the real blade motion.
Shader "FromNothing/Grass"
{
    Properties
    {
        _RootColor ("Root colour", Color) = (0.09, 0.11, 0.04, 1)
        _DarkGreen ("Dark green", Color) = (0.11, 0.17, 0.05, 1)
        _MutedGreen ("Muted green", Color) = (0.20, 0.27, 0.09, 1)
        _YellowGreen ("Yellow green", Color) = (0.31, 0.34, 0.11, 1)
        _DryColor ("Dry straw", Color) = (0.44, 0.37, 0.18, 1)
        _BrownColor ("Dead brown", Color) = (0.27, 0.20, 0.11, 1)
        _Dryness ("Global dryness", Range(0, 1)) = 0.2
        _TileMoist ("Tile moisture (per draw)", Range(0, 1)) = 0.5
        _Translucency ("Translucency", Range(0, 2)) = 0.55
        _WindBend ("Wind bend", Range(0, 1)) = 0.25
        _NormalUp ("Normal toward up", Range(0, 1)) = 0.45
        _Roundness ("Blade roundness", Range(0, 1)) = 0.65
        _CoverFade ("Distance shrink end (m, 0 = off)", Float) = 0
        _Sheen ("Sheen", Range(0, 1)) = 0.12
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _RootColor, _DarkGreen, _MutedGreen, _YellowGreen, _DryColor, _BrownColor;
        half _Dryness, _TileMoist, _Translucency, _WindBend, _NormalUp, _Roundness, _Sheen;
        float _CoverFade;
    CBUFFER_END
    float4 _FN_GlobalWind;
    TEXTURE2D(_FN_MoistureMap); SAMPLER(sampler_FN_MoistureMap);
    float4 _FN_MoistureParams; // x: 1/(texel*size), y: half-texel offset, z: 1 when the map is valid

    // Biome-weighted soil moisture from the world map (WorldStreamer far-terrain pass); 0.5 before it exists.
    float GrassMoisture(float3 origin)
    {
        if (_FN_MoistureParams.z < 0.5) return _TileMoist;
        float2 uv = origin.xz * _FN_MoistureParams.x + _FN_MoistureParams.y;
        return SAMPLE_TEXTURE2D_LOD(_FN_MoistureMap, sampler_FN_MoistureMap, uv, 0).r;
    }

    float GHash(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
    float GNoise(float2 p)
    {
        float2 i = floor(p), f = frac(p); float2 u = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(GHash(i), GHash(i + float2(1, 0)), u.x), lerp(GHash(i + float2(0, 1)), GHash(i + float2(1, 1)), u.x), u.y);
    }

    float3 GrassOrigin() { return UNITY_MATRIX_M._m03_m13_m23; }

    // Blade vertex in world space at time t (distance shrink, gust field travelling with the wind, per-blade sway).
    float3 GrassWorldAt(float3 posOS, half4 col, float t)
    {
        float3 origin = GrassOrigin();
        float d = distance(origin, _WorldSpaceCameraPos.xyz);
        if (_CoverFade > 0.0) posOS *= saturate((_CoverFade - d) / (_CoverFade * 0.3));
        float3 ws = TransformObjectToWorld(posOS);
        float h = col.r;
        float2 dir = dot(_FN_GlobalWind.xz, _FN_GlobalWind.xz) > 1e-4 ? normalize(_FN_GlobalWind.xz) : float2(0.8, 0.6);
        float strength = _FN_GlobalWind.w > 0 ? _FN_GlobalWind.w : 1.0;
        float gust = GNoise(ws.xz * 0.06 - dir * t * 1.6);
        float sway = sin(t * (2.2 + col.g) + dot(ws.xz, float2(0.9, 1.3)) + col.g * 6.28) * 0.35;
        float bend = (gust * 0.9 + 0.15 + sway * 0.4) * strength * _WindBend * (1.2 - col.a * 0.6);
        float tipH = max(ws.y - origin.y, 0.0);
        float2 perp = float2(-dir.y, dir.x);
        float2 off = (dir + perp * sway * 0.3) * bend * h * h * tipH * 2.0;
        ws.xz += off;
        ws.y -= dot(off, off) * 0.5 / max(tipH + 0.05, 0.05);
        return ws;
    }
    float3 GrassWorld(float3 posOS, half4 col) { return GrassWorldAt(posOS, col, _Time.y); }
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
            #include "FN_Canopy.hlsl"

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 sideWS : TEXCOORD2;
                half4 color : TEXCOORD3; half3 tint : TEXCOORD4; float2 uv : TEXCOORD5;
            };

            V Vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 ws = GrassWorld(v.positionOS.xyz, v.color);
                float3 origin = GrassOrigin();
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.sideWS = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                // Colour: moisture of the tile (biome-driven, from the generator) + world-scale patches + blade bias.
                float patch = GNoise(origin.xz / 31.0 + 7.7) * 0.6 + GNoise(origin.xz / 9.0 + 2.3) * 0.4;
                float wet = saturate(GrassMoisture(origin) * 1.1 + (patch - 0.5) * 0.5);
                float dry = saturate(_Dryness + (1.0 - wet) * 0.55 + (v.color.b - 0.5) * 0.45 - 0.15);
                half3 green = lerp(_DarkGreen.rgb, _MutedGreen.rgb, saturate(v.color.g * 1.3));
                green = lerp(green, _YellowGreen.rgb, saturate((1.0 - wet) * 0.8 + (patch - 0.5) * 0.6));
                half3 c = lerp(green, _DryColor.rgb, smoothstep(0.45, 0.95, dry));
                c = lerp(c, _BrownColor.rgb, saturate((v.color.g - 0.93) * 14.0) * 0.8); // a few dead blades
                o.tint = c * (0.9 + 0.2 * v.color.g);
                return o;
            }

            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half h = i.color.r;
                half across = i.uv.x * 2.0 - 1.0;                        // -1 .. 1 across the blade
                // Leaf structure: brighter midrib, darker margins, fine longitudinal veins.
                half veins = 1.0 - 0.07 * abs(sin(i.uv.x * 28.0 + i.color.g * 9.0));
                half margin = 1.0 - 0.22 * pow(abs(across), 3.0);
                half3 albedo = lerp(_RootColor.rgb, i.tint, smoothstep(-0.1, 0.6, h)) * veins * margin;

                // Rounded cross-section: tilt the normal across the blade; both faces share a consistent normal.
                half3 n = normalize(i.normalWS);
                half3 side = normalize(i.sideWS);
                n = normalize(n + side * across * _Roundness);
                n = normalize(lerp(n, half3(0, 1, 0), _NormalUp));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light main = GetMainLight(shadowCoord);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half rootOcc = lerp(0.55h, 1.0h, smoothstep(0.0, 0.7, h));     // precomputed self-occlusion
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half ndl = saturate(dot(n, main.direction)) * 0.85h + 0.15h * saturate(dot(n, main.direction) * 0.5h + 0.5h);
                half3 direct = main.color * main.shadowAttenuation * ndl * ao.directAmbientOcclusion;
                half3 ambient = (SampleSH(n) + SampleSH(-n) * 0.3) * ao.indirectAmbientOcclusion * FN_CanopySky(i.positionWS); // sky light through thin blades
                half back = pow(saturate(dot(V, -main.direction)), 5.0h) * 0.7h + saturate(dot(-n, main.direction)) * 0.2h;
                half3 trans = main.color * main.shadowAttenuation * back * _Translucency * h * albedo * 2.0;
                half3 H = normalize(main.direction + V);
                half sheen = pow(saturate(dot(n, H)), 32.0h) * _Sheen * h;
                half3 color = (albedo * (direct + ambient) + trans) * rootOcc + main.color * main.shadowAttenuation * sheen;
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
            V DVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; o.positionCS = TransformWorldToHClip(GrassWorld(v.positionOS.xyz, v.color)); return o; }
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
            V NVert(A v) { UNITY_SETUP_INSTANCE_ID(v); V o; o.positionCS = TransformWorldToHClip(GrassWorld(v.positionOS.xyz, v.color)); o.n = normalize(lerp(TransformObjectToWorldNormal(v.normalOS), float3(0, 1, 0), 0.7)); return o; }
            half4 NFrag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }

        // Per-object motion vectors for the wind deformation (instances are static: previous M = current M).
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ZWrite On ColorMask RG
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MVert
            #pragma fragment MFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float4 curCS : TEXCOORD0; float4 prevCS : TEXCOORD1; };
            V MVert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 cur = GrassWorldAt(v.positionOS.xyz, v.color, _Time.y);
                float3 prev = GrassWorldAt(v.positionOS.xyz, v.color, _LastTimeParameters.x);
                o.positionCS = TransformWorldToHClip(cur);
                o.curCS = mul(_NonJitteredViewProjMatrix, float4(cur, 1));
                o.prevCS = mul(_PrevViewProjMatrix, float4(prev, 1));
                return o;
            }
            float4 MFrag(V i) : SV_Target { return float4(CalcNdcMotionVectorFromCsPositions(i.curCS, i.prevCS), 0, 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
