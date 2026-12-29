// The painted sky of the desktop version (T-421): SkyPicture around the camera, in exactly its colours (ToneMap.hlsl). In a storm (T-450) it changes to
// a second picture and lights up inside the clouds: near the place of the lightning much, elsewhere a little, and the clouds' own folds stay
// visible, because the light multiplies them (version 3's StormSky). At most _Most is added, StormShow.CloudLight: no flash.
Shader "HvGame/Sky"
{
    Properties
    {
        [MainTexture] _Panorama("Sky", 2D) = "grey" {}
        _Strength("Share of the light", Float) = 1
        _NearSky("Sky of the near storm", 2D) = "grey" {}
        _Near("Share of the near storm's sky", Float) = 0
        _Flash("Brightness of the lightning, 0-1", Float) = 0
        _Towards("Where it is", Vector) = (0, 0.26, 0.97, 0)
        _Most("The most light it adds", Float) = 0.045
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            TEXTURE2D(_Panorama);
            SAMPLER(sampler_Panorama);
            TEXTURE2D(_NearSky);
            float4 _Towards;
            float _Strength;
            float _Near;
            float _Flash;
            float _Most;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                // SkyPicture.Direction backwards: the pool's z is Unity's -z.
                float u = atan2(d.x, d.z) / TWO_PI;
                float v = 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI;
                // No smaller sizes: they would draw a line where the picture's ends meet.
                float3 own = HvLight(SAMPLE_TEXTURE2D_LOD(_Panorama, sampler_Panorama, float2(u, v), 0).rgb);
                own = lerp(own, HvLight(SAMPLE_TEXTURE2D_LOD(_NearSky, sampler_Panorama, float2(u, v), 0).rgb), _Near) * _Strength;
                float beside = saturate(dot(d, _Towards.xyz));
                float shine = _Flash * smoothstep(0.04, 0.16, d.y) * (0.12 + 0.33 * pow(beside, 6.0) + 0.55 * pow(beside, 40.0));
                float fold = clamp(dot(own, float3(0.2126, 0.7152, 0.0722)) * 9.0, 0.35, 1.0);
                return half4(own + float3(0.87, 0.92, 1.0) * _Most * shine * fold, 1);
            }
            ENDHLSL
        }
    }
}
