// Our own version of the game's "Unlit/[Obsolete]_VertexMultiplied", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/VertexMultiplied"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
        V vert(A v)
        {
            V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw;
        #if VERTEX_SRGB
            o.col = v.col;
        #else
            o.col = pow(max(v.col, 0), 2.2);
        #endif
            return o;
        }
        half4 frag(V i) : SV_Target { half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.col; clip(c.a - 0.01); return c; }

        ENDHLSL
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local VERTEX_SRGB
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma shader_feature_local VERTEX_SRGB
            half4 fragDepth(V i) : SV_Target { frag(i); return 0; }
            ENDHLSL
        }
    }
}
