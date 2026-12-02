#ifndef DROPLANDS_INPUT_INCLUDED
#define DROPLANDS_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
// one material layout for every pass of the DropLands shaders (SRP Batcher)
CBUFFER_START(UnityPerMaterial)
    float4 _BaseColor;
    float4 _BaseMap_ST;
    float _Emission;
    float _FogAmount;
    float _Flash;
    float _OutlineWidth;
    float _OutlineDarkness;
    // DropLands/Ground only
    float4 _SideTint;
    float4 _PatchTint;
    float _TopScale;
    float _SideScale;
    float _SlopeStart;
    float _SlopeEnd;
    float _PatchScale;
    float _PatchAmount;
    float4 _Patch2Tint;
    float4 _MudTint;
    float4 _MudEdge;
    float _Patch2Scale;
    float _Patch2Amount;
    float _MudScale;
    float _MudAmount;
    float _MudTiling;
    float _MudCoverage;
    float _GroundSaturation;
    float _GroundBrightness;
CBUFFER_END
TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
#endif
