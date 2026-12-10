// From Nothing - stylized ocean / lake water: depth-tinted turquoise, animated shoreline foam, gentle waves, sun glint.
Shader "FromNothing/StylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.55, 0.86, 0.85, 0.55)
        _MidColor ("Mid Color", Color) = (0.45, 0.74, 0.83, 0.85)
        _DeepColor ("Deep Color", Color) = (0.13, 0.42, 0.6, 0.97)
        _DepthRange ("Depth Range (m)", Float) = 9
        _FoamColor ("Foam Color", Color) = (1, 1, 1, 1)
        _FoamDistance ("Foam Distance (m)", Float) = 1.1
        _FoamNoiseScale ("Foam Noise Scale", Float) = 0.35
        _WaveHeight ("Wave Height", Float) = 0.18
        _WaveLength ("Wave Length", Float) = 14
        _WaveSpeed ("Wave Speed", Float) = 0.9
        _FresnelColor ("Horizon Tint", Color) = (0.78, 0.9, 0.95, 1)
        _GlintStrength ("Sun Glint", Range(0,2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _MidColor, _DeepColor, _FoamColor, _FresnelColor;
                float _DepthRange, _FoamDistance, _FoamNoiseScale, _WaveHeight, _WaveLength, _WaveSpeed;
                half _GlintStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half fogFactor    : TEXCOORD3;
            };

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash2(i).x, b = Hash2(i + float2(1,0)).x, c = Hash2(i + float2(0,1)).x, d = Hash2(i + float2(1,1)).x;
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float WaveHeightAt(float2 xz, out float2 grad)
            {
                float k = 6.2831853 / _WaveLength;
                float t = _Time.y * _WaveSpeed;
                float2 d1 = normalize(float2(1.0, 0.35)), d2 = normalize(float2(-0.45, 1.0));
                float p1 = dot(xz, d1) * k + t, p2 = dot(xz, d2) * k * 1.37 + t * 1.21;
                float h = sin(p1) * 0.6 + sin(p2) * 0.4;
                grad = d1 * cos(p1) * 0.6 * k + d2 * cos(p2) * 0.4 * k * 1.37;
                return h * _WaveHeight;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float2 grad;
                ws.y += WaveHeightAt(ws.xz, grad);
                o.positionWS = ws;
                o.normalWS = normalize(float3(-grad.x * _WaveHeight, 1.0, -grad.y * _WaveHeight));
                o.positionCS = TransformWorldToHClip(ws);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float rawDepth = SampleSceneDepth(uv);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEye = i.screenPos.w;
                float depth = max(0.0, sceneEye - surfaceEye);

                float d01 = saturate(depth / _DepthRange);
                half4 col = d01 < 0.3 ? lerp(_ShallowColor, _MidColor, d01 / 0.3) : lerp(_MidColor, _DeepColor, (d01 - 0.3) / 0.7);

                // Animated, broken-up shoreline foam band.
                float n = ValueNoise(i.positionWS.xz * _FoamNoiseScale + _Time.y * float2(0.18, 0.11));
                float n2 = ValueNoise(i.positionWS.xz * _FoamNoiseScale * 2.3 - _Time.y * float2(0.07, 0.15));
                float foamEdge = saturate(1.0 - depth / _FoamDistance);
                float pulse = 0.5 + 0.5 * sin(_Time.y * 1.4 - depth * 3.0);
                float foam = step(0.45 + 0.35 * (1.0 - foamEdge), (n * 0.6 + n2 * 0.4) * foamEdge + foamEdge * 0.55 * pulse);
                foam = max(foam, step(0.93, foamEdge));

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 nrm = normalize(i.normalWS);
                half fresnel = pow(1.0 - saturate(dot(nrm, viewDir)), 4.0);
                col.rgb = lerp(col.rgb, _FresnelColor.rgb, fresnel * 0.55);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(nrm, mainLight.direction)) * 0.35 + 0.65;
                col.rgb *= mainLight.color * ndl * lerp(0.75, 1.0, mainLight.shadowAttenuation) + SampleSH(nrm) * 0.25;
                float3 h = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(nrm, h)), 220.0) * _GlintStrength * mainLight.shadowAttenuation;
                col.rgb += step(0.35, spec) * mainLight.color * 0.8;

                col.rgb = lerp(col.rgb, _FoamColor.rgb, foam * 0.9);
                col.a = saturate(max(col.a, foam) + fresnel * 0.3);
                col.rgb = MixFog(col.rgb, i.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
}
