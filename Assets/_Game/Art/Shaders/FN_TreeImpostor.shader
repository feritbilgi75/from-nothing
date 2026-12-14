// Distant tree impostor: a camera-facing (cylindrical) quad that shows the baked view of the tree closest to the
// current viewing direction, blended with the next baked view (8 views around the tree), lit with baked normals,
// main-light shadows, sky light and simple leaf transmission, then the shared atmosphere. GPU-instanced; the quad mesh
// is 1 x 1 (x -0.5..0.5, y 0..1) and is scaled by _Size here, so the same mesh serves every species.
Shader "FromNothing/TreeImpostor"
{
    Properties
    {
        _AlbedoAtlas ("Albedo + alpha atlas", 2D) = "white" {}
        _NormalAtlas ("View-space normal atlas", 2D) = "bump" {}
        _Grid ("Atlas columns, rows, views", Vector) = (4, 2, 8, 0)
        _Size ("Billboard width, height, base offset (m, at scale 1)", Vector) = (10, 12, 0, 0)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.45
        _Brightness ("Brightness match", Range(0.5, 1.5)) = 1
        _Translucency ("Translucency", Range(0, 1)) = 0.35
        _TranslucencyColor ("Translucency colour", Color) = (0.6, 0.8, 0.3, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_AlbedoAtlas); SAMPLER(sampler_AlbedoAtlas);
        TEXTURE2D(_NormalAtlas); SAMPLER(sampler_NormalAtlas);
        CBUFFER_START(UnityPerMaterial)
            float4 _AlbedoAtlas_ST; float4 _Grid; float4 _Size; half _Cutoff, _Brightness, _Translucency; half4 _TranslucencyColor;
        CBUFFER_END

        struct ImpostorVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float4 uv01 : TEXCOORD1;      // uv in the two blended views
            float3 right : TEXCOORD2;     // billboard basis (world)
            float3 toCam : TEXCOORD3;
            half blend : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float2 ViewUV(float view, float2 quadUV)
        {
            float cols = _Grid.x, rows = _Grid.y;
            float c = fmod(view, cols), r = floor(view / cols);
            return float2((c + quadUV.x) / cols, 1.0 - (r + 1.0 - quadUV.y) / rows);
        }

        ImpostorVaryings ImpostorVert(float3 positionOS, float2 uv)
        {
            ImpostorVaryings o = (ImpostorVaryings)0;
            float3 origin = UNITY_MATRIX_M._m03_m13_m23;
            float scale = length(UNITY_MATRIX_M._m00_m10_m20);
            float3 toCam = _WorldSpaceCameraPos - origin; toCam.y = 0;
            toCam = length(toCam) > 1e-3 ? normalize(toCam) : float3(0, 0, 1);
            float3 up = float3(0, 1, 0);
            float3 fwd = -toCam;
            float3 right = normalize(cross(up, fwd));
            float3 ws = origin + right * (positionOS.x * _Size.x * scale) + up * ((positionOS.y * _Size.y + _Size.z) * scale);
            o.positionWS = ws;
            o.positionCS = TransformWorldToHClip(ws);
            // viewing direction in the tree's own frame -> baked view index (view k was baked from azimuth k * 360/n)
            float3 local = mul((float3x3)UNITY_MATRIX_I_M, toCam);
            float az = atan2(local.x, local.z);
            float n = _Grid.z;
            float f = frac(az / (2.0 * PI) + 1.0) * n;
            float v0 = floor(f), v1 = fmod(v0 + 1.0, n);
            o.blend = (half)(f - v0);
            o.uv01 = float4(ViewUV(v0, uv), ViewUV(v1, uv));
            o.right = right; o.toCam = toCam;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #include "FN_Atmosphere.hlsl"

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            ImpostorVaryings Vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ImpostorVaryings o = ImpostorVert(v.positionOS.xyz, v.uv);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                return o;
            }

            half4 Frag(ImpostorVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                half4 a0 = SAMPLE_TEXTURE2D(_AlbedoAtlas, sampler_AlbedoAtlas, i.uv01.xy);
                half4 a1 = SAMPLE_TEXTURE2D(_AlbedoAtlas, sampler_AlbedoAtlas, i.uv01.zw);
                half4 alb = lerp(a0, a1, i.blend);
                clip(alb.a - _Cutoff);
                half3 n0 = SAMPLE_TEXTURE2D(_NormalAtlas, sampler_NormalAtlas, i.uv01.xy).xyz * 2 - 1;
                half3 n1 = SAMPLE_TEXTURE2D(_NormalAtlas, sampler_NormalAtlas, i.uv01.zw).xyz * 2 - 1;
                half3 nv = normalize(lerp(n0, n1, i.blend));
                float3 nw = normalize(i.right * nv.x + float3(0, 1, 0) * nv.y + i.toCam * nv.z);

                Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 albedo = alb.rgb * _Brightness;
                half ndl = saturate(dot(nw, main.direction));
                half3 direct = albedo * main.color * ndl * main.shadowAttenuation;
                half3 ambient = albedo * (SampleSH(nw) + SampleSH(-nw) * 0.3);
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                half back = pow(saturate(dot(V, -main.direction)), 4.0h);
                half3 trans = albedo * _TranslucencyColor.rgb * main.color * main.shadowAttenuation * back * _Translucency;
                half3 c = direct + ambient + trans;
                c = FN_ApplyAtmosphere(c, i.positionWS);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            ImpostorVaryings Vert(A v) { UNITY_SETUP_INSTANCE_ID(v); ImpostorVaryings o = ImpostorVert(v.positionOS.xyz, v.uv); UNITY_TRANSFER_INSTANCE_ID(v, o); return o; }
            half Frag(ImpostorVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
                #endif
                half a = lerp(SAMPLE_TEXTURE2D(_AlbedoAtlas, sampler_AlbedoAtlas, i.uv01.xy).a, SAMPLE_TEXTURE2D(_AlbedoAtlas, sampler_AlbedoAtlas, i.uv01.zw).a, i.blend);
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            ImpostorVaryings Vert(A v) { UNITY_SETUP_INSTANCE_ID(v); ImpostorVaryings o = ImpostorVert(v.positionOS.xyz, v.uv); UNITY_TRANSFER_INSTANCE_ID(v, o); return o; }
            half4 Frag(ImpostorVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half a = lerp(SAMPLE_TEXTURE2D(_AlbedoAtlas, sampler_AlbedoAtlas, i.uv01.xy).a, SAMPLE_TEXTURE2D(_AlbedoAtlas, sampler_AlbedoAtlas, i.uv01.zw).a, i.blend);
                clip(a - _Cutoff);
                return half4(NormalizeNormalPerPixel(i.toCam), 0);
            }
            ENDHLSL
        }
    }
}
