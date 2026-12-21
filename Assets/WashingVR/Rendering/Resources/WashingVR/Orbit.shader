Shader "WashingVR/Orbit"
{
    Properties
    {
        [HideInInspector] _WriteDepth ("Opaque scenery", Float) = 0
        [HideInInspector] _Motion ("Moving lights", Float) = 0
        [HideInInspector] _Chase ("Light phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite [_WriteDepth]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Motion;
                float _Chase;
            CBUFFER_END

            struct Input
            {
                float3 position : POSITION;
                half4 tint : COLOR;
                float2 bulb : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 tint : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Input input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = TransformObjectToHClip(input.position);
                output.tint = input.tint;
                // The playfield has no bulbs. Only the booth material enables motion.
                if (_Motion > 0 && input.bulb.y > 0)
                {
                    float wave = 0.5 + 0.5 * cos(6.2831853 * (_Chase - input.bulb.x));
                    output.tint.rgb *= 0.55 + 0.45 * wave * wave;
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    output.tint.rgb = SRGBToLinear(output.tint.rgb);
                #endif
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.tint;
            }
            ENDHLSL
        }
    }
}
