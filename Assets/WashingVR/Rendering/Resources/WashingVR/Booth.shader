Shader "WashingVR/Booth"
{
    Properties
    {
        [HideInInspector] _PressA ("Buttons 1-4", Vector) = (0,0,0,0)
        [HideInInspector] _PressB ("Buttons 5-8", Vector) = (0,0,0,0)
        [HideInInspector] _Motion ("Moving lights", Float) = 0
        [HideInInspector] _Chase ("Light phase", Float) = 0
        [HideInInspector] _Travel ("Drum phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Motion, _Chase, _Travel;
                float4 _PressA, _PressB;
            CBUFFER_END

            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                half4 tint : COLOR;
                float2 surface : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 tint : COLOR;
                float2 surface : TEXCOORD0;
                float3 local : TEXCOORD1;
                float3 eye : TEXCOORD2;
                half3 normal : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Input input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                if (input.surface.x <= -2.0 && input.surface.y == 0.0)
                {
                    int lane = (int)(-input.surface.x - 2.0);
                    float4 bank = lane < 4 ? _PressA : _PressB;
                    float press = bank[lane % 4];
                    input.position.z += 0.022 * press;
                    input.tint.rgb = lerp(input.tint.rgb, float3(0.96, 1.0, 0.88), 0.5 * press);
                }
                output.position = TransformObjectToHClip(input.position);
                output.local = input.position;
                output.eye = TransformWorldToObject(GetCameraPositionWS()) - input.position;
                output.normal = input.normal;
                output.surface = input.surface;
                output.tint = input.tint;
                return output;
            }

            // Face details follow the dome, with pixel-width antialiasing in each eye.
            float coverage(float distanceToEdge, float width)
            {
                return 1.0 - smoothstep(-width, width, distanceToEdge);
            }

            float3 mascot(float3 p, float3 color)
            {
                float2 q = float2(p.x, 0.97 * (p.y - 1.985) - 0.24 * (p.z - 0.343));
                float aa = max(0.0001, 0.6 * length(fwidth(q)));
                float2 eye = float2(abs(q.x) - 0.112, q.y - 0.021);
                float blink = _Motion * (1.0 - smoothstep(0.0, 0.021, abs(frac(_Travel * 3.0) - 0.5)));
                float eyeEdge = length(float2(eye.x, max(0.0, abs(eye.y) - 0.019 * (1.0 - blink)) *
                    (1.0 + 3.0 * blink))) - 0.026;
                float2 mouth = float2(min(abs(q.x), 0.048), 0.0);
                mouth.y = 12.0 * mouth.x * mouth.x - 0.060;
                float smile = length(float2(abs(q.x), q.y) - mouth) - 0.010;
                float blush = length(float2((abs(q.x) - 0.182) * 0.56, q.y + 0.046));
                color = lerp(color, float3(1.0, 0.34, 0.25), coverage(blush - 0.024, aa));
                color = lerp(color, float3(0.08, 0.10, 0.11), coverage(min(smile, eyeEdge), aa));
                float shine = length(float2(abs(q.x + 0.008) - 0.112, eye.y - 0.017)) - 0.010;
                return lerp(color, float3(1.0, 1.0, 1.0), coverage(shine, aa) * (1.0 - blink));
            }

            float chase(float phase)
            {
                float wave = 0.5 + 0.5 * cos(6.2831853 * (_Chase - phase));
                return lerp(0.50, wave * wave, _Motion);
            }

            // Keep each cel boundary about one pixel wide in either eye.
            float band(float value, float threshold)
            {
                float width = max(0.003, 0.55 * fwidth(value));
                return smoothstep(threshold - width, threshold + width, value);
            }

            float3 tiles(float3 p, float3 tint)
            {
                float u = abs(p.z) > abs(p.x) ? p.x : p.z;
                float2 cell = frac(float2(u, p.y) * 5.0);
                float seam = min(min(cell.x, cell.y), min(1.0 - cell.x, 1.0 - cell.y));
                float3 glaze = p.y < -0.55 ? tint : float3(0.72, 0.82, 0.76);
                if (p.y > 0.72 && p.y < 0.83) glaze = float3(0.88, 0.32, 0.23);
                if (p.y > 0.85 && p.y < 0.88) glaze = tint;
                float3 grout = float3(0.22, 0.32, 0.31);
                return lerp(grout, glaze, smoothstep(0.005, 0.025, seam)) *
                    (0.62 + 0.2 * smoothstep(-0.55, 1.0, p.y));
            }

            // The clothes turn behind the stationary glass. The per-eye
            // reflection stays on the door even with the drum paused.
            float3 drum(float2 q, float3 tint, float3 view)
            {
                float angle = 6.2831853 * (_Travel * 2.0 + tint.r * 0.43);
                float2 axis = float2(cos(angle), sin(angle));
                float2 v = float2(dot(q, axis), dot(q, float2(-axis.y, axis.x)));
                // A striped sock rolls over a folded towel inside the seal.
                float3 fabric = float3(0.09, 0.15, 0.17);
                float fold = v.y + 0.24 * v.x + 0.16 * sin(4.0 * v.x);
                fabric = lerp(fabric, tint * 0.52, coverage(fold + 0.42, 0.018));
                fabric *= 1.0 - 0.24 * coverage(abs(fold + 0.66) - 0.036, 0.012);
                float2 foot = v - float2(clamp(v.x, -0.45, -0.06), -0.19);
                float leg = max(abs(v.x + 0.45) - 0.155, abs(v.y - 0.11) - 0.31);
                float edge = min(leg, length(foot) - 0.155);
                float stripe = min(abs(v.y - 0.30), abs(v.y - 0.16));
                float3 cotton = lerp(float3(0.69, 0.75, 0.68), tint * 0.72, coverage(stripe - 0.037, 0.012));
                fabric = lerp(fabric, cotton, coverage(edge, 0.015));
                float seal = abs(length(q) - 0.93);
                fabric += float3(0.12, 0.18, 0.17) * coverage(seal - 0.022, 0.012);
                float reflectionLine = q.y - 0.48 * q.x - 0.20 * view.x;
                float reflection = coverage(abs(reflectionLine - 0.54) - 0.14, 0.012) + coverage(abs(reflectionLine - 0.25) - 0.028, 0.012);
                return fabric * (0.93 - 0.36 * dot(q, q)) + float3(0.12, 0.17, 0.17) * reflection;
            }

            // The enamel is the frontmost surface. Looking sideways shifts
            // the screw and its slot together inside the stationary recess.
            float3 faceplate(float2 p, float3 view, float3 enamel)
            {
                float2 q = p - float2(sign(p.x) * 1.27, p.y > 0.0 ? 1.186 : -1.44);
                float aa = max(0.0002, 0.55 * length(fwidth(p)));
                float socket = coverage(length(q) - 0.040, aa);
                q -= view.xy * (0.005 / max(0.15, -view.z));
                float2 a = abs(q);
                float crossEdge = max(min(a.x, a.y) - 0.004, max(a.x, a.y) - 0.021);
                float3 steel = float3(0.56, 0.60, 0.58) + (q.y - q.x) * 2.6;
                float metal = coverage(length(q) - 0.034, aa) * (1.0 - coverage(crossEdge, aa));
                return lerp(enamel, lerp(float3(0.10, 0.12, 0.13), steel, metal), socket);
            }

            // Surface indices match BoothGeometry.Surface. Work in the authored
            // palette here, then convert once for the active render target.
            float3 shadeBooth(float3 p, float3 n, float3 view, float3 tint, float2 surface)
            {
                bool hasScrews = surface.y > 4.5;
                float kind = hasScrews ? 0.0 : surface.y;
                if (kind > 3.5) return tiles(p, tint);
                if (kind > 2.5) return drum(float2(surface.x, (kind - 3.0) * 4.0), tint, view);

                float facing = saturate(dot(n, view));
                float3 reflected = reflect(-view, n);
                float key = saturate(dot(n, float3(-0.42, 0.66, -0.62)));
                float3 ink = float3(0.085, 0.105, 0.11);
                float3 shadow = tint * float3(0.52, 0.57, 0.58);
                float3 color = lerp(shadow, tint * 0.97, band(key, 0.30));
                color = lerp(color, tint + float3(0.09, 0.08, 0.055), band(key, 0.78));
                float gloss = saturate(dot(reflected, float3(-0.46, 0.65, -0.60)));
                color += float3(1.0, 0.98, 0.9) * (0.09 * band(gloss, 0.92) + 0.23 * band(gloss, 0.985));
                float contour = band(facing, 0.18);
                if (surface.x >= 0.0)
                {
                    float bulb = 0.44 + 0.56 * chase(surface.x);
                    float3 lamp = tint * bulb + float3(0.25, 0.24, 0.21) * (bulb * band(facing, 0.80));
                    return lerp(ink, lamp, contour);
                }
                if (kind > 1.5)
                {
                    float lamp = 1.0 / (1.0 + 65.0 * (p.y - 1.10) * (p.y - 1.10));
                    return color * (0.64 + 0.18 * smoothstep(-1.4, 0.65, p.y)) +
                        float3(1.0, 0.85, 0.63) * lamp * (0.06 + 0.09 * chase(abs(p.x)));
                }
                if (kind > 0.5)
                {
                    float3 gel = lerp(float3(0.04, 0.38, 0.40), float3(0.03, 0.67, 0.66), band(key, 0.08));
                    gel = lerp(gel, tint, band(key, 0.51));
                    gel = lerp(gel, float3(0.64, 1.0, 0.95), band(key, 0.86));
                    float shine = dot(n, float3(-0.40, 0.38, -0.834));
                    gel = lerp(gel, float3(0.96, 1.0, 1.0), band(shine, 0.977));
                    return lerp(ink, mascot(p, gel), band(facing, 0.28));
                }

                // Reflect the ceiling strips on the bevels. Shade the gasket
                // and the underside of the marquee where they meet the case.
                float strip = abs(abs(reflected.x) - 0.78);
                color += float3(0.13, 0.13, 0.12) * (1.0 - smoothstep(0.02, 0.08, strip)) *
                    (1.0 - abs(n.z));
                float r = length(p.xy);
                float gasket = smoothstep(1.31, 1.34, r) * (1.0 - smoothstep(1.34, 1.40, r));
                float lip = (1.0 - smoothstep(0.0, 0.045, abs(p.y - 1.59))) * (1.0 - smoothstep(1.1, 1.38, abs(p.x)));
                color *= 1.0 - 0.38 * gasket - 0.14 * lip;
                if (hasScrews) color = faceplate(p.xy, view, color);
                return lerp(ink, color, contour);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 color = saturate(shadeBooth(input.local, normalize(input.normal), normalize(input.eye),
                    input.tint.rgb, input.surface));
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = SRGBToLinear(color);
                #endif
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
