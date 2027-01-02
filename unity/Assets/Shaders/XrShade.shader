// What fills the whole view of the headset (T-550), as a ball around the eyes, equal for both of them: the darkness after a jump, the dark edges while turning, the
// flash and the glow at the edge. The same picture as XrComfort.Light calculates (Scripts/Xr/Models) and as version 3's XrShade draws: change all three.
Shader "HvGame/XrShade"
{
    Properties
    {
        _Dark("Darkness, 0-1", Float) = 0
        _Clear("Half angle of the clear middle, radians", Float) = 3.2
        _Flash("Colour and strength of the flash", Color) = (0, 0, 0, 0)
        _Glow("Colour and strength of the glow at the edge", Color) = (0, 0, 0, 0)
        _Angles("Width of the dark edge; where the glow begins and is full, radians", Vector) = (0.25, 0.35, 0.9, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Shade"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Dark;
                float _Clear;
                float4 _Flash;
                float4 _Glow;
                float4 _Angles;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 at : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.at = input.positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float angle = acos(clamp(normalize(input.at).z, -1.0, 1.0));
                float glow = _Glow.a * smoothstep(_Angles.y, _Angles.z, angle);
                float3 colour = HvLight(_Flash.rgb) * _Flash.a + HvLight(_Glow.rgb) * glow * (1.0 - _Flash.a);
                float black = max(_Dark, smoothstep(_Clear, _Clear + _Angles.x, angle));
                float alpha = 1.0 - (1.0 - black) * (1.0 - _Flash.a) * (1.0 - glow);
                return half4(colour * (1.0 - black), alpha);
            }
            ENDHLSL
        }
    }
}
