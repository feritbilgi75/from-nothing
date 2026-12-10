// From Nothing - stylized gradient sky with soft sun glow and drifting cartoon clouds.
Shader "FromNothing/StylizedSky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.36, 0.62, 0.86, 1)
        _HorizonColor ("Horizon", Color) = (0.80, 0.90, 0.95, 1)
        _GroundColor ("Below Horizon", Color) = (0.72, 0.84, 0.88, 1)
        _SunColor ("Sun Glow", Color) = (1, 0.93, 0.78, 1)
        _SunSize ("Sun Size", Range(0.001, 0.2)) = 0.035
        _SunGlow ("Sun Glow", Range(0, 2)) = 0.6
        _CloudColor ("Cloud Color", Color) = (1, 1, 1, 1)
        _CloudShadow ("Cloud Shadow", Color) = (0.78, 0.84, 0.92, 1)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.48
        _CloudScale ("Cloud Scale", Float) = 1.6
        _CloudSpeed ("Cloud Speed", Float) = 0.004
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor, _CloudColor, _CloudShadow;
                float _SunSize, _SunGlow, _CloudCoverage, _CloudScale, _CloudSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), u.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), u.x), u.y);
            }
            float Fbm(float2 p)
            {
                float s = 0, a = 0.5;
                for (int k = 0; k < 4; k++) { s += VNoise(p) * a; p *= 2.03; a *= 0.5; }
                return s;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                half3 col = h >= 0 ? lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(h), 0.55)) : lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-h * 4));

                Light sun = GetMainLight();
                float sd = dot(d, sun.direction);
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, sd);
                float glow = pow(saturate(sd), 24.0) * _SunGlow + pow(saturate(sd), 4.0) * 0.12;
                col += _SunColor.rgb * (disc * 1.2 + glow);

                // Clouds projected onto a flat sky plane, faded at the horizon.
                if (h > 0.02)
                {
                    float2 uv = d.xz / (h + 0.15) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.3);
                    float n = Fbm(uv);
                    float c = smoothstep(1.0 - _CloudCoverage, 1.0 - _CloudCoverage + 0.08, n);
                    float shade = smoothstep(1.0 - _CloudCoverage, 1.0 - _CloudCoverage + 0.35, Fbm(uv + 0.07));
                    half3 cloud = lerp(_CloudShadow.rgb, _CloudColor.rgb, shade);
                    col = lerp(col, cloud, c * smoothstep(0.02, 0.2, h) * 0.95);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
