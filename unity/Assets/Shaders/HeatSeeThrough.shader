// What one looks through in the thermographic camera's picture (T-445, version 3's HeatView): the wire mesh of the fence, smoke, flames, the volcano far away, and
// over everything the falling rain or snow. See Heat.shader.
Shader "HvGame/HeatSeeThrough"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture; its opacity counts", 2D) = "white" {}
        _HeatMap("Volcano: how hot each place is", 2D) = "black" {}
        _Kind("0 fence, 1 smoke, 2 flame, 3 volcano, 4 rain and snow", Float) = 1
        _Kelvin("Smoke at its source and away from it, volcano and its lava, K over the air", Vector) = (15, 15, 0, 0)
        _Rise("Smoke: height of its source and how far it rises, metres", Vector) = (0, 1, 0, 0)
        _Dense("Opacity, 0-1", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Sides left out", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Hidden by", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HeatSeeThrough"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha // the picture stays opaque
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Heat.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_HeatMap);
            SAMPLER(sampler_HeatMap);
            float4 _HeatFalling; // seconds, the veil of rain and the flakes of snow, 0-1

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Kelvin;
                float4 _Rise;
                float _Kind;
                float _Dense;
                float _Cull;
                float _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 at : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float warm : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float FlakeHash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // The opacity that looks here as `opacity` does in version 3, which mixes colours as they are seen; this renderer mixes light. `over` and
            // `behind` are the brightness of both as seen.
            float SeenOpacity(float opacity, float over, float behind)
            {
                float3 light = SRGBToLinear(float3(over, behind, lerp(behind, over, opacity)));
                return (light.y - light.z) / (light.y - light.x);
            }

            // The grey veil of heavy rain with its streaks, the cold flakes of snow; `uv` begins at the top.
            half4 Falling(float2 uv)
            {
                float clock = _HeatFalling.x;
                float veil = _HeatFalling.y;
                float streak = SAMPLE_TEXTURE2D_LOD(_HeatPatches, sampler_HeatPatches, float2(uv.x * 5.0, uv.y * 0.35 - clock * 0.5), 0).r - 0.5;
                float3 grey = SRGBToLinear(lerp(LinearToSRGB(HeatColour(HeatShare(0.6 * streak))), (0.17 + 0.07 * streak).xxx, 0.8)); // colours as seen
                float2 grid = uv * float2(34.0, 30.0) + float2(0.4 * sin(clock * 0.6), -clock * 5.0);
                float2 cell = floor(grid);
                float2 off = frac(grid) - 0.3 - 0.4 * float2(FlakeHash(cell + 3.7), FlakeHash(cell + 9.1));
                float flake = _HeatFalling.z * step(0.86, FlakeHash(cell)) * (1.0 - smoothstep(0.06, 0.16, length(off)));
                return half4(lerp(grey, HeatColour(HeatShare(-4.0)), step(veil, 0.001)), max(SeenOpacity(0.93 * veil, 0.2, 0.7), 0.75 * flake));
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.at = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.at);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float height = TransformObjectToWorld(float3(0.0, 0.0, 0.0)).y;
                output.warm = lerp(_Kelvin.x, _Kelvin.y, saturate((height - _Rise.x) / max(_Rise.y, 0.001) * 1.6));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 facing = abs(normalize(input.normalWS));
                float2 across = (facing.x > facing.z ? input.at.zy : input.at.xy) * _BaseMap_ST.xy;
                float4 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, _Kind < 0.5 ? across : input.uv);
                float lava = SAMPLE_TEXTURE2D(_HeatMap, sampler_HeatMap, input.uv).r;
                if (_Kind < 0.5) // the thin wires fade into a veil with the distance
                {
                    return half4(HeatColour(HeatShare(input.uv.x - 0.7)), own.a * step(facing.y, 0.5));
                }
                if (_Kind < 1.5)
                {
                    float away = 2.0 * length(input.uv - 0.5);
                    return half4(HeatColour(HeatShare(input.warm)), 0.7 * _Dense * (1.0 - smoothstep(0.25, 1.0, away)));
                }
                if (_Kind < 2.5)
                {
                    return half4(HeatColour(1.0), own.a * _Dense);
                }
                if (_Kind < 3.5)
                {
                    float hot = _Kelvin.y > 0.0 ? smoothstep(0.05, 0.7, lava) : 0.0;
                    return half4(HeatColour(HeatShare(lerp(_Kelvin.x, _Kelvin.y, hot))), own.a * max(_Dense, hot));
                }
                return Falling(float2(input.uv.x, 1.0 - input.uv.y));
            }
            ENDHLSL
        }
    }
}
