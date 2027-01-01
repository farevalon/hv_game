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

            float4 Vertex(float4 positionOS : POSITION) : SV_POSITION
            {
                return mul(_GroundShadowFlat, float4(TransformObjectToWorld(positionOS.xyz), 1));
            }

            half4 Fragment() : SV_Target
            {
                return half4(0, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
