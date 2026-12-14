// From Nothing - procedural sky: analytic atmosphere (shared with fog and water reflections, FN_Atmosphere.hlsl),
// a sun disc of believable angular size with a Mie aureole, two cloud layers (domain-warped cumulus with
// self-shadowing toward the real sun + thin cirrus), stars and a moon at night. Weather drives cloud cover.
Shader "FromNothing/StylizedSky"
{
    Properties
    {
        _SunAngularRadius ("Sun angular radius (deg)", Range(0.1, 3)) = 0.75
        _SunDiscIntensity ("Sun disc intensity (HDR)", Float) = 18
        _MoonAngularRadius ("Moon angular radius (deg)", Range(0.1, 3)) = 1.1
        _CloudScale ("Cumulus scale", Float) = 1.15
        _CloudSpeed ("Cloud speed", Float) = 0.006
        _CirrusScale ("Cirrus scale", Float) = 0.45
        _CirrusAmount ("Cirrus amount", Range(0, 1)) = 0.35
        _StarDensity ("Star density", Range(0.9, 0.999)) = 0.9965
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
            #include "FN_Atmosphere.hlsl"
            #pragma multi_compile _ FN_VOLUMETRIC_CLOUDS

            CBUFFER_START(UnityPerMaterial)
                float _SunAngularRadius, _SunDiscIntensity, _MoonAngularRadius, _CloudScale, _CloudSpeed, _CirrusScale, _CirrusAmount, _StarDensity;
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

            float Hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), u.x), lerp(Hash12(i + float2(0, 1)), Hash12(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p, int oct)
            {
                float s = 0, a = 0.5;
                const float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);
                for (int k = 0; k < 6; k++) { if (k >= oct) break; s += VNoise(p) * a; p = mul(rot, p) * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            // Cumulus density at a plane coordinate (domain-warped, coverage from weather).
            float CloudDensity(float2 uv, float cover)
            {
                float2 warp = float2(Fbm(uv * 0.6 + 3.1, 3), Fbm(uv * 0.6 - 7.7, 3)) - 0.5;
                float n = Fbm(uv + warp * 1.4, 5);
                float base = Fbm(uv * 0.23 + 11.0, 2);             // large-scale clustering: clear gaps between groups
                n = n * 0.7 + base * 0.45;
                float threshold = lerp(0.86, 0.32, cover);
                return saturate((n - threshold) * 3.2);
            }

            // ---- Volumetric cloud experiment: ray march a 1.4-3.2 km slab of procedural 3D noise ----------------------
            float Hash13(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float VNoise3(float3 p)
            {
                float3 i = floor(p), f = frac(p); float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i), n100 = Hash13(i + float3(1,0,0)), n010 = Hash13(i + float3(0,1,0)), n110 = Hash13(i + float3(1,1,0));
                float n001 = Hash13(i + float3(0,0,1)), n101 = Hash13(i + float3(1,0,1)), n011 = Hash13(i + float3(0,1,1)), n111 = Hash13(i + float3(1,1,1));
                return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y), lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
            }
            float CloudDensity3(float3 p, float cover)
            {
                float hgt = saturate((p.y - 1400.0) / 1800.0);
                float profile = saturate(hgt * 6.0) * saturate((1.0 - hgt) * 2.2);       // rounded bases, soft tops
                float3 q = p / 900.0 + float3(_Time.y * 0.004, 0, _Time.y * 0.0015);
                float base = VNoise3(q * 0.35) * 0.6 + VNoise3(q * 0.8) * 0.3 + VNoise3(q * 2.1) * 0.1;
                float detail = VNoise3(q * 5.3) * 0.5 + VNoise3(q * 11.0) * 0.25;
                float d = saturate((base - lerp(0.72, 0.38, cover)) * 3.5) * profile;
                return saturate(d - detail * 0.25 * (1 - d)) * 0.012;
            }
            float4 VolumetricClouds(float3 d, float3 sunDir, float cover, float3 sunCol, float3 ambient)
            {
                if (d.y < 0.02) return 0;
                float t0 = 1400.0 / d.y, t1 = min(3200.0 / d.y, 40000.0);
                const int STEPS = 24;
                float dt = (t1 - t0) / STEPS;
                float T = 1.0; float3 L = 0;
                float jitter = frac(sin(dot(d.xz, float2(12.9898, 78.233))) * 43758.5453);
                float phase = 0.6 * FN_HG(dot(d, sunDir), 0.55) + 0.4 * FN_HG(dot(d, sunDir), -0.2);
                [loop] for (int s2 = 0; s2 < STEPS; s2++)
                {
                    float3 p = d * (t0 + (s2 + jitter) * dt);
                    float rho = CloudDensity3(p, cover);
                    if (rho < 1e-5) continue;
                    float lightOD = 0;
                    [unroll] for (int l = 1; l <= 3; l++) lightOD += CloudDensity3(p + sunDir * (120.0 * l * l), cover) * 120.0 * l * l * 0.6;
                    float beer = exp(-lightOD), powder = 1.0 - exp(-rho * 400.0);
                    float3 Sc = (sunCol * beer * powder * phase * 12.0 + ambient * 0.9) * rho;
                    float Ts = exp(-rho * dt);
                    L += T * Sc * (1.0 - Ts) / max(rho, 1e-5);
                    T *= Ts;
                    if (T < 0.02) break;
                }
                float fade = smoothstep(0.02, 0.12, d.y);
                return float4(L, (1.0 - T) * fade);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sunDir = _FN_SunDir.xyz;
                float night = _FN_MoonDir.w;
                float cover = _FN_Weather.x;
                float overcast = _FN_Weather.y;

                float3 col = FN_SkyColor(d);

                // Stars (fixed to the sky sphere, fade by night, hidden by clouds below).
                float3 stars = 0;
                if (night > 0.01 && d.y > 0.0)
                {
                    float2 sp = float2(atan2(d.z, d.x) * 120.0, asin(saturate(d.y)) * 240.0);
                    float2 cell = floor(sp);
                    float h = Hash12(cell);
                    float2 c = frac(sp) - (0.25 + 0.5 * float2(Hash12(cell + 3.1), Hash12(cell + 9.7)));
                    float star = step(_StarDensity, h) * smoothstep(0.12, 0.0, length(c));
                    float tw = 0.7 + 0.3 * sin(_Time.y * (1.5 + h * 4.0) + h * 40.0);
                    stars = star * tw * night * (1.0 - overcast) * saturate(d.y * 6.0) * float3(0.9, 0.95, 1.05) * 2.5;
                }

                // Sun disc (limb-darkened) and moon.
                float cosSun = dot(d, sunDir);
                float sunR = radians(_SunAngularRadius);
                float sunMask = smoothstep(cos(sunR), cos(sunR * 0.8), cosSun);
                float limb = 1.0 - 0.4 * (1.0 - saturate((cosSun - cos(sunR)) / max(1e-6, 1.0 - cos(sunR))));
                float horizonFade = smoothstep(-0.02, 0.03, sunDir.y);
                float3 sun = _FN_SunRadiance.rgb * sunMask * limb * _SunDiscIntensity * horizonFade;

                float3 moonDir = _FN_MoonDir.xyz;
                float cosMoon = dot(d, moonDir);
                float moonR = radians(_MoonAngularRadius);
                float moonMask = smoothstep(cos(moonR), cos(moonR * 0.85), cosMoon);
                float maria = 0.75 + 0.25 * VNoise((d.xz - moonDir.xz) * 600.0);
                float3 moon = float3(0.85, 0.9, 1.0) * moonMask * maria * 1.6 * night * smoothstep(-0.02, 0.05, moonDir.y)
                            + float3(0.5, 0.6, 0.8) * pow(saturate(cosMoon), 600.0) * 0.25 * night;

                // Clouds: project onto a curved layer; fade near the horizon.
                float3 sky = col + stars + moon;
                if (d.y > 0.0)
                {
                    float horizon = smoothstep(0.0, 0.18, d.y);
                    float2 uv = d.xz / (d.y + 0.12) * _CloudScale + _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float dens = CloudDensity(uv, cover);
                    // Self-shadowing: step toward the sun on the layer, denser above = darker base.
                    float2 toSun = normalize(sunDir.xz + 1e-4) * 0.18;
                    float densSun = CloudDensity(uv + toSun, cover) + CloudDensity(uv + toSun * 2.2, cover) * 0.6;
                    float lightT = exp(-densSun * 2.2);
                    float3 sunCol = _FN_SunRadiance.rgb;
                    float3 ambient = lerp(_FN_SkyHorizon.rgb, _FN_SkyZenith.rgb, 0.5) * 0.9 + _FN_SkyHorizon.rgb * 0.25;
                    float phase = 0.55 + FN_HG(dot(d, sunDir), 0.6) * 1.6;        // silver lining toward the sun
                    float3 lit = ambient + sunCol * lightT * phase * 0.55;
                    lit = lerp(lit, ambient * 1.15, overcast * 0.6);
                    float alpha = saturate(dens * 1.4) * horizon;
                    #if defined(FN_VOLUMETRIC_CLOUDS)
                    {
                        float4 vc = VolumetricClouds(d, sunDir, cover, sunCol, ambient);
                        lit = vc.a > 1e-3 ? vc.rgb / vc.a : lit;
                        alpha = vc.a;
                    }
                    #endif
                    // Cirrus: thin, stretched, high altitude.
                    float2 cuv = d.xz / (d.y + 0.35) * _CirrusScale + _Time.y * _CloudSpeed * 0.5 * float2(1.0, 0.2);
                    float cir = Fbm(float2(cuv.x * 3.0, cuv.y * 0.6) + Fbm(cuv * 1.5, 2) * 1.2, 4);
                    float cirA = saturate((cir - 0.55) * 2.0) * _CirrusAmount * (1.0 - cover * 0.5) * horizon;
                    float3 cirCol = ambient * 1.1 + sunCol * 0.35 * phase;
                    sky = lerp(sky, cirCol, cirA * (1.0 - night * 0.5));
                    sky = lerp(sky, lit, alpha);
                    sun *= (1.0 - saturate(alpha * 1.6)) * (1.0 - cirA * 0.5);
                    // Overcast: a uniform grey deck dims everything above.
                    float3 deck = ambient * lerp(0.95, 0.7, _FN_Weather.z);
                    sky = lerp(sky, deck, overcast * 0.85 * horizon);
                    sun *= 1.0 - overcast;
                }
                else
                {
                    sun *= 0.0;
                }
                return half4(sky + sun, 1);
            }
            ENDHLSL
        }
    }
}
