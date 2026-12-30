// Our own version of the game's "Stencil/Stencil_View", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/HoleMask"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
        half4 frag() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Stencil { Ref 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
