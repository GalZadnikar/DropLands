#ifndef DROPLANDS_COMMON_INCLUDED
#define DROPLANDS_COMMON_INCLUDED

// The HTML prototype's renderer (app/src/engine/renderer.js) plus an optional toon layer for the mobile look.
// With the theme's toon amount, shadow strength and rim at 0 the result is the HTML game exactly: flat-shaded, one
// sun, a hemisphere ambient, smoothstep distance fog and the HTML "emissive" number. All maths runs on the HTML
// game's own colour numbers (sRGB numbers); in Linear projects the result is converted back.

float4 _DL_LightDir;     // xyz: direction TO the sun (world)
float4 _DL_LightColor;   // rgb: sun colour x intensity
float4 _DL_AmbGround;
float4 _DL_AmbSky;
float4 _DL_FogColor;
float4 _DL_FogRange;     // x: fog start, y: fog end (m from the camera)
float4 _DL_Toon;         // x: toon amount 0..1, y: ramp threshold, z: ramp smoothing, w: real-time shadow strength
float4 _DL_Rim;          // rgb: rim colour, a: rim strength
float4 _DL_RimShape;     // x: rim min, y: rim max, z: saturation boost in shade, w: shadow tint amount
float4 _DL_ShadowTint;   // rgb: colour multiplied into shaded parts (cool, saturated shadows)

float3 DL_LinearToSrgb(float3 c)
{
    c = max(c, 0.0);
    float3 lo = c * 12.92;
    float3 hi = 1.055 * pow(max(c, 0.0031308), 1.0 / 2.4) - 0.055;
    return lerp(hi, lo, step(c, 0.0031308));
}

float3 DL_SrgbToLinear(float3 c)
{
    c = max(c, 0.0);
    float3 lo = c / 12.92;
    float3 hi = pow((c + 0.055) / 1.055, 2.4);
    return lerp(hi, lo, step(c, 0.04045));
}

float3 DL_ToHtmlNumbers(float3 c)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    return DL_LinearToSrgb(c);
#endif
}

float3 DL_ToOutput(float3 c)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    return DL_SrgbToLinear(c);
#endif
}

// col: surface colour; n: normal; emit: HTML emissive; atten: real-time shadow (1 = lit); viewDir: to the camera
float3 DL_Shade(float3 col, float3 n, float emit, float3 positionWS, float fogAmount, float atten, float3 viewDir)
{
    float ndl = dot(n, _DL_LightDir.xyz);
    float d = max(ndl, 0.0);
    // toon: a soft step instead of the smooth falloff
    float ramp = smoothstep(_DL_Toon.y - _DL_Toon.z, _DL_Toon.y + _DL_Toon.z, ndl);
    d = lerp(d, ramp, _DL_Toon.x);
    d *= lerp(1.0, atten, _DL_Toon.w);
    float hemi = 0.5 + 0.5 * n.y;
    float3 amb = lerp(_DL_AmbGround.rgb, _DL_AmbSky.rgb, hemi);
    // shaded parts: a little more saturated and tinted cool, instead of going grey
    float shade = 1.0 - d;
    float lum = dot(col, float3(0.299, 0.587, 0.114));
    float3 c = lerp(lum.xxx, col, 1.0 + _DL_RimShape.z * shade);
    amb *= lerp(float3(1, 1, 1), _DL_ShadowTint.rgb, _DL_RimShape.w * shade);
    float3 lit = c * (amb + d * _DL_LightColor.rgb);
    // rim light: a soft bright edge (cute, toy-like), stronger on the lit side
    float fres = 1.0 - saturate(dot(n, viewDir));
    float rim = smoothstep(_DL_RimShape.x, _DL_RimShape.y, fres) * _DL_Rim.a * (0.35 + 0.65 * d) * (1.0 - smoothstep(0.5, 0.9, n.y)); // not on the ground or flat tops
    lit += _DL_Rim.rgb * rim;
    float em = emit;
    float fogK = fogAmount;
    if (em >= 8.0) { em -= 8.0; fogK *= 0.2; } // emissive + 8: sees through most of the fog (aim pin and arc, beacons)
    lit = lerp(lit, col, saturate(em)) + col * max(em - 1.0, 0.0);
    float f = smoothstep(_DL_FogRange.x, _DL_FogRange.y, distance(positionWS, _WorldSpaceCameraPos)) * fogK;
    return lerp(lit, _DL_FogColor.rgb, f);
}

#endif
