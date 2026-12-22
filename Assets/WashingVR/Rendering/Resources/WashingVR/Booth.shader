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

            #include "Assets/WashingVR/Rendering/Surfaces.hlsl"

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
