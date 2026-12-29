// The column of ash and the fountain of lava of the erupting volcano of the desktop version (T-457): the formulas of version 3's VolcanoView. Both stand on
// the volcano's round screen, behind its cone, in the colours seen (ToneMap.hlsl), without light or fog. Everything moves slowly.
Shader "HvGame/Eruption"
{
    Properties
    {
        _Patches("Soft patches", 2D) = "gray" {}
        _Kind("0 the column, 1 the fountain", Float) = 0
        _Clock("Seconds", Float) = 0
        _Glow("Brightness of the lava, 0-1", Float) = 0
        _Burst("How strongly the fountain plays, 0-1", Float) = 0
        _Thick("How much of the sky the column covers, 0-1", Float) = 0
        _Solid("Share of a column without holes", Float) = 0
        _Strength("Share of the light", Float) = 1
        _Size("Column: height, drift, half the width at the top, metres", Vector) = (30, 40, 14, 0)
        _Seen("Brightness of the column and of the sky behind it", Vector) = (0.4, 0.6, 0, 0)
        _Bright("Column in the light", Color) = (0.6, 0.6, 0.6, 1)
        _Shade("Column in the shade", Color) = (0.3, 0.3, 0.3, 1)
        _Crust("Lava: crust", Color) = (0.55, 0.12, 0.07, 1)
        _Stream("Lava: stream", Color) = (0.94, 0.38, 0.11, 1)
        _Hottest("Lava: hottest", Color) = (1, 0.78, 0.35, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Eruption"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            TEXTURE2D(_Patches);
            SAMPLER(sampler_Patches);

            CBUFFER_START(UnityPerMaterial)
                float4 _Patches_ST;
                float4 _Size;
                float4 _Seen;
                float4 _Bright;
                float4 _Shade;
                float4 _Crust;
                float4 _Stream;
                float4 _Hottest;
                float _Kind;
                float _Clock;
                float _Glow;
                float _Burst;
                float _Thick;
                float _Solid;
                float _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION; // of a drop: three random numbers
                float2 uv : TEXCOORD0; // of the column: metres from the middle of the rim; of a drop: its corner
                float2 own : TEXCOORD1; // two random numbers of a drop
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float age : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Lava(float hot)
            {
                return hot < 0.5 ? lerp(_Crust.rgb, _Stream.rgb, hot * 2.0) : lerp(_Stream.rgb, _Hottest.rgb, hot * 2.0 - 1.0);
            }

            float Patch(float2 at)
            {
                return SAMPLE_TEXTURE2D(_Patches, sampler_Patches, at).r;
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 p = input.positionOS.xyz;
                if (_Kind > 0.5)
                {
                    // Seen from kilometres away a drop rises and falls slowly.
                    float life = 5.0 + 3.0 * input.own.x;
                    output.age = frac(_Clock / life + input.own.y);
                    float t = output.age * life;
                    float strong = 0.55 + 0.45 * _Burst;
                    float2 at = float2((input.own.x - 0.45) * 2.4 + (p.x - 0.45) * 1.1 * t, (2.6 + 1.5 * p.y) * strong * t - 0.28 * t * t);
                    float size = _Burst > 0.0 ? 0.55 * (1.0 - 0.6 * output.age) : 0.0;
                    p = float3(at + (input.uv - 0.5) * size, 0.0);
                }
                output.positionCS = TransformObjectToHClip(p);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                if (_Kind > 0.5)
                {
                    float shape = 1.0 - smoothstep(0.3, 1.0, 2.0 * length(input.uv - 0.5));
                    float drop = _Burst * shape * smoothstep(0.0, 0.06, input.age) * (1.0 - smoothstep(0.6, 1.0, input.age));
                    return half4(HvLight(Lava(1.0 - input.age)), HvOpacity(saturate(drop), 0.75, 0.45));
                }
                float2 p = input.uv;
                float up = (p.y + 5.0) / _Size.x;
                float way = saturate(up);
                float wide = lerp(4.5, _Size.z, pow(way, 0.9));
                float off = (p.x - _Size.y * pow(way, 1.7)) / wide;
                float2 drift = float2(0.32, 0.4) * _Clock;
                float large = Patch((p - drift) / 32.0);
                float small = Patch((p - 1.7 * drift) / 12.5 + float2(0.3, 0.6));
                float beside = Patch((p - drift + 2.2) / 32.0); // towards the light
                float dense = 1.0 - abs(off) + _Solid * (1.0 - 0.6 * off * off) + 1.15 * (0.62 * large + 0.38 * small - 0.5);
                float bright = saturate(0.55 + 1.9 * (large - beside) + 0.35 * (small - 0.5) + 0.15 * way);
                float warm = 0.7 * exp(-length(float2(p.x, 0.8 * p.y)) / 7.0) * _Glow; // the crater shines on its foot
                float alpha = _Thick * smoothstep(0.02, 0.6, dense) * smoothstep(-0.02, 0.05, up) * (1.0 - smoothstep(0.62, 1.12, up + 0.25 * (large - 0.5)));
                float3 colour = HvLight(lerp(lerp(_Shade.rgb, _Bright.rgb, bright), _Stream.rgb, warm)) * lerp(_Strength, 1.0, warm);
                return half4(colour, HvOpacity(saturate(alpha), _Seen.x, _Seen.y));
            }
            ENDHLSL
        }
    }
}
