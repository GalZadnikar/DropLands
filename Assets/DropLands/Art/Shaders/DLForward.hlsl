#ifndef DROPLANDS_FORWARD_INCLUDED
#define DROPLANDS_FORWARD_INCLUDED
#include "DLInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "DLCommon.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 color : COLOR;
    float2 uv : TEXCOORD2;
    float emit : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings DLVert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldDir(v.normalOS, true); // like the HTML shader: mat3(M) * n
    #if defined(_DL_VERTEXCOLOR)
    o.color = v.color;
    #else
    o.color = float4(1, 1, 1, 1);
    #endif
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
    o.emit = v.uv1.x;
    return o;
}

half4 DLFrag(Varyings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    float3 n = normalize(i.normalWS);
    #if defined(_DL_FLAT)
    float3 fn = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)));
    n = dot(fn, n) < 0.0 ? -fn : fn;
    #endif
    float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    float3 col = i.color.rgb * DL_ToHtmlNumbers(_BaseColor.rgb) * DL_ToHtmlNumbers(tex.rgb);
    float a = i.color.a * _BaseColor.a * tex.a;
    float atten = 1.0;
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    atten = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
    #endif
    float3 viewDir = normalize(_WorldSpaceCameraPos - i.positionWS);
    float3 c = DL_Shade(col, n, i.emit + _Emission + _Flash, i.positionWS, _FogAmount, atten, viewDir);
    return half4(DL_ToOutput(c), a);
}
#endif
