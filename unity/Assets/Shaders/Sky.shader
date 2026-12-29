// The painted sky of the desktop version (T-421): SkyPicture around the camera, in exactly its colours (ToneMap.hlsl).
Shader "HvGame/Sky"
{
    Properties
    {
        [MainTexture] _Panorama("Sky", 2D) = "grey" {}
        _Strength("Share of the light", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            TEXTURE2D(_Panorama);
            SAMPLER(sampler_Panorama);
            float _Strength;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                // SkyPicture.Direction backwards: the pool's z is Unity's -z.
                float u = atan2(d.x, d.z) / TWO_PI;
                float v = 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI;
                // No smaller sizes: they would draw a line where the picture's ends meet.
                return half4(HvLight(SAMPLE_TEXTURE2D_LOD(_Panorama, sampler_Panorama, float2(u, v), 0).rgb) * _Strength, 1);
            }
            ENDHLSL
        }
    }
}
