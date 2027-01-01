// The sun's shadows on the ground as a picture from above (GroundShadow.cs, version 3's class of the same name): everything that casts one, flattened along
// the sun's rays. Drawn once into a picture that belongs to no eye, so the matrix is its own and not a camera's.
Shader "HvGame/GroundShadow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GroundShadow"
            Cull Off
            ZTest Always
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4x4 _GroundShadowFlat; // from the scene to the picture

            static const float Low = 0.02; // metres: the ground and what lies on it cast no shadow, though they are joined with higher parts of their look

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                float3 at = TransformObjectToWorld(positionOS.xyz);
                Varyings output;
                output.positionCS = mul(_GroundShadowFlat, float4(at, 1));
                output.height = at.y;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                clip(input.height - Low);
                return half4(0, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
