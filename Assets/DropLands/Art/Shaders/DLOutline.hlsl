#ifndef DROPLANDS_OUTLINE_INCLUDED
#define DROPLANDS_OUTLINE_INCLUDED
#include "DLInput.hlsl"
#include "DLCommon.hlsl"

// Inverted-hull outline: the back faces pushed out along a smoothed normal (baked in UV3 so faceted meshes don't
// crack), a constant width on screen, coloured as a dark version of the surface (softer than black).
float4 _DL_Outline; // x: width (in 1/1000 of the screen height), y: darkness 0..1 (global defaults, x the material's)

struct OAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float4 smoothN : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct OVaryings { float4 positionCS : SV_POSITION; float4 color : COLOR; float3 positionWS : TEXCOORD0; };

OVaryings DLOutlineVert(OAttributes v)
{
    OVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 nOS = dot(v.smoothN.xyz, v.smoothN.xyz) > 0.01 ? v.smoothN.xyz : v.normalOS;
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    // Grow the hull in 3D (view space) along the smoothed normal, scaled by distance so the line keeps a constant
    // width on screen. A real 3D offset keeps every hull face pointing the same way (pushing each vertex a fixed
    // number of pixels flips edge-on faces and the line breaks into dashes).
    float3 posVS = TransformWorldToView(positionWS);
    float3 nVS = TransformWorldToViewDir(TransformObjectToWorldDir(nOS, true), true);
    float worldPerScreenHeight = 2.0 * max(-posVS.z, 0.01) / abs(UNITY_MATRIX_P[1][1]); // abs: y-flipped into textures
    posVS += nVS * (_DL_Outline.x * _OutlineWidth) * 0.001 * worldPerScreenHeight;
    float4 positionCS = TransformWViewToHClip(posVS);
    o.positionCS = positionCS;
    o.positionWS = positionWS;
    #if defined(_DL_VERTEXCOLOR)
    o.color = v.color;
    #else
    o.color = float4(1, 1, 1, 1);
    #endif
    return o;
}

half4 DLOutlineFrag(OVaryings i) : SV_Target
{
    float3 col = i.color.rgb * DL_ToHtmlNumbers(_BaseColor.rgb);
    float k = saturate(_DL_Outline.y * _OutlineDarkness);
    col = col * (1.0 - k) * float3(0.85, 0.8, 0.95);
    float f = smoothstep(_DL_FogRange.x, _DL_FogRange.y, distance(i.positionWS, _WorldSpaceCameraPos));
    col = lerp(col, _DL_FogColor.rgb, f);
    return half4(DL_ToOutput(col), 1);
}
#endif
