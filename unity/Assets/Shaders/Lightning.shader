// The thin lines of lightning between clouds of the desktop version (T-450, version 3's StormSky): ribbons of the unit sphere (StormStrike), drawn far away
// around the camera, in front of the sky and behind everything else. They never reach the ground.
Shader "HvGame/Lightning"
{
    Properties
    {
        _Colour("Colour as seen", Color) = (0.875, 0.902, 1, 1)
        _Flash("Brightness, 0-1", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Lightning"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            static const float RadiusM = 190.0;

            CBUFFER_START(UnityPerMaterial)
                float4 _Colour;
                float _Flash;
            CBUFFER_END

            struct Attributes
            {
                float4 way : POSITION; // a direction, not a place
                float2 uv : TEXCOORD0; // across the ribbon -1 to 1, and how strong it is there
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
                output.positionCS = TransformWorldToHClip(GetCameraPositionWS() + RadiusM * input.way.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float off = abs(input.uv.x);
                float ribbon = 1.0 - smoothstep(0.05, 0.17, off) + 0.16 * (1.0 - off) * (1.0 - off);
                float alpha = saturate(ribbon) * input.uv.y * smoothstep(0.25, 1.0, _Flash) * 0.85;
                return half4(HvLight(_Colour.rgb), HvOpacity(alpha, 0.9, 0.35)); // bright lines before dark clouds
            }
            ENDHLSL
        }
    }
}
