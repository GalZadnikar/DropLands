// DropLands/Ground: textured terrain for the DropLands look. The top texture is laid over the world from above
// (no UVs needed, so it works on the generated valley floor and plateaus), big soft patches of a second texture break
// up the repetition, and steep faces (cliffs) get the side texture. Vertex colours tint it (the theme's zone colours),
// and it takes the theme's toon shading, sun shadows and fog like every DropLands material.
Shader "DropLands/Ground"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BaseMap ("Top texture (grass)", 2D) = "white" {}
        _TopScale ("Top tiling (tiles per metre)", Float) = 0.12
        [Header(Patches)]
        _PatchMap ("Patch texture (second grass / dirt)", 2D) = "white" {}
        _PatchTint ("Patch tint", Color) = (1,1,1,1)
        _PatchScale ("Patch size (smaller = bigger patches)", Float) = 0.035
        _PatchAmount ("Patch amount", Range(0, 1)) = 0.6
        [Header(Second patches (darker lush grass))]
        _Patch2Map ("Patch 2 texture", 2D) = "white" {}
        _Patch2Tint ("Patch 2 tint", Color) = (1,1,1,1)
        _Patch2Scale ("Patch 2 size (smaller = bigger)", Float) = 0.05
        _Patch2Amount ("Patch 2 amount", Range(0, 1)) = 0
        [Header(Mud spots)]
        _MudMap ("Mud texture", 2D) = "white" {}
        _MudTint ("Mud tint", Color) = (1,1,1,1)
        _MudTiling ("Mud texture tiling (x top tiling)", Float) = 1.4
        _MudScale ("Mud spot size (smaller = bigger)", Float) = 0.07
        _MudAmount ("Mud amount", Range(0, 1)) = 0
        _MudCoverage ("Mud coverage (how many spots)", Range(0, 1)) = 0.3
        _MudEdge ("Mud rim colour (rgb multiply, a strength)", Color) = (0.7, 0.75, 0.55, 0.6)
        [Header(Grading (separates the ground from trees))]
        _GroundSaturation ("Saturation", Range(0, 1.5)) = 1
        _GroundBrightness ("Brightness", Range(0.5, 1.5)) = 1
        [Header(Steep faces)]
        _SideMap ("Side texture (cliffs)", 2D) = "white" {}
        _SideTint ("Side tint", Color) = (1,1,1,1)
        _SideScale ("Side tiling (tiles per metre)", Float) = 0.15
        _SlopeStart ("Slope: all side below (normal y)", Range(0, 1)) = 0.45
        _SlopeEnd ("Slope: all top above (normal y)", Range(0, 1)) = 0.7
        [Header(Other)]
        _Emission ("Glow", Float) = 0
        _FogAmount ("Fog amount", Range(0, 1)) = 1
        [HideInInspector] _Flash ("Hit flash", Float) = 0
        [HideInInspector] _OutlineWidth ("Outline width", Float) = 0
        [HideInInspector] _OutlineDarkness ("Outline darkness", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "DropLandsForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DLGroundVert
            #pragma fragment DLGroundFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include "DLGround.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DLShadowVert
            #pragma fragment DLShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "DLShadow.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DLDepthVert
            #pragma fragment DLDepthFrag
            #pragma multi_compile_instancing
            #include "DLShadow.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
