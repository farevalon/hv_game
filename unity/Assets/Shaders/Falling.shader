// Falling rain with its splashes, falling snow and falling ash, of the desktop version (T-435): the formulas of version 3's Precipitation. One still mesh of
// small cards; the graphics card moves them and repeats them around the camera, so the processor does nothing per drop. Drawn without
// light, in the colour given (ToneMap.hlsl). Nothing falls below the kiosk's roof (GroundRoof.Covers).
Shader "HvGame/Falling"
{
    Properties
    {
        _Colour("Colour as seen", Color) = (0.87, 0.9, 0.93, 1)
        _Kind("0 rain, 1 snow, 2 splashes, 3 ash", Float) = 0
        _Clock("Seconds", Float) = 0
        _Amount("How much falls, 0-1", Float) = 1
        _Strength("Share of the light", Float) = 1
        _Fall("The way of the rain in a second", Vector) = (0.9, -9, 1.3, 0)
        _RoofAt("Roof: middle x and z, cosine and sine (the pool's axes)", Vector) = (0, 0, 1, 0)
        _RoofSize("Roof: half width, half depth, height", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Falling"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToneMap.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Colour;
                float4 _Fall;
                float4 _RoofAt;
                float4 _RoofSize;
                float _Kind;
                float _Clock;
                float _Amount;
                float _Strength;
            CBUFFER_END

            struct Attributes
            {
                float4 place : POSITION; // one random place of the unit cube, the same for the four corners of a card
                float2 corner : TEXCOORD0;
                float2 own : TEXCOORD1; // two random numbers of the drop
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float3 look : TEXCOORD1; // how clearly it is seen; a splash: its age, and 0 a ring or 1 a crown
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 Wrapped(float3 x, float3 size)
            {
                return x - size * floor(x / size);
            }

            // Around the eye, as if the drops filled the whole world.
            float2 Around(float2 at, float2 eye, float2 size)
            {
                float2 there = at - eye;
                return eye + there - size * floor(there / size) - 0.5 * size;
            }

            bool UnderRoof(float3 p)
            {
                float2 d = float2(p.x, -p.z) - _RoofAt.xy; // the pool's z is Unity's -z
                float2 q = abs(float2(d.x * _RoofAt.z - d.y * _RoofAt.w, d.x * _RoofAt.w + d.y * _RoofAt.z));
                return p.y < _RoofSize.z && q.x < _RoofSize.x && q.y < _RoofSize.y;
            }

            // The size of a pixel there. A card narrower than that is drawn as wide and fainter: thin lines would flicker.
            float PixelAt(float away)
            {
                return 2.0 * away / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y);
            }

            float Number(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            float3 Rain(Attributes input, float3 eye, out float seen)
            {
                const float3 box = float3(16.0, 9.0, 16.0);
                float3 fall = _Fall.xyz;
                float3 p = input.place.xyz * box + fall * (0.86 + 0.28 * input.own.x) * _Clock;
                p.xz = Around(p.xz, eye.xz, box.xz);
                p.y = Wrapped(p, box).y;
                float away = distance(p, eye);
                const float width = 0.0035;
                float drawn = max(width, 1.1 * PixelAt(away));
                seen = 0.46 * lerp(0.4, 1.0, width / drawn) * smoothstep(0.5, 1.6, away)
                    * (1.0 - smoothstep(0.42 * box.x, 0.5 * box.x, length(p.xz - eye.xz))) * step(input.own.y, _Amount);
                float3 along = normalize(fall);
                float3 side = normalize(cross(along, p - eye));
                return p + side * (input.corner.x - 0.5) * drawn + along * (input.corner.y - 0.5) * (0.3 + 0.25 * input.own.x);
            }

            float3 Snow(Attributes input, float3 eye, out float seen, out float3 middle)
            {
                const float3 box = float3(15.0, 7.0, 15.0);
                const float3 fall = float3(0.25, -0.95, 0.35);
                float3 p = input.place.xyz * box + fall * (0.7 + 0.6 * input.own.x) * _Clock;
                p.x += 0.22 * sin(_Clock * (0.7 + input.own.y) + 40.0 * input.own.x);
                p.z += 0.22 * cos(_Clock * (0.6 + input.own.x) + 40.0 * input.own.y);
                p.xz = Around(p.xz, eye.xz, box.xz);
                p.y = Wrapped(p, box).y;
                float away = distance(p, eye);
                float drawn = max(0.016 + 0.018 * input.own.x, 2.4 * PixelAt(away));
                seen = 0.95 * smoothstep(0.35, 1.1, away)
                    * (1.0 - smoothstep(0.4 * box.x, 0.5 * box.x, length(p.xz - eye.xz))) * step(frac(7.13 * input.own.y), _Amount);
                float3 look = normalize(p - eye);
                float3 side = normalize(cross(look, float3(0.0, 1.0, 0.001)));
                middle = p;
                return p + (side * (input.corner.x - 0.5) + cross(side, look) * (input.corner.y - 0.5)) * drawn;
            }

            // Fine, dry and slow: hardly more than specks, thinned where they are smaller than a pixel.
            float3 Ash(Attributes input, float3 eye, out float seen, out float3 middle)
            {
                const float3 box = float3(12.0, 6.5, 12.0);
                const float3 fall = float3(0.13, -0.62, 0.19);
                float3 p = input.place.xyz * box + fall * (0.75 + 0.5 * input.own.x) * _Clock;
                p.x += 0.05 * sin(_Clock * 0.5 + 40.0 * input.own.y);
                p.xz = Around(p.xz, eye.xz, box.xz);
                p.y = Wrapped(p, box).y;
                float away = distance(p, eye);
                float size = 0.004 + 0.004 * input.own.x;
                float drawn = max(size, 1.7 * PixelAt(away));
                seen = 0.8 * lerp(0.5, 1.0, size / drawn) * smoothstep(0.4, 1.2, away)
                    * (1.0 - smoothstep(0.4 * box.x, 0.5 * box.x, length(p.xz - eye.xz))) * step(frac(7.13 * input.own.y), _Amount);
                float3 look = normalize(p - eye);
                float3 side = normalize(cross(look, float3(0.0, 1.0, 0.001)));
                middle = p;
                return p + (side * (input.corner.x - 0.5) + cross(side, look) * (input.corner.y - 0.5)) * drawn;
            }

            float3 Splash(Attributes input, float3 eye, out float3 look, out float3 middle)
            {
                const float area = 13.0;
                float turn = _Clock * (2.6 + 1.2 * input.own.y) + input.own.x;
                float count = fmod(floor(turn), 997.0);
                float age = frac(turn);
                float crown = step(0.5, input.own.y);
                float2 place = float2(Number(input.place.xy + count * 0.017), Number(input.place.yz + count * 0.013)) * area;
                float3 p = float3(0.0, 0.035, 0.0); // just above the walkway
                p.xz = Around(place, eye.xz, area.xx);
                float seen = 0.55 * (1.0 - age) * (1.0 - smoothstep(0.35 * area, 0.5 * area, length(p.xz - eye.xz)))
                    * step(frac(7.13 * input.own.x), _Amount);
                look = float3(seen, age, crown);
                middle = p;
                float3 side = normalize(float3(p.z - eye.z, 0.0, eye.x - p.x) + float3(1e-5, 0.0, 0.0));
                float2 corner = input.corner - 0.5;
                float3 lying = float3(corner.x, 0.0, corner.y) * (0.03 + 0.11 * age);
                float3 upright = side * corner.x * 0.05 + float3(0.0, input.corner.y * 0.07 * sin(PI * age), 0.0);
                return p + lerp(lying, upright, crown);
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 eye = GetCameraPositionWS();
                float3 look = float3(0.0, 0.0, 0.0);
                float3 middle = float3(0.0, 0.0, 0.0);
                float3 p;
                if (_Kind < 0.5)
                {
                    p = Rain(input, eye, look.x);
                    middle = p;
                }
                else if (_Kind < 1.5)
                {
                    p = Snow(input, eye, look.x, middle);
                }
                else if (_Kind > 2.5)
                {
                    p = Ash(input, eye, look.x, middle);
                }
                else
                {
                    p = Splash(input, eye, look, middle);
                }
                if (_Amount <= 0.0 || UnderRoof(middle))
                {
                    look.x = 0.0;
                }
                output.corner = input.corner;
                output.look = look;
                // What is not seen has no size.
                output.positionCS = look.x > 0.0 ? TransformWorldToHClip(p) : float4(2.0, 2.0, 2.0, 1.0);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = input.corner;
                float shape;
                if (_Kind < 0.5)
                {
                    shape = smoothstep(0.0, 0.35, uv.y) * (1.0 - smoothstep(0.9, 1.0, uv.y)) * (1.0 - abs(2.0 * uv.x - 1.0) * 0.6);
                }
                else if (_Kind < 1.5)
                {
                    shape = 1.0 - smoothstep(0.35, 1.0, 2.0 * length(uv - 0.5));
                }
                else if (_Kind > 2.5)
                {
                    shape = 1.0 - smoothstep(0.45, 1.0, 2.0 * length(uv - 0.5));
                }
                else
                {
                    float r = 2.0 * length(uv - 0.5);
                    float ring = smoothstep(0.55, 0.8, r) * (1.0 - smoothstep(0.85, 1.0, r));
                    float crown = (1.0 - smoothstep(0.0, 0.35, abs(abs(2.0 * uv.x - 1.0) - 0.25 - 0.6 * uv.y))) * (1.0 - uv.y);
                    shape = lerp(ring, crown, input.look.z);
                }
                // The drops are bright, what is behind them is mostly half as bright.
                float alpha = _Kind > 2.5 ? HvOpacity(saturate(input.look.x * shape), 0.38, 0.65) : HvOpacity(saturate(input.look.x * shape), 0.9, 0.5);
                return half4(HvLight(_Colour.rgb) * _Strength, alpha);
            }
            ENDHLSL
        }
    }
}
