// The snow or ash on what lies outside the fence (T-471), after version 3's ground shader: the meadow, its ragged edge, the plants and the building's roof. A second,
// thin layer over their own meshes. GroundLook has the formulas of the meadow; the site's own ground has pictures instead, because it is seen from near.
Shader "HvGame/LandCover"
{
    Properties
    {
        _Patches("Soft patches", 2D) = "gray" {}
        [NoScaleOffset] _Main("The picture that cuts plants and grass out", 2D) = "white" {}
        _Colour("Colour, linear", Vector) = (1, 1, 1, 1)
        _Snow("Share of the ground under snow", Float) = 0
        _Dust("How thick the ash lies", Float) = 0
        _Rows("Rows of upright plants in the picture, 0: what lies", Float) = 0
        _Cut("1: only where the picture is opaque", Float) = 0
        _Eaves("The roof: lowest x and z, highest x and z, in the pool's axes", Vector) = (0, 0, 0, 0)
        _EavesY("Its height, metres", Float) = 0
        _EavesM("How far the cover hangs over its edge, metres; 0: no roof", Float) = 0
        _EavesTone("The factor on the colour at the upper and the lower end there", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Cover"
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
            TEXTURE2D(_Main);
            SAMPLER(sampler_Main);

            // GroundLook's sizes of the patches, metres (tests/test_unity_stripping.py compares them), and the opacity of a leaf's edge.
            #define LARGE_M 8.0
            #define SMALL_M (16.0 / 13.0)
            #define WIDE_M 29.7
            #define EDGE 0.5

            CBUFFER_START(UnityPerMaterial)
                float4 _Patches_ST;
                float4 _Main_ST;
                float4 _Colour;
                float4 _Eaves;
                float4 _EavesTone;
                float _EavesY;
                float _EavesM;
                float _Snow;
                float _Dust;
                float _Rows;
                float _Cut;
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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.positionCS = TransformWorldToHClip(output.positionWS + output.normalWS * 0.0006); // on the leaves, not in them
                return output;
            }

            float Patch(float2 at)
            {
                return SAMPLE_TEXTURE2D(_Patches, sampler_Patches, at).r;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normalWS);
                float3 at = float3(input.positionWS.xy, -input.positionWS.z); // in the pool's axes
                float4 own = SAMPLE_TEXTURE2D(_Main, sampler_Main, input.uv);
                float seen = _Cut > 0.5 ? saturate((own.a - EDGE) / max(fwidth(own.a), 0.0001) + 0.5) : 1.0;
                float large = Patch(at.xz / LARGE_M);
                float small = Patch(at.zx / SMALL_M + float2(0.37, 0.71));
                // The patches repeat every few metres; far away on the meadow that would show as rows, so a larger, turned one shifts them there.
                float outside = smoothstep(11.0, 14.0, max(abs(at.x), abs(at.z)));
                float wide = outside * (Patch(float2(0.8 * at.x - 0.6 * at.z, 0.6 * at.x + 0.8 * at.z) / WIDE_M) - 0.5);
                // Upright plants carry it on their upper and lit leaves, by the place in the picture: the place on the ground is the same all the way up and would
                // draw stripes. Every picture is read before a branch, where its size on the screen would not be known.
                const float3 grey = float3(0.3, 0.6, 0.1);
                float lit = dot(own.rgb, grey) / max(dot(SAMPLE_TEXTURE2D_LOD(_Main, sampler_Main, input.uv, 4).rgb, grey), 0.02);
                float high = 1.0 - frac(input.uv.y * _Rows);
                float leaves = smoothstep(0.38, 0.66, 0.42 * high + 0.3 * Patch(input.uv * float2(9.0, 7.0)) + 0.3 * saturate(lit - 0.5));
                // The building's roof: covered as a whole, with a calm rim in long waves over its edge, shaded towards its lower end.
                float hang = _EavesM * (0.65 + 0.35 * SAMPLE_TEXTURE2D_LOD(_Patches, sampler_Patches, float2((at.x + at.z) / 9.0, 0.37), 3).r);
                float below = _EavesY - at.y;
                bool over = _EavesM > 0.0 && at.x > _Eaves.x && at.z > _Eaves.y && at.x < _Eaves.z && at.z < _Eaves.w;
                float roof = over ? 1.0 - smoothstep(hang - 0.012, hang, below) : 0.0;
                float tone = lerp(1.0, lerp(_EavesTone.x, _EavesTone.y, smoothstep(0.2, 1.0, below / max(hang, 0.001))), roof);
                float alpha;
                float shade;
                if (_Snow > 0.0)
                {
                    float place = 0.6 * large + 0.4 * small + 0.5 * wide;
                    float lies = smoothstep(1.0 - _Snow - 0.12, 1.0 - _Snow + 0.16, place) * smoothstep(0.35, 0.8, normal.y);
                    alpha = 0.96 * max(_Rows > 0.5 ? 0.92 * leaves : lies, roof);
                    shade = 0.93 + 0.07 * small;
                }
                else
                {
                    float lies = _Dust * (0.78 + 0.3 * large + 0.14 * (small - 0.5) + 0.2 * wide) * smoothstep(0.3, 0.85, normal.y);
                    alpha = min(max(_Rows > 0.5 ? 0.95 * _Dust * leaves : lies, _Dust * roof), 0.9);
                    shade = 0.93 + 0.14 * small;
                }
                float3 colour = _Colour.rgb * pow(tone * shade, 2.2); // ToneMap.WrittenFactor
                alpha *= seen;
                clip(alpha - 0.004);
                float3 light = max(SampleSH(normal), 0.0) + _MainLightColor.rgb * saturate(dot(normal, _MainLightPosition.xyz));
                colour *= light;
                // The fog of the scene, linear, without a shader variant of its own.
                float clear = saturate(-TransformWorldToView(input.positionWS).z * unity_FogParams.z + unity_FogParams.w);
                return half4(lerp(unity_FogColor.rgb, colour, clear), alpha);
            }
            ENDHLSL
        }
    }
}
