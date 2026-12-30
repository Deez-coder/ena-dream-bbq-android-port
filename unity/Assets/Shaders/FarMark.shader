// For the far sky drawn straight into the 3D picture (FarSky.cs): pass 0 marks every pixel where the level drew nothing solid (stencil bit 128), the far things are drawn only there, pass 1 takes the mark and their depth away again. GPL-3.0-or-later.
Shader "EnaPort/FarMark"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 vert(uint n : SV_VertexID) : SV_POSITION { return float4(n == 1 ? 3 : -1, n == 2 ? 3 : -1, UNITY_RAW_FAR_CLIP_VALUE, 1); }
        half4 frag() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            ColorMask 0 ZWrite Off ZTest LEqual Cull Off
            Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Always Pass Replace ZFail Zero }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            ColorMask 0 ZWrite On ZTest Always Cull Off
            Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Equal Pass Zero }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
