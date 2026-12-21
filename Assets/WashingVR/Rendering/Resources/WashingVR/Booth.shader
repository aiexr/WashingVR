Shader "WashingVR/Booth"
{
    Properties
    {
        [HideInInspector] _Motion ("Moving lights", Float) = 0
        [HideInInspector] _Chase ("Light phase", Float) = 0
        [HideInInspector] _Travel ("Street phase", Float) = 0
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
                color = lerp(color, float3(1.0, 0.38, 0.55), coverage(blush - 0.024, aa));
                color = lerp(color, float3(0.09, 0.055, 0.23), coverage(min(smile, eyeEdge), aa));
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

            // Surface indices match BoothGeometry.Surface. Work in the authored
            // palette here, then convert once for the active render target.
            float3 shadeBooth(float3 p, float3 n, float3 view, float3 tint, float2 surface)
            {
                float kind = surface.y;
                float3 aqua = float3(0.13, 0.82, 1.0);
                float3 rose = float3(1.0, 0.20, 0.52);
                float3 haze = float3(0.51, 0.33, 0.72);
                if (kind > 4.5)
                {
                    float along = abs(p.z) > abs(p.x) ? p.x * sign(p.z) : -p.z * sign(p.x);
                    float car = frac((along + 2.5) / 10.0 - _Travel) * 10.0;
                    clip(3.0 - car);
                    float pane = smoothstep(0.022, 0.035, abs(p.y + 0.68));
                    float frame = smoothstep(0.30, 0.38, abs(frac(car * 6.0) - 0.5));
                    float3 body = lerp(float3(0.20, 0.22, 0.49), rose, 1.0 - smoothstep(0.006, 0.014, abs(p.y + 0.75)));
                    return lerp(float3(1.0, 0.81, 0.55), body, max(pane, frame));
                }
                if (kind > 3.5)
                {
                    float fog = saturate((length(p.xz) - 2.5) * 0.082);
                    float light = 0.66 + 0.34 * smoothstep(-1.2, 1.0, p.y);
                    return lerp(tint * light, haze, fog);
                }
                if (kind > 2.5)
                {
                    float altitude = p.y / length(p.xz);
                    float3 dusk = lerp(float3(1.0, 0.49, 0.57), haze, smoothstep(-0.12, 0.25, altitude));
                    return lerp(dusk, float3(0.075, 0.055, 0.23), smoothstep(0.18, 0.73, altitude));
                }

                float facing = saturate(dot(n, view));
                float rim = 1.0 - facing;
                float3 reflected = reflect(-view, n);
                float3 neon = lerp(aqua, rose, smoothstep(-0.55, 0.55, reflected.x));
                float key = saturate(dot(n, float3(-0.42, 0.66, -0.62)));
                float3 ink = float3(0.075, 0.065, 0.19);
                float3 shadow = tint * float3(0.38, 0.38, 0.60) + ink * 0.24;
                float3 color = lerp(shadow, tint * 0.85, band(key, 0.30));
                color = lerp(color, tint + float3(0.08, 0.07, 0.03), band(key, 0.78));
                color += neon * (0.16 * band(rim, 0.54));
                float gloss = saturate(dot(reflected, float3(-0.46, 0.65, -0.60)));
                color += float3(0.75, 0.94, 1.0) * (0.15 * band(gloss, 0.89) + 0.51 * band(gloss, 0.979));
                float contour = band(facing, 0.23);
                if (surface.x >= 0.0)
                {
                    float bulb = 0.42 + 0.45 * chase(surface.x);
                    float3 lamp = color * 0.34 + tint * bulb + float3(0.20, 0.18, 0.15) * (bulb * band(facing, 0.80));
                    return lerp(ink, lamp, contour);
                }
                if (kind > 1.5)
                {
                    float side = max(abs(p.x), abs(p.z));
                    float spill = 1.0 / (1.0 + 32.0 * abs(p.y - 0.82));
                    float strip = 1.0 / (1.0 + 24.0 * abs(side - 0.82));
                    float wave = chase((p.x + p.z) * 0.45);
                    return color * 0.72 + (rose * spill + aqua * strip) * (0.21 + 0.51 * wave);
                }
                if (kind > 0.5)
                {
                    float3 gel = lerp(float3(0.10, 0.46, 0.73), float3(0.16, 0.74, 0.86), band(key, 0.08));
                    gel = lerp(gel, tint, band(key, 0.51));
                    gel = lerp(gel, float3(0.64, 1.0, 0.95), band(key, 0.86));
                    float shine = dot(n, float3(-0.40, 0.38, -0.834));
                    gel = lerp(gel, float3(0.96, 1.0, 1.0), band(shine, 0.977));
                    return lerp(ink, mascot(p, gel), band(facing, 0.28));
                }

                // Warm marquee spill, opposing strip lights and a soft gasket shadow.
                float2 d = float2(max(abs(p.x) - 1.15, 0.0), p.y - 1.66);
                float marquee = 1.0 / (1.0 + 90.0 * dot(d, d));
                color += float3(1.0, 0.72, 0.34) * marquee * (0.08 + 0.23 * chase((abs(p.x) - 0.43) / 1.8));
                float r = length(p.xy);
                float strip = 1.0 / (1.0 + 115.0 * (r - 1.35) * (r - 1.35));
                float sweep = chase(0.4 + p.y * 0.47);
                color += lerp(aqua, rose, smoothstep(-0.7, 0.7, p.x)) * strip * (0.05 + 0.33 * sweep);
                float reflection = abs(abs(reflected.x) - 0.78);
                color += neon * (0.09 + 0.31 * sweep) * (1.0 - smoothstep(0.0, 0.16, reflection)) *
                    smoothstep(0.42, 1.10, abs(p.x));
                color += float3(0.04, 0.08, 0.16) * smoothstep(1.4, 2.1, -p.y);
                color *= 0.76 + 0.24 * smoothstep(-2.0, -0.6, p.y);
                return lerp(ink, color, contour) * (0.65 + 0.35 * smoothstep(1.33, 1.42, r) + 0.35 * (1.0 - smoothstep(1.30, 1.33, r)));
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
