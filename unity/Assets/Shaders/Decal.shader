// Our own version of the game's "Unlit/Special/Decal", written from what its PC program computes. GPL-3.0-or-later.
// Draws a box and paints the picture on whatever stands inside it, found with the depth picture.
Shader "EnaPort/Decal"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _SrcBlend("", Float) = 5
        _DstBlend("", Float) = 10
        _AlphaRemap("Alpha: times x, plus y", Vector) = (1,0,0,0)
        _ProjectionAngleDiscardEnable("", Float) = 0
        _ProjectionAngleDiscardThreshold("", Range(-1,1)) = 0
        _MulAlphaToRGB("Multiply color by alpha", Float) = 0
        _FracUVEnable("", Float) = 0
        _StencilRef("", Float) = 0
        _StencilComp("", Float) = 0
        _ZTest("", Float) = 0
        _Cull("", Float) = 1
        _UnityFogEnable("", Float) = 1
        _SupportOrthographicCamera("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Overlay" "Queue" = "Transparent-499" "DisableBatching" = "True" }
        Pass
        {
            Stencil { Ref [_StencilRef] Comp [_StencilComp] }
            Blend [_SrcBlend] [_DstBlend] ZTest [_ZTest] ZWrite Off Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST, _Color, _AlphaRemap;
            float _MulAlphaToRGB;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct V { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; float3 ray : TEXCOORD1; float3 eye : TEXCOORD2; };      // both in the box's own space
            V vert(float4 pos : POSITION)
            {
                V o; float3 w = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(w); o.screen = ComputeScreenPos(o.pos);
                o.ray = mul((float3x3)UNITY_MATRIX_I_M, w - _WorldSpaceCameraPos); o.eye = TransformWorldToObject(_WorldSpaceCameraPos); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 p = i.eye + i.ray / i.screen.w * LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams);
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, (p.xy + 0.5) * _MainTex_ST.xy + _MainTex_ST.zw) * _Color;
                clip(0.5 - abs(p)); c.a = saturate(c.a * _AlphaRemap.x + _AlphaRemap.y); c.rgb *= lerp(1, c.a, _MulAlphaToRGB); return c;
            }
            ENDHLSL
        }
    }
}
