// From Nothing - translucent placement preview (tinted valid / invalid), with a soft rim.
Shader "FromNothing/Ghost"
{
    Properties { _BaseColor ("Color", Color) = (0.4, 0.9, 0.5, 0.45) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
            V Vert(A a) { V o; o.w = TransformObjectToWorld(a.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 v = normalize(GetWorldSpaceViewDir(i.w));
                half rim = pow(1.0 - saturate(dot(normalize(i.n), v)), 2.0);
                half pulse = 0.85 + 0.15 * sin(_Time.y * 4.0);
                return half4(_BaseColor.rgb * (0.8 + rim * 0.6), saturate(_BaseColor.a * pulse + rim * 0.35));
            }
            ENDHLSL
        }
    }
}
