// Our own version of the game's "Shader Graphs/Depth Fog", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/DepthFog"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (1,1,1,1)
        Vector1_9404a93b322344479523b6fa2ef138e8("Transparency depth", Float) = 1
        Vector1_00dfbf2050824d94ad0c4814c1093f32("Color depth", Float) = 16
        Color_925a631b7412455bb9dbf8fe8d222a94("Color 1", Color) = (1,1,1,1)
        Color_cff4132f36a146e89d8e4aba435a068b("Color 2", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color, Color_925a631b7412455bb9dbf8fe8d222a94, Color_cff4132f36a146e89d8e4aba435a068b;
        float Vector1_9404a93b322344479523b6fa2ef138e8, Vector1_00dfbf2050824d94ad0c4814c1093f32;
        CBUFFER_END
        struct A { float4 pos : POSITION; };
        struct V { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; };
        V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.screen = ComputeScreenPos(o.pos); return o; }
        half4 frag(V i) : SV_Target
        {
            float d = DepthBehind(i.screen);
            return half4(lerp(Color_925a631b7412455bb9dbf8fe8d222a94.rgb, Color_cff4132f36a146e89d8e4aba435a068b.rgb, saturate(d / Vector1_00dfbf2050824d94ad0c4814c1093f32)) * _Color.rgb, saturate(d / Vector1_9404a93b322344479523b6fa2ef138e8) * _Color.a);
        }

        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
