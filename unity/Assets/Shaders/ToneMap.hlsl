#ifndef HVGAME_TONEMAP_INCLUDED
#define HVGAME_TONEMAP_INCLUDED

// The light that the desktop's tone mapping shows as exactly this colour (linear). The twin of ToneMap.Light in
// Scripts/SceneData/ToneMap.cs, which explains it; tests/test_unity_quality.py compares the numbers.
// _HvToneMapped is 1 while the camera maps tones (SceneAtmosphere sets it), else the colour stays as it is.
float _HvToneMapped;

static const float HvScale = 1.8;
static const float HvA = 0.0245786, HvB = 0.000090537, HvC = 0.983729, HvD = 0.432951, HvE = 0.238081;
// The inverse of the two mixtures in ToneMap.cs: from the screen's colours into the film's, and from there to light.
static const float3x3 HvFromBack = float3x3(0.6430382, 0.3111868, 0.0457755, 0.0592687, 0.9314365, 0.0092949, 0.0059619, 0.0639290, 0.9301184);
static const float3x3 HvFromInto = float3x3(1.7647410, -0.6757777, -0.0889633, -0.1470279, 1.1602515, -0.0132237, -0.0363368, -0.1624364, 1.1987733);

static const float HvWhite = (HvScale * (HvScale + HvA) - HvB) / (HvScale * (HvC * HvScale + HvD) + HvE);

// The curve backwards, each number by itself.
float3 HvBent(float3 y)
{
    y = saturate(y);
    float3 a = 1.0 - HvC * y;
    float3 b = HvA - HvD * y;
    float3 c = -HvB - HvE * y;
    return (-b + sqrt(b * b - 4.0 * a * c)) / (2.0 * a);
}

float3 HvLight(float3 shown)
{
    float3 light = max(mul(HvFromInto, HvBent(mul(HvFromBack, saturate(shown) * HvWhite))), 0.0) / HvScale;
    return lerp(shown, light, _HvToneMapped);
}

// The opacity that looks as `opacity` does where colours are mixed as they are seen; the twin of ToneMap.Opacity. `over` and
// `behind` are the brightness of both on the screen (sRGB) and must differ. Three grays at once, so without the mixtures.
float HvOpacity(float opacity, float over, float behind)
{
    float3 seen = saturate(float3(lerp(behind, over, opacity), over, behind));
    float3 shown = seen <= 0.04045 ? seen / 12.92 : pow((seen + 0.055) / 1.055, 2.4);
    float3 light = lerp(shown, HvBent(shown * HvWhite) / HvScale, _HvToneMapped);
    return saturate((light.x - light.z) / (light.y - light.z));
}

#endif
