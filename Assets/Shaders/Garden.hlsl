// What the lawn looks like at any spot. The ground and the grass blades both ask here, so blades
// melt into the ground they grow from.
#ifndef GARDEN_INCLUDED
#define GARDEN_INCLUDED
#include "Party.hlsl"

static const half3 MudWet = half3(0.075, 0.038, 0.017);
static const half3 MudDry = half3(0.175, 0.098, 0.050);

TEXTURE2D(_GroundMud);
SAMPLER(sampler_GroundMud);
float4 _GroundMudArea; // Corner in xy and size in zw.

half3 LawnColor(float2 xz)
{
    float broad = Fbm2(xz * 0.22 + 7.0), patches = Noise2(xz * 1.3), fine = Noise2(xz * 7.0);
    half3 color = lerp(half3(0.085, 0.205, 0.038), half3(0.170, 0.290, 0.055), smoothstep(0.25, 0.7, broad));
    color = lerp(color, half3(0.265, 0.310, 0.090), smoothstep(0.62, 0.9, patches) * 0.5);
    // Faint mowing stripes.
    float stripe = smoothstep(-0.25, 0.25, sin((xz.x * 0.92 + xz.y * 0.38) * 1.75));
    color *= lerp(0.88, 1.08, stripe);
    return color * lerp(0.85, 1.12, fine);
}

// How deep thrown mud lies here: above 0 is mud, with ragged edges.
float ThrownMud(float2 xz)
{
    float2 uv = (xz - _GroundMudArea.xy) / max(_GroundMudArea.zw, 1e-3);
    if (any(uv < 0.0) || any(uv > 1.0)) return -1.0;
    float stored = SAMPLE_TEXTURE2D_LOD(_GroundMud, sampler_GroundMud, uv, 0).r;
    float ragged = (Noise2(xz * 9.0) - 0.5) * 0.7 + (Noise2(xz * 27.0) - 0.5) * 0.35;
    return stored < 0.01 ? -1.0 : stored * 1.6 - 0.6 + ragged;
}
#endif
