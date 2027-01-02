// Everything solid in the thermographic camera's picture (T-445, version 3's HeatView): each surface in the colour of its temperature, without light. Only the
// camera of HeatView.cs sees the objects with it.
Shader "HvGame/Heat"
{
    Properties
    {
        [MainTexture] _BaseMap("Leaves to cut out, or a picture of its own", 2D) = "white" {}
        _Kind("0 temperature of each corner, 1 one for all, 2 leaves, 3 the picture", Float) = 1
        _Kelvin("Temperature for all, K over the air", Float) = 0
        _Swept("How much of the snow has been wiped off, 0-1", Float) = 0
        _Cutoff("Leaves are where the picture is more opaque than this", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Heat"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Heat.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _HeatExtra; // how much of the oil alarm counts, and how dry it still is before a storm's rain

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Kind;
                float _Kelvin;
                float _Cutoff;
                float _Swept;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;   // the temperature and how much it mirrors, or a place in the picture
                float2 more : TEXCOORD1; // what the oil alarm adds, and what a dry surface has more than a wet one, or a swept one more than a snowy one
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 more : TEXCOORD1;
                float4 at : TEXCOORD2; // the place, and the distance along the view
                float3 normalWS : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.at.xyz = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.at.xyz);
                output.at.w = output.positionCS.w;
                output.uv = input.uv;
                output.more = input.more;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 own = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float spot = HeatSpot(input.at.xz * 0.6 + input.at.y * float2(0.43, 0.71));
                float leaf = HeatSpot(input.uv * 7.0);
                if (_Kind > 2.5)
                {
                    return half4(own.rgb, 1.0);
                }
                if (_Kind > 1.5)
                {
                    clip(own.a - _Cutoff);
                    return half4(HeatColour(HeatShare(HeatThroughAir(_Kelvin + 0.8 * leaf, input.at.w))), 1.0);
                }
                float3 normal = normalize(input.normalWS);
                float3 view = normalize(GetCameraPositionWS() - input.at.xyz);
                float k = _Kelvin;
                if (_Kind < 0.5)
                {
                    k = input.uv.x + input.more.x * _HeatExtra.x + input.more.y * (_HeatExtra.y + _Swept);
                    // Bare metal: a shimmer, colder where it mirrors the sky.
                    k += input.uv.y * (0.9 * spot - 1.4 * smoothstep(0.0, 0.7, reflect(-view, normal).y));
                }
                return half4(HeatColour(HeatSeenFrom(HeatShare(HeatThroughAir(k, input.at.w)), dot(normal, view))), 1.0);
            }
            ENDHLSL
        }
    }
}
