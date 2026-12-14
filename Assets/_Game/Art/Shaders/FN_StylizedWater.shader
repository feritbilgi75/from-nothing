// From Nothing - ocean / lake / river water.
//  * Vertex: sum of 5 Gerstner waves with non-parallel directions and incommensurate wavelengths (no single
//    repeating stripe pattern); amplitude scales with wind.
//  * Fragment: two scrolling procedural detail-normal layers (analytic value-noise derivatives) fading with
//    distance, Schlick Fresnel reflecting the shared analytic sky (FN_Atmosphere.hlsl), GGX sun glint, refraction of
//    the opaque texture with Beer-Lambert absorption by water thickness (shallow water shows the sea bed),
//    broken shoreline foam bands, aerial perspective.
// Purely visual: collision/swimming/fishing use the generator's water level, never this displacement.
Shader "FromNothing/StylizedWater"
{
    Properties
    {
        _ScatterColor ("Deep scatter colour", Color) = (0.05, 0.22, 0.30, 1)
        _ShallowTint ("Shallow tint", Color) = (0.55, 0.85, 0.80, 1)
        _Absorption ("Absorption RGB (1/m)", Vector) = (0.42, 0.11, 0.075, 0)
        _Clarity ("Clarity (0 murky .. 1 clear)", Range(0, 1)) = 0.75
        _FoamColor ("Foam Color", Color) = (0.95, 0.97, 0.98, 1)
        _FoamDistance ("Foam Distance (m)", Float) = 1.4
        _WaveHeight ("Wave Height (m)", Float) = 0.22
        _WaveLength ("Base Wave Length (m)", Float) = 22
        _WaveSpeed ("Wave Speed", Float) = 1
        _DetailStrength ("Detail normal strength", Range(0, 2)) = 0.75
        _Roughness ("Sun glint roughness", Range(0.02, 0.4)) = 0.07
        _Refraction ("Refraction strength", Range(0, 0.1)) = 0.035
        _River ("River mode (flow map from vertex colour)", Range(0, 1)) = 0
        _FlowSpeed ("River flow speed", Float) = 1.2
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ FN_WATER_SIMPLE
            #pragma multi_compile_fragment _ FN_WATER_SSR

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "FN_Atmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ScatterColor, _ShallowTint, _FoamColor;
                float4 _Absorption;
                float _Clarity, _FoamDistance, _WaveHeight, _WaveLength, _WaveSpeed, _DetailStrength, _Roughness, _Refraction;
                float _River, _FlowSpeed;
            CBUFFER_END
            float4 _FN_GlobalWind;

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float crest       : TEXCOORD3;
                float3 flow       : TEXCOORD4; // river: xz flow direction, z: speed 0..1
            };

            // --- Gerstner waves ---------------------------------------------------------------------------------
            void Gerstner(float2 xz, float2 dir, float wavelength, float amp, float steep, float speedMul, float t,
                          inout float3 disp, inout float3 tangent, inout float3 binormal)
            {
                float k = 6.2831853 / wavelength;
                float c = sqrt(9.81 / k) * speedMul;
                float f = k * (dot(dir, xz) - c * t);
                float q = steep / (k * amp * 5.0 + 1e-4);
                float s, co; sincos(f, s, co);
                disp += float3(q * amp * dir.x * co, amp * s, q * amp * dir.y * co);
                tangent += float3(-q * dir.x * dir.x * k * amp * s, dir.x * k * amp * co, -q * dir.x * dir.y * k * amp * s);
                binormal += float3(-q * dir.x * dir.y * k * amp * s, dir.y * k * amp * co, -q * dir.y * dir.y * k * amp * s);
            }

            float3 Waves(float2 xz, out float3 normal, out float crest)
            {
                float wind = _FN_GlobalWind.w > 0 ? saturate(_FN_GlobalWind.w / 1.6) : 0.6;
                float2 wd = dot(_FN_GlobalWind.xz, _FN_GlobalWind.xz) > 1e-4 ? normalize(_FN_GlobalWind.xz) : float2(0.8, 0.6);
                float t = _Time.y * _WaveSpeed;
                float A = _WaveHeight * lerp(0.45, 1.25, wind);
                float L = _WaveLength;
                float3 disp = 0, tg = float3(1, 0, 0), bn = float3(0, 0, 1);
                // Directions spread ±70° around the wind; wavelengths in irrational ratios (no common period).
                float2x2 r1 = float2x2(0.9397, -0.3420, 0.3420, 0.9397);   // 20°
                float2x2 r2 = float2x2(0.6428, 0.7660, -0.7660, 0.6428);   // -50°
                float2x2 r3 = float2x2(0.3420, -0.9397, 0.9397, 0.3420);   // 70°
                float2x2 r4 = float2x2(0.8660, 0.5, -0.5, 0.8660);         // -30°
                Gerstner(xz, wd,              L,          A * 0.50, 0.35, 1.00, t, disp, tg, bn);
                Gerstner(xz, mul(r1, wd),     L * 0.618,  A * 0.32, 0.30, 0.97, t, disp, tg, bn);
                Gerstner(xz, mul(r2, wd),     L * 0.413,  A * 0.22, 0.28, 1.03, t, disp, tg, bn);
                Gerstner(xz, mul(r3, wd),     L * 0.271,  A * 0.13, 0.25, 0.95, t, disp, tg, bn);
                Gerstner(xz, mul(r4, wd),     L * 0.157,  A * 0.08, 0.22, 1.05, t, disp, tg, bn);
                normal = normalize(cross(bn, tg));
                crest = saturate(disp.y / max(A * 1.1, 1e-3));
                return disp;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 n; float crest;
                // Fade displacement with distance (far ocean ring has huge triangles).
                float distFade = saturate(1.0 - (distance(ws.xz, _WorldSpaceCameraPos.xz) - 180.0) / 260.0);
                float3 disp = Waves(ws.xz, n, crest) * (1.0 - _River * 0.85); // rivers: small ripples, no swell
                ws += disp * distFade;
                o.positionWS = ws;
                o.normalWS = normalize(lerp(float3(0, 1, 0), n, distFade));
                o.crest = crest * distFade * (1.0 - _River);
                o.flow = _River > 0.5 ? float3(v.color.rg * 2.0 - 1.0, v.color.b) : float3(0, 0, 0);
                o.positionCS = TransformWorldToHClip(ws);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            // --- detail normals: value noise with analytic derivatives -------------------------------------------
            float Hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
            float3 NoiseD(float2 p) // value, d/dx, d/dy
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
                float a = Hash12(i), b = Hash12(i + float2(1, 0)), c = Hash12(i + float2(0, 1)), d = Hash12(i + float2(1, 1));
                float v = a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y;
                float2 g = du * (float2(b - a, c - a) + (a - b - c + d) * u.yx);
                return float3(v, g);
            }
            float2 DetailSlope(float2 xz, float t, float fade)
            {
                float2 g = 0; float amp = 1, freq = 1;
                const float2x2 rot = float2x2(0.8, -0.6, 0.6, 0.8);
                float2 p1 = xz * 0.32 + t * float2(0.35, 0.18);
                float2 p2 = mul(rot, xz) * 0.71 - t * float2(0.21, 0.42);
                float2 p3 = mul(transpose(rot), xz) * 1.9 + t * float2(-0.55, 0.3);
                g += NoiseD(p1).yz * 0.32 * 0.6;
                g += NoiseD(p2).yz * 0.71 * 0.35;
                g += NoiseD(p3).yz * 1.9 * 0.12 * fade;
                return g * _DetailStrength;
            }

            float FN_WaterGGX(float nh, float r) { float a2 = r * r * r * r; float d = nh * nh * (a2 - 1.0) + 1.0; return a2 / (3.14159 * d * d + 1e-5); }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 viewVec = _WorldSpaceCameraPos.xyz - i.positionWS;
                float viewDist = length(viewVec);
                float3 V = viewVec / viewDist;
                float detailFade = saturate(1.0 - viewDist / 140.0);

                float3 n = normalize(i.normalWS);
                float2 slope = DetailSlope(i.positionWS.xz, _Time.y * _WaveSpeed, detailFade) * lerp(0.35, 1.0, saturate(1.0 - viewDist / 600.0));
                if (_River > 0.5)
                {
                    // Flow map: detail normals advected along the generated watercourse (two phases blended to hide
                    // the reset), stronger and choppier where the water runs fast.
                    float2 fdir = i.flow.xy * (0.25 + i.flow.z) * _FlowSpeed;
                    float ph0 = frac(_Time.y * 0.35), ph1 = frac(_Time.y * 0.35 + 0.5);
                    float wgt = abs(1.0 - 2.0 * ph0);
                    float2 s0 = DetailSlope(i.positionWS.xz - fdir * ph0 * 3.0, 0, detailFade);
                    float2 s1 = DetailSlope(i.positionWS.xz - fdir * ph1 * 3.0 + 0.37, 0, detailFade);
                    slope = lerp(s1, s0, wgt) * (0.6 + i.flow.z * 1.2);
                }
                n = normalize(n + float3(-slope.x, 0, -slope.y));
                if (!front) n = -n;

                float2 uv = i.screenPos.xy / i.screenPos.w;
                float surfaceEye = i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float thickness = max(0.0, sceneEye - surfaceEye);

                // Refraction: offset by the surface slope, reject samples in front of the water.
                float2 offs = n.xz * _Refraction * saturate(thickness * 0.5) / max(1.0, surfaceEye * 0.02);
                float2 ruv = uv + offs;
                float rEye = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (rEye < surfaceEye) { ruv = uv; rEye = sceneEye; }
                float rThick = max(0.0, rEye - surfaceEye);
                // Vertical-ish path length through water (view ray length to the bed).
                float path = rThick;

                #if defined(FN_WATER_SIMPLE)
                    float3 refracted = _ScatterColor.rgb;
                    float3 T = exp(-_Absorption.xyz * path * 3.0);
                #else
                    float3 refracted = SampleSceneColor(ruv);
                    float3 T = exp(-_Absorption.xyz * path * lerp(3.0, 1.0, _Clarity));
                #endif

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(1.0, mainLight.shadowAttenuation, 0.75);
                float3 ambient = SampleSH(float3(0, 1, 0));
                float3 lightCol = mainLight.color * saturate(mainLight.direction.y * 2.0 + 0.1) * shadow + ambient;
                // In-scattered body colour (what deep water looks like) lit by sun + sky.
                float3 body = _ScatterColor.rgb * lightCol;
                float3 shallowBody = _ShallowTint.rgb * lightCol;
                float3 water = refracted * T * lerp(float3(1, 1, 1), _ShallowTint.rgb, 0.25) + lerp(shallowBody, body, saturate(path / 6.0)) * (1.0 - T);

                // Reflection of the analytic sky.
                float3 R = reflect(-V, n);
                R.y = abs(R.y);
                float3 skyRefl = FN_SkyColor(R);
                #if defined(FN_WATER_SSR) && !defined(FN_WATER_SIMPLE)
                {
                    // Screen-space reflection of the opaque scene (terrain, trees, buildings) against the depth
                    // texture; the water itself is transparent so it never reflects itself. Sky fallback on misses,
                    // edge/distance fade, a little extra jitter from the detail normal makes it roughness-aware.
                    float3 Rw = reflect(-V, n);
                    float3 p0 = i.positionWS;
                    float stepLen = 0.6 + viewDist * 0.01;
                    float hit = 0; float2 huv = 0;
                    [loop] for (int k = 1; k <= 28; k++)
                    {
                        float3 q = p0 + Rw * (stepLen * k * (1.0 + k * 0.08));
                        float4 cs = TransformWorldToHClip(q);
                        float2 suv = cs.xy / cs.w * 0.5 + 0.5;
                        #if UNITY_UV_STARTS_AT_TOP
                            suv.y = 1 - suv.y;
                        #endif
                        if (any(suv < 0) || any(suv > 1) || cs.w <= 0) break;
                        float sceneEye = LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, suv, 0).r, _ZBufferParams);
                        if (cs.w > sceneEye && cs.w < sceneEye + stepLen * (2.0 + k * 0.3))
                        {
                            float2 edge = saturate(min(suv, 1 - suv) * 10.0);
                            hit = edge.x * edge.y * saturate(1.0 - k / 28.0) * saturate(Rw.y * 4.0 + 0.6);
                            huv = suv;
                            break;
                        }
                    }
                    if (hit > 0) skyRefl = lerp(skyRefl, SampleSceneColor(huv), hit);
                }
                #endif
                float NdotV = saturate(dot(n, V));
                float F = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);
                F *= lerp(1.0, 0.75, _FN_Weather.y);
                float3 col = lerp(water, skyRefl, F);

                // Sun glint (GGX), only when the light is the sun (not the moon at night: dimmer anyway).
                float3 H = normalize(mainLight.direction + V);
                float nh = saturate(dot(n, H));
                // Roughness grows with distance (sub-pixel waves): distant glitter spreads into a soft sheen
                // instead of repeating sparkles. Energy capped so the glint never dominates the frame.
                float distRough = saturate(viewDist / 400.0) * 0.14 + (1.0 - detailFade) * 0.04;
                float spec = FN_WaterGGX(nh, _Roughness + distRough) * F * 2.2;
                col += mainLight.color * min(spec, 18.0) * mainLight.shadowAttenuation * saturate(mainLight.direction.y * 8.0) * (1.0 - _FN_Weather.y);

                // Shoreline foam: broken bands that move toward the shore, plus crest foam on bigger waves.
                float foamZone = saturate(1.0 - thickness / _FoamDistance);
                float2 fp = i.positionWS.xz;
                float nA = NoiseD(fp * 0.9 + _Time.y * float2(0.12, 0.07)).x;
                float nB = NoiseD(fp * 2.6 - _Time.y * float2(0.05, 0.16)).x;
                float bands = 0.5 + 0.5 * sin(thickness * 5.5 - _Time.y * 1.6 + nA * 4.0);
                float foam = saturate((foamZone * (0.55 + 0.6 * bands) + nB * 0.35 - 0.62) * 4.0) * foamZone;
                foam = max(foam, smoothstep(0.85, 1.0, foamZone) * (0.6 + 0.4 * nB));
                float crestFoam = saturate((i.crest - 0.82) * 6.0) * saturate((nA * 0.7 + nB * 0.5) - 0.55) * 2.0;
                foam = saturate(foam + crestFoam * 0.6);
                if (_River > 0.5)
                {
                    // Rivers: no continuous white bank outline. Foam only in broken patches where the noise allows it
                    // and as streaks in fast water (turbulence), advected with the flow.
                    float2 fp2 = i.positionWS.xz - i.flow.xy * _Time.y * _FlowSpeed * (0.3 + i.flow.z);
                    float patchy = saturate((NoiseD(fp2 * 0.7).x - 0.55) * 4.0);
                    float streak = saturate((NoiseD(fp2 * float2(2.5, 0.8)).x - 0.6) * 3.0) * saturate(i.flow.z * 2.0);
                    foam = saturate(foam * patchy * 0.8 + streak * 0.55);
                }
                col = lerp(col, _FoamColor.rgb * lightCol, foam * 0.9);

                col = FN_ApplyAtmosphere(col, i.positionWS);
                // Soft contact with the shore: fade over the first few centimetres of thickness.
                float alpha = saturate(thickness * 6.0);
                #if defined(FN_WATER_SIMPLE)
                    alpha = max(alpha * 0.85, F);
                #endif
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
