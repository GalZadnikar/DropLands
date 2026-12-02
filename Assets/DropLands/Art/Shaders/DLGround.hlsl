#ifndef DROPLANDS_GROUND_INCLUDED
#define DROPLANDS_GROUND_INCLUDED
#include "DLInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "DLCommon.hlsl"

TEXTURE2D(_SideMap);  SAMPLER(sampler_SideMap);
TEXTURE2D(_PatchMap); SAMPLER(sampler_PatchMap);
TEXTURE2D(_Patch2Map); SAMPLER(sampler_Patch2Map);
TEXTURE2D(_MudMap); SAMPLER(sampler_MudMap);

struct GAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct GVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 color : COLOR;
    UNITY_VERTEX_OUTPUT_STEREO
};

GVaryings DLGroundVert(GAttributes v)
{
    GVaryings o = (GVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldDir(v.normalOS, true);
    o.color = v.color;
    return o;
}

float DL_Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float DL_Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(DL_Hash(i), DL_Hash(i + float2(1, 0)), f.x), lerp(DL_Hash(i + float2(0, 1)), DL_Hash(i + float2(1, 1)), f.x), f.y);
}

half4 DLGroundFrag(GVaryings i) : SV_Target
{
    float3 n = normalize(i.normalWS);
    float3 p = i.positionWS;
    // flat parts: the grass texture laid over the world from above, with big soft patches of a second texture
    float2 uvTop = p.xz * _TopScale;
    float3 top = DL_ToHtmlNumbers(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvTop).rgb);
    float patch = DL_Noise(p.xz * _PatchScale) * 0.65 + DL_Noise(p.xz * _PatchScale * 2.7 + 17.3) * 0.35;
    patch = smoothstep(0.42, 0.68, patch) * _PatchAmount;
    float3 other = DL_ToHtmlNumbers(SAMPLE_TEXTURE2D(_PatchMap, sampler_PatchMap, uvTop * 0.83 + 0.31).rgb) * _PatchTint.rgb;
    top = lerp(top, other, patch);
    // second patches: darker, lusher grass in their own soft blobs
    float p2 = DL_Noise(p.xz * _Patch2Scale + 41.7) * 0.6 + DL_Noise(p.xz * _Patch2Scale * 3.1 - 9.2) * 0.4;
    p2 = smoothstep(0.5, 0.72, p2) * _Patch2Amount;
    float3 lush = DL_ToHtmlNumbers(SAMPLE_TEXTURE2D(_Patch2Map, sampler_Patch2Map, uvTop * 1.13 + 0.57).rgb) * _Patch2Tint.rgb;
    top = lerp(top, lush, p2);
    // mud: irregular brown spots with a darker, trodden rim around them
    float m = DL_Noise(p.xz * _MudScale + 73.1) * 0.55 + DL_Noise(p.xz * _MudScale * 2.3 - 31.7) * 0.3 + DL_Noise(p.xz * _MudScale * 7.1 + 5.3) * 0.15;
    float th = lerp(0.82, 0.55, _MudCoverage);
    float mud = smoothstep(th, th + 0.025, m) * _MudAmount;
    float rim = smoothstep(th - 0.06, th, m) * (1.0 - mud) * _MudAmount * _MudEdge.a;
    float3 mudCol = DL_ToHtmlNumbers(SAMPLE_TEXTURE2D(_MudMap, sampler_MudMap, uvTop * _MudTiling + 0.19).rgb) * _MudTint.rgb;
    top = lerp(top, top * _MudEdge.rgb, rim);
    top = lerp(top, mudCol, mud);
    // steep parts (cliffs, ramp sides): the side texture, laid on from the side the face looks at
    float side = 1.0 - smoothstep(_SlopeStart, _SlopeEnd, n.y);
    float2 uvSide = (abs(n.x) > abs(n.z) ? p.zy : p.xy) * _SideScale;
    float3 sideCol = DL_ToHtmlNumbers(SAMPLE_TEXTURE2D(_SideMap, sampler_SideMap, uvSide).rgb) * _SideTint.rgb;
    float3 col = lerp(top, sideCol, side) * i.color.rgb * DL_ToHtmlNumbers(_BaseColor.rgb);
    float lum = dot(col, float3(0.299, 0.587, 0.114));
    col = lerp(lum.xxx, col, _GroundSaturation) * _GroundBrightness;
    float atten = 1.0;
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    atten = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
    #endif
    float3 viewDir = normalize(_WorldSpaceCameraPos - p);
    float3 c = DL_Shade(col, n, _Emission, p, _FogAmount, atten, viewDir);
    return half4(DL_ToOutput(c), 1);
}
#endif
