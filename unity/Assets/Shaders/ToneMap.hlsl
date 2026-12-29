#ifndef HVGAME_TONEMAP_INCLUDED
#define HVGAME_TONEMAP_INCLUDED

// The light that the desktop's tone mapping shows as exactly this colour (linear). The twin of ToneMap.Light in
// Scripts/SceneData/ToneMap.cs, which explains it; tests/test_unity_quality.py compares the numbers.
// _HvToneMapped is 1 while the camera maps tones (SceneAtmosphere sets it), else the colour stays as it is.
float _HvToneMapped;

static const float HvGain = 2.0;
static const float HvA = 0.2, HvB = 0.29, HvC = 0.24, HvD = 0.272, HvE = 0.02, HvF = 0.3, HvWhiteLevel = 5.3;

float3 HvLight(float3 shown)
{
    float x = HvWhiteLevel;
    float whiteScale = 1.0 / ((x * (HvA * x + HvC * HvB) + HvD * HvE) / (x * (HvA * x + HvB) + HvD * HvF) - HvE / HvF);
    float3 y = saturate(shown) / whiteScale + HvE / HvF;
    float3 a = HvA * (1.0 - y);
    float3 b = HvB * (HvC - y);
    float3 c = HvD * (HvE - HvF * y);
    float3 light = (-b + sqrt(max(b * b - 4.0 * a * c, 0.0))) / (2.0 * a) / whiteScale / HvGain;
    return lerp(shown, light, _HvToneMapped);
}

#endif
