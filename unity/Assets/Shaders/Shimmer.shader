// Shimmering air in extreme heat (T-471), version 3's ShimmerView: a card over the whole view shows the picture behind it slightly shifted, where the
// depth says that a thing is far away and low over the hot ground. The numbers are those of HeatShimmer. Needs the camera's copies of colour and depth.
Shader "HvGame/Shimmer"
{
    Properties
    {
        _Patches("Soft patches", 2D) = "gray" {}
        _Most("Largest shift, share of the picture's height; 0: nothing is drawn", Float) = 0
        _Inside("Half of the site's side, metres", Float) = 10.3
        _Rise("How far the two patterns have risen, turns", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Shimmer"
            Tags { "LightMode" = "UniversalForward" }
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #define LAYER_M 0.7
            #define NEAR_M 12.0
            #define FAR_M 17.0
            #define FROM_M 4.0
            #define FULL_M 11.0
            #define GROUND_M 0.06
            #define SIDE_SHARE 0.35

            TEXTURE2D(_Patches);
            SAMPLER(sampler_Patches);

            CBUFFER_START(UnityPerMaterial)
                float4 _Patches_ST;
                float4 _Rise;
                float _Most;
                float _Inside;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // The warm-up draws the material of the project, which has no shift: there it stays a tiny card.
                output.positionCS = _Most > 0.0 ? float4(input.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1.0) : TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            // The place in the world seen at uv; the sky is on the far plane.
            float3 Place(float2 uv)
            {
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                return ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
            }

            // HeatShimmer.Amount
            float Amount(float3 at, float3 eye)
            {
                if (at.y > GROUND_M && max(abs(at.x), abs(at.z)) < _Inside)
                {
                    return 0.0;
                }
                float away = distance(at, eye);
                float way = away * saturate((LAYER_M - at.y) / max(eye.y - at.y, 0.01));
                return smoothstep(FROM_M, FULL_M, way) * smoothstep(NEAR_M, FAR_M, away);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 eye = GetCameraPositionWS();
                float3 at = Place(uv);
                float much = Amount(at, eye);
                clip(much - 0.01);
                // The pattern belongs to the direction, so it stays where it is when the view turns; whole turns: no seam.
                float3 to = normalize(at - eye);
                float turn = atan2(to.x, -to.z) / TWO_PI;
                float a = SAMPLE_TEXTURE2D_LOD(_Patches, sampler_Patches, float2(turn * 40.0, to.y * 11.0 - _Rise.x), 0).r;
                float b = SAMPLE_TEXTURE2D_LOD(_Patches, sampler_Patches, float2(turn * 27.0 + 0.4, to.y * 17.0 - _Rise.y), 0).r;
                float sway = (a + b - 1.0) * much * _Most;
                float2 other = saturate(uv + sway * float2(SIDE_SHARE * _ScreenParams.y / _ScreenParams.x, 1.0));
                // Nothing near or high is drawn into the far ground beside it.
                if (Amount(Place(other), eye) < 0.01)
                {
                    other = uv;
                }
                // Less than a twentieth of a pixel: what is drawn there stays, with its smooth edges.
                float2 pixels = abs(other - uv) * _ScreenParams.xy;
                clip(max(pixels.x, pixels.y) - 0.05);
                return half4(SampleSceneColor(other), 1.0);
            }
            ENDHLSL
        }
    }
}
