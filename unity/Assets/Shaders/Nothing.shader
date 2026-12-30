// Our own version of the game's "(shaders that have no version of ours yet)", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Nothing"
{
    Properties
    {
        // unused; without them Unity warns about every masked picture of the interface, each time with a full call list
        [HideInInspector] _StencilComp ("", Float) = 8
        [HideInInspector] _Stencil ("", Float) = 0
        [HideInInspector] _StencilOp ("", Float) = 0
        [HideInInspector] _StencilWriteMask ("", Float) = 255
        [HideInInspector] _StencilReadMask ("", Float) = 255
        [HideInInspector] _ColorMask ("", Float) = 15
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        float4 vert(float4 p : POSITION) : SV_POSITION { return float4(2, 2, 2, 1); }
        half4 frag() : SV_Target { return 0; }

        ENDHLSL
        Pass
        {
            ZWrite Off ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
