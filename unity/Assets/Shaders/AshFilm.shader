// The gray film of volcanic ash on the equipment of the desktop version (T-457), after version 3's AshFilm: a second, thin layer over a part that
// covers only what looks up, so signs, doors and texts stay readable. Lit by the sky and the sun, which throws no shadows in this weather. The
// ground has pictures of its own (GroundLook.AshAt).
Shader "HvGame/AshFilm"
{
    Properties
    {
        _Patches("Soft patches", 2D) = "gray" {}
        _Colour("Colour", Color) = (0.72, 0.71, 0.7, 1)
        _Amount("How thick it lies, 0-1", Float) = 0
        _Low("Below this height is ground, metres", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Ash"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Patches);
            SAMPLER(sampler_Patches);

            CBUFFER_START(UnityPerMaterial)
                float4 _Patches_ST;
                float4 _Colour;
                float _Amount;
                float _Low;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS + output.normalWS * 0.0006); // on the paint, not in it
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normalWS);
                float place = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, input.positionWS.xz / 1.7).r;
                float alpha = saturate(_Amount * smoothstep(0.42, 0.88, normal.y) * (0.92 + 0.12 * place) * step(_Low, input.positionWS.y));
                clip(alpha - 0.004);
                float3 light = max(SampleSH(normal), 0.0) + _MainLightColor.rgb * saturate(dot(normal, _MainLightPosition.xyz));
                float3 colour = _Colour.rgb * pow(0.9 + 0.2 * place, 2.2) * light;
                // The fog of the scene, linear, without a shader variant of its own.
                float clear = saturate(-TransformWorldToView(input.positionWS).z * unity_FogParams.z + unity_FogParams.w);
                return half4(lerp(unity_FogColor.rgb, colour, clear), alpha);
            }
            ENDHLSL
        }
    }
}
