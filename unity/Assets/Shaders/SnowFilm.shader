// A thin cover of snow on the equipment of the desktop version (T-471), after version 3's WeatherFilm: on level tops under the open sky, with an uneven rim over the
// edge of wide ones; none under a roof and on warm transformers (SnowPlan, whose map _Highest is). Its mesh holds only what carries snow. Lit by the sky and the sun,
// which throws no shadows in this weather. The ground has pictures of its own (GroundLook.SnowAt).
Shader "HvGame/SnowFilm"
{
    Properties
    {
        _Patches("Soft patches", 2D) = "gray" {}
        [NoScaleOffset] _Highest("The highest roof over each cell, metres", 2D) = "black" {}
        _Colour("Colour, linear", Vector) = (1, 1, 1, 1)
        _Amount("How thick it lies, 0-1", Float) = 0
        _Low("Below this height is ground, metres", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Snow"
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
            TEXTURE2D(_Highest);
            SAMPLER(sampler_Highest);

            // SnowPlan's numbers (tests/test_unity_stripping.py compares them).
            #define HALF_M 10.8
            #define TOLERANT_M 0.06
            #define UP_FROM 0.6
            #define UP_FULL 0.88
            #define WARM 1000.0
            #define HANGS_FROM_M 0.012
            #define HANGS_TO_M 0.05

            CBUFFER_START(UnityPerMaterial)
                float4 _Patches_ST;
                float4 _Highest_ST;
                float4 _Colour;
                float _Amount;
                float _Low;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 mark : TEXCOORD0; // x: 1 where a rim hangs over the edge
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float rim : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.rim = input.mark.x;
                output.positionCS = TransformWorldToHClip(output.positionWS + output.normalWS * 0.0006); // on the paint, not in it
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normalWS);
                float3 at = float3(input.positionWS.xy, -input.positionWS.z); // in the pool's axes, as the map
                float place = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, at.xz / 1.3).r;
                float2 on = at.xz - 0.03 * float2(normal.x, -normal.z); // a little inside the edge
                float roof = max(abs(on.x), abs(on.y)) < HALF_M ? SAMPLE_TEXTURE2D_LOD(_Highest, sampler_Highest, (on + HALF_M) / (2.0 * HALF_M), 0).r : 0.0;
                float lies = smoothstep(UP_FROM, UP_FULL, normal.y + 0.12 * (place - 0.5)) * step(roof - TOLERANT_M, at.y);
                // Over the edge of a wide top hangs a thin uneven rim, soft at its lower end.
                float hang = lerp(HANGS_FROM_M, HANGS_TO_M, SAMPLE_TEXTURE2D(_Patches, sampler_Patches, float2((at.x + at.z) / 1.1, 0.37)).r);
                float below = roof - at.y;
                float hangs = input.rim * step(0.05, roof) * step(roof, 0.5 * WARM) * step(-0.01, below) * (1.0 - smoothstep(hang - 0.012, hang, below)) * step(-0.1, normal.y);
                float alpha = saturate(_Amount * max(lies, hangs) * step(_Low, at.y));
                clip(alpha - 0.004);
                float3 light = max(SampleSH(normal), 0.0) + _MainLightColor.rgb * saturate(dot(normal, _MainLightPosition.xyz));
                float3 colour = _Colour.rgb * pow(0.96 + 0.04 * place, 2.2) * light;
                // The fog of the scene, linear, without a shader variant of its own.
                float clear = saturate(-TransformWorldToView(input.positionWS).z * unity_FogParams.z + unity_FogParams.w);
                return half4(lerp(unity_FogColor.rgb, colour, clear), alpha);
            }
            ENDHLSL
        }
    }
}
