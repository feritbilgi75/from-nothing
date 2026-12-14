// Editor-only: renders tree views into impostor atlases (TreeImpostorBaker). _Mode 0 = albedo + alpha,
// 1 = view-space normal (x right, y up, z toward the camera) encoded 0..1 + alpha.
Shader "Hidden/FromNothing/ImpostorBake"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Cutoff ("Cutoff", Float) = 0.5
        _UseAlpha ("Alpha clip", Float) = 1
        _Mode ("Mode", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
        _CrownAO ("Use vertex colour.g crown darkening", Float) = 0
        _SphereBlend ("Crown normal blend", Float) = 0
        _CrownCenter ("Crown centre (xyz) and radius (w)", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            float4 _BaseMap_ST; half _Cutoff, _UseAlpha, _Mode, _CrownAO, _SphereBlend; float4 _CrownCenter; half4 _Tint;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float4 t : TEXCOORD2; half4 color : TEXCOORD3; float3 wpos : TEXCOORD4; };
            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.wpos = TransformObjectToWorld(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.t = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w); o.color = v.color;
                return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _Tint;
                if (_UseAlpha > 0.5) clip(c.a - _Cutoff);
                if (_Mode < 0.5) return half4(c.rgb * lerp(1.0h, lerp(0.55h, 1.0h, i.color.g), _CrownAO), 1);
                float3 n = normalize(i.n); if (!front) n = -n;
                float3 t = normalize(i.t.xyz - n * dot(i.t.xyz, n));
                float3 b = cross(n, t) * i.t.w;
                half3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 nw = normalize(tn.x * t + tn.y * b + tn.z * n);
                // leaves: blend toward a crown-shaped (ellipsoidal) normal so distant canopies light as volumes, not noise
                float3 sph = normalize((i.wpos - _CrownCenter.xyz) / max(_CrownCenter.w, 0.01) * float3(1, 0.8, 1));
                nw = normalize(lerp(nw, sph, _SphereBlend));
                float3 vn = mul((float3x3)UNITY_MATRIX_V, nw);  // Unity view space looks down -z: +z points toward the camera
                return half4(vn * 0.5 + 0.5, 1);
            }
            ENDHLSL
        }
    }
}
