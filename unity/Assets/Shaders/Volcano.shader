// The volcano on the horizon of the desktop version (T-452): the picture of Volcano.Paint on a round screen far away, in exactly its colours
// (ToneMap.hlsl). The haze of its distance is painted, so the scene's fog does not count. In
// an eruption (T-457) its crater and lava streams glow by themselves, also through the clouds and after an outage.
Shader "HvGame/Volcano"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        [NoScaleOffset] _Heat("How hot each place is", 2D) = "black" {}
        [NoScaleOffset] _Patches("Soft patches", 2D) = "gray" {}
        _Clock("Seconds", Float) = 0
        _Glow("Brightness of the lava, 0-1", Float) = 0
        _Crust("Lava: crust", Color) = (0.55, 0.12, 0.07, 1)
        _Stream("Lava: stream", Color) = (0.94, 0.38, 0.11, 1)
        _Hottest("Lava: hottest", Color) = (1, 0.78, 0.35, 1)
        _Gone("Share that vanishes in the clouds", Float) = 0
        _Strength("Share of the light", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Volcano"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Heat);
            SAMPLER(sampler_Heat);
            TEXTURE2D(_Patches);
            SAMPLER(sampler_Patches);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Crust;
                float4 _Stream;
                float4 _Hottest;
                float _Clock;
                float _Glow;
                float _Gone;
                float _Strength;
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

            float3 Lava(float hot)
            {
                return hot < 0.5 ? lerp(_Crust.rgb, _Stream.rgb, hot * 2.0) : lerp(_Stream.rgb, _Hottest.rgb, hot * 2.0 - 1.0);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float4 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float hot = SAMPLE_TEXTURE2D(_Heat, sampler_Heat, input.uv).r;
                // Brighter and darker crust moves slowly down the streams.
                float crusts = SAMPLE_TEXTURE2D(_Patches, sampler_Patches, float2(input.uv.x * 28.0, input.uv.y * 6.6 + _Clock * 0.006)).r;
                float share = smoothstep(0.04, 0.35, hot) * step(0.001, _Glow);
                float3 colour = lerp(own.rgb, Lava(saturate(hot * (0.7 + 0.5 * crusts) * _Glow)), share);
                return half4(HvLight(colour) * lerp(_Strength, 1.0, share), own.a * max(1.0 - _Gone, share));
            }
            ENDHLSL
        }
    }
}
