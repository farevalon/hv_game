// The headset's boards, the laser of the hand and the arc of the teleport (T-550): a picture of the panels, or one colour, over all of the scene, so that a board
// is readable where it would stand inside a cabinet. In exactly its colours whatever the tone mapping does (ToneMap.hlsl).
Shader "HvGame/XrBoard"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture, its colours multiplied with its opacity", 2D) = "white" {}
        [MainColor] _BaseColor("Colour and opacity", Color) = (1, 1, 1, 1)
        _ZTest("Depth test", Float) = 8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Board"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float4 picture = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float3 colour = picture.rgb / max(picture.a, 0.001) * _BaseColor.rgb;
                float alpha = picture.a * _BaseColor.a;
                return half4(HvLight(colour) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
