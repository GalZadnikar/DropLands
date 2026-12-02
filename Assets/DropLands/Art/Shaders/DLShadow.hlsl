#ifndef DROPLANDS_SHADOW_INCLUDED
#define DROPLANDS_SHADOW_INCLUDED
#include "DLInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct ShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct ShadowVaryings { float4 positionCS : SV_POSITION; };

ShadowVaryings DLShadowVert(ShadowAttributes v)
{
    ShadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDir = normalize(_LightPosition - positionWS);
    #else
    float3 lightDir = _LightDirection;
    #endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
    #if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
    #else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    o.positionCS = positionCS;
    return o;
}

half4 DLShadowFrag(ShadowVaryings i) : SV_Target { return 0; }

struct DepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct DepthVaryings { float4 positionCS : SV_POSITION; };
DepthVaryings DLDepthVert(DepthAttributes v) { DepthVaryings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
half DLDepthFrag(DepthVaryings i) : SV_Target { return 0; }
#endif
