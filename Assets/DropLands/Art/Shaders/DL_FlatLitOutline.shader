// DropLands/FlatLitOutline: DropLands/FlatLit plus a soft dark outline (characters, loot). Width and darkness come
// from the VisualTheme, multiplied by this material's own values.
Shader "DropLands/FlatLitOutline"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BaseMap ("Texture (optional)", 2D) = "white" {}
        _Emission ("Glow (HTML emissive)", Float) = 0
        _FogAmount ("Fog amount", Range(0, 1)) = 1
        [Toggle(_DL_FLAT)] _Flat ("Faceted (flat normals from the surface)", Float) = 0
        [Toggle(_DL_VERTEXCOLOR)] _UseVertexColor ("Use vertex colours", Float) = 1
        [HideInInspector] _Flash ("Hit flash", Float) = 0
        [Header(Outline)]
        _OutlineWidth ("Outline width (x theme)", Range(0, 4)) = 1
        _OutlineDarkness ("Outline darkness (x theme)", Range(0, 2)) = 1
        [Header(Blending)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _OffsetFactor ("Depth offset factor", Float) = 0
        _OffsetUnits ("Depth offset units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "DropLandsForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]
            Offset [_OffsetFactor], [_OffsetUnits]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DLVert
            #pragma fragment DLFrag
            #pragma shader_feature_local _DL_FLAT
            #pragma shader_feature_local _DL_VERTEXCOLOR
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include "DLForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DLDepthVert
            #pragma fragment DLDepthFrag
            #pragma multi_compile_instancing
            #include "DLShadow.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DropLandsOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DLOutlineVert
            #pragma fragment DLOutlineFrag
            #pragma shader_feature_local _DL_VERTEXCOLOR
            #pragma multi_compile_instancing
            #include "DLOutline.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
