// Our own version of the game's "Unlit/[Obsolete] HDR_Color", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/HdrColor"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _Intensity("Intensity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST, _Color;
        float _Intensity;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; };      // z = what the fog leaves
        V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = float3(v.uv * _MainTex_ST.xy + _MainTex_ST.zw, FogLeft(o.pos.z)); return o; }
        half4 frag(V i) : SV_Target
        {
            half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy) * _Color * _Intensity;
        #if FOG_EXP2
            c.rgb = lerp(unity_FogColor.rgb, c.rgb, i.uv.z);
        #endif
            return c;
        }

        ENDHLSL
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ FOG_EXP2
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            half4 fragDepth(V i) : SV_Target { frag(i); return 0; }
            ENDHLSL
        }
    }
}
