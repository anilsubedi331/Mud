// The light, sky and air that everything at the party shares. Because every shader uses this one
// file, the grass, the people and the mud all sit in the same warm late-afternoon sun.
#ifndef PARTY_INCLUDED
#define PARTY_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

static const half3 SkyTop = half3(0.10, 0.30, 0.68);
static const half3 SkyMiddle = half3(0.30, 0.58, 0.88);
static const half3 SkyHorizon = half3(0.84, 0.86, 0.80);
static const half3 LightAbove = half3(0.50, 0.62, 0.86);
static const half3 LightAround = half3(0.58, 0.55, 0.52);
static const half3 LightBelow = half3(0.30, 0.30, 0.17);

float Hash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float Noise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
             lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
             lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y),
        f.z);
}

float Hash2(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
}

float Fbm2(float2 p)
{
    float sum = 0.0, size = 0.5;
    for (int i = 0; i < 5; i++)
    {
        sum += Noise2(p) * size;
        p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p);
        size *= 0.5;
    }
    return sum;
}

// The sky without its clouds, which also tints reflections and distant haze.
half3 SkyColor(float3 direction, half3 sunColor, float3 sunDirection)
{
    float height = saturate(direction.y);
    half3 sky = lerp(SkyMiddle, SkyTop, smoothstep(0.1, 0.8, height));
    sky = lerp(SkyHorizon, sky, smoothstep(-0.02, 0.32, height));
    float towardsSun = saturate(dot(direction, sunDirection));
    sky += sunColor * (pow(towardsSun, 6.0) * 0.05 + pow(towardsSun, 48.0) * 0.12);
    return sky;
}

half3 AmbientLight(half3 normal)
{
    half3 around = lerp(LightAround, LightAbove, saturate(normal.y));
    return lerp(around, LightBelow, saturate(-normal.y));
}

half3 AddHaze(half3 color, float3 positionWS)
{
    float3 toPoint = positionWS - _WorldSpaceCameraPos;
    float distance = length(toPoint);
    float haze = 1.0 - exp(-max(0.0, distance - 22.0) * 0.0065);
    Light sun = GetMainLight();
    float3 direction = toPoint / max(distance, 1e-3);
    direction.y = max(direction.y, 0.03);
    return lerp(color, SkyColor(normalize(direction), sun.color, sun.direction), haze * 0.8);
}

struct PartySurface
{
    half3 albedo;
    half3 normal;
    half smoothness;
    half openness;     // 0 in deep creases, 1 in the open
    half3 glow;        // Colour of light that soaks through, such as skin and leaves
    half fuzz;         // Soft bright edge, as on cotton
    half reflection;
};

// Takes the sun's shadow from a chosen spot, which is usually the surface itself.
half3 LightSurface(PartySurface s, float3 positionWS, float3 shadowSpot)
{
    half3 view = GetWorldSpaceNormalizeViewDir(positionWS);
    Light sun = GetMainLight(TransformWorldToShadowCoord(shadowSpot), shadowSpot, half4(1, 1, 1, 1));
    half shadow = sun.shadowAttenuation;
    half openness = s.openness;

    half facing = dot(s.normal, sun.direction);
    half lit = saturate(facing);
    // Light bleeds a little way past the edge of the shadow in the glow colour.
    half3 soak = s.glow * (saturate((facing + 0.45) / 1.45) - lit) * 0.9;
    half3 direct = sun.color * shadow * (lit * lerp(0.75, 1.0, openness) + soak);

    half3 halfway = SafeNormalize(sun.direction + view);
    half roughness = max(1.0 - s.smoothness, 0.045);
    roughness *= roughness;
    half nh = saturate(dot(s.normal, halfway));
    half spread = nh * nh * (roughness * roughness - 1.0) + 1.0001;
    half vh = saturate(dot(view, halfway));
    half sheen = roughness * roughness / (spread * spread * max(0.1, vh * vh) * (roughness * 4.0 + 2.0));
    half3 highlight = sun.color * shadow * lit * min(sheen, 40.0) * 0.04;

    half nv = saturate(dot(s.normal, view));
    half fresnel = pow(1.0 - nv, 5.0);
    float3 bounce = reflect(-view, s.normal);
    half3 mirrored = SkyColor(bounce, sun.color, sun.direction) * lerp(0.4, 1.0, saturate(bounce.y * 3.0 + 0.5));
    half mirror = (0.04 + fresnel * 0.96 * s.smoothness * s.smoothness) * s.reflection * openness;

    half3 color = s.albedo * (direct + AmbientLight(s.normal) * openness);
    color += s.fuzz * pow(1.0 - nv, 3.0) * AmbientLight(s.normal) * openness * s.albedo;
    color = lerp(color, mirrored, saturate(mirror)) + highlight;
    return AddHaze(color, positionWS);
}

half3 LightSurface(PartySurface s, float3 positionWS, float4 positionCS)
{
    #if defined(_SCREEN_SPACE_OCCLUSION)
        s.openness *= SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
    #endif
    return LightSurface(s, positionWS, positionWS);
}

// ---------------------------------------------------------------- Shadows and depth

float3 _LightDirection;
float3 _LightPosition;

float4 ShadowPosition(float3 positionWS, float3 normalWS)
{
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 lightDirection = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirection = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
}
#endif
