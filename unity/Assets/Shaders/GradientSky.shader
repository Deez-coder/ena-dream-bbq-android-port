// Our own version of the game's "Shader Graphs/GradientSky", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/GradientSky"
{
    Properties
    {
        Color_9fa211859e2a4c75861d928cc473af40("Sky", Color) = (0,0.95,1,0)
        Color_1("Ground", Color) = (0.236,0.074,0,0)
        Vector1_68d78af47ea14a53b27bef6648385147("Ground level", Float) = 1
        Vector1_703b13b9236f46cca216585cbccdd017("Edge 1", Float) = 0
        Vector1_1("Edge 2", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 Color_9fa211859e2a4c75861d928cc473af40, Color_1;
        float Vector1_68d78af47ea14a53b27bef6648385147, Vector1_703b13b9236f46cca216585cbccdd017, Vector1_1;
        CBUFFER_END
        struct A { float4 pos : POSITION; };
        struct V { float4 pos : SV_POSITION; float3 view : TEXCOORD0; };
        V vert(A v) { V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.view = _WorldSpaceCameraPos - w; return o; }
        half4 frag(V i) : SV_Target
        {
            float h = saturate(normalize(i.view).y + Vector1_68d78af47ea14a53b27bef6648385147);
            return half4(lerp(Color_9fa211859e2a4c75861d928cc473af40.rgb, Color_1.rgb, smoothstep(Vector1_703b13b9236f46cca216585cbccdd017, Vector1_1, h)), 1);
        }

        ENDHLSL
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            half4 fragDepth(V i) : SV_Target { frag(i); return 0; }
            ENDHLSL
        }
    }
}
