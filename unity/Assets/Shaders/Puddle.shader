// Puddles of the desktop version (T-435): the wet ground shows through, a little darker, and the water mirrors the sky: some of it straight down
// (_Mirror), nearly all of it far away. The mirrored sky is SkyMirror, which an outage darkens, so no puddle is a black hole or a shadow.
Shader "HvGame/Puddle"
{
    Properties
    {
        [MainTexture] _BaseMap("Water in alpha", 2D) = "white" {}
        _Mirror("Share of the sky seen straight down", Float) = 0.2
        _Most("Share of the sky seen at a flat angle", Float) = 1
        _Amount("How far they have filled, 0-1", Float) = 1
        _Through("Share of the ground's light that comes through", Float) = 0.72
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Puddle"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Mirror;
                float _Most;
                float _Through;
                float _Amount;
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
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float water = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _Amount;
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float rim = 4.0 * water * (1.0 - water); // its thin edge is lighter
                float mirrored = _Mirror + (_Most - _Mirror) * pow(1.0 - saturate(view.y), 5.0);
                mirrored = saturate(mirrored * (1.0 + 0.5 * rim)) * water;
                float3 sky = GlossyEnvironmentReflection(half3(reflect(-view, float3(0.0, 1.0, 0.0))), 0.1h, 1.0h);
                // What stays of the ground behind it is (1 - mirrored) of what the water lets through.
                float alpha = 1.0 - (1.0 - mirrored) * lerp(1.0, _Through, water);
                // The fog of the scene, linear, without a shader variant of its own.
                float clear = saturate(-TransformWorldToView(input.positionWS).z * unity_FogParams.z + unity_FogParams.w);
                return half4(lerp(unity_FogColor.rgb * alpha, sky * mirrored, clear), alpha);
            }
            ENDHLSL
        }
    }
}
