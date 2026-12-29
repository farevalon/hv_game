// What the shaders of the thermographic camera's picture have in common (T-445): the formulas of version 3's HeatView. HeatView.cs sets the values, which are
// the same for the whole picture; temperatures are kelvin over the air.
#ifndef HV_HEAT_INCLUDED
#define HV_HEAT_INCLUDED

TEXTURE2D(_HeatPalette);
SAMPLER(sampler_HeatPalette);
TEXTURE2D(_HeatPatches);
SAMPLER(sampler_HeatPatches);
float4 _HeatEnds;    // the scale's ends, its stretch, and how much a station's own scale counts (0-1)
float4 _HeatOwnEnds; // the ends of that one
float4 _HeatAir;     // where the air begins to soften the picture and where it is full, metres; its temperature there

float HeatAsinh(float x)
{
    return sign(x) * log(abs(x) + sqrt(x * x + 1.0));
}

// HeatScale.Share, or the even scale of a station's own reading.
float HeatShare(float k)
{
    float low = HeatAsinh(_HeatEnds.x / _HeatEnds.z);
    float wide = (HeatAsinh(k / _HeatEnds.z) - low) / (HeatAsinh(_HeatEnds.y / _HeatEnds.z) - low);
    return saturate(lerp(wide, (k - _HeatOwnEnds.x) / max(_HeatOwnEnds.y - _HeatOwnEnds.x, 0.001), _HeatEnds.w));
}

float3 HeatColour(float share)
{
    return SAMPLE_TEXTURE2D_LOD(_HeatPalette, sampler_HeatPalette, float2((saturate(share) * 255.0 + 0.5) / 256.0, 0.5), 0).rgb;
}

// Far things take on the temperature of the air before them.
float HeatThroughAir(float k, float away)
{
    return lerp(k, _HeatAir.z, smoothstep(_HeatAir.x, _HeatAir.y, away));
}

// Every surface radiates a little less towards the side: that draws the edges between parts that are equally warm.
float HeatSeenFrom(float share, float facing)
{
    float aside = 1.0 - abs(facing);
    return share - (0.075 + 0.045 * _HeatEnds.w) * aside * aside;
}

float HeatSpot(float2 at)
{
    return SAMPLE_TEXTURE2D(_HeatPatches, sampler_HeatPatches, at).r - 0.5;
}

#endif
