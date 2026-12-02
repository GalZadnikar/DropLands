// DropLands/FlatLitInstanced: the immediate-mode effects (particles, rings, decals, the aim guide, slingshot bands,
// blob shadows...), drawn the way the HTML renderer drew them: one primitive mesh, many instances, each with its
// own colour (rgba) and emissive number. Used by DLDraw only.
Shader "DropLands/FlatLitInstanced"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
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
            ZTest [_ZTest]
            Cull [_Cull]
            Offset [_OffsetFactor], [_OffsetUnits]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DLCommon.hlsl"

            UNITY_INSTANCING_BUFFER_START(DLProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _InstEmit)
            UNITY_INSTANCING_BUFFER_END(DLProps)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
                float emit : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 ic = UNITY_ACCESS_INSTANCED_PROP(DLProps, _InstColor);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldDir(v.normalOS, true);
                o.color = float4(v.color.rgb * ic.rgb, ic.a);
                o.emit = UNITY_ACCESS_INSTANCED_PROP(DLProps, _InstEmit) + v.uv1.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 nn = normalize(i.normalWS);
                float3 c = DL_Shade(i.color.rgb, nn, i.emit, i.positionWS, 1.0, 1.0, nn); // effects: no rim light
                return half4(DL_ToOutput(c), i.color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
