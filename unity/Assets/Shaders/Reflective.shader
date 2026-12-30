// Our own version of the game's "Unlit/Unlit_Reflective", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Reflective"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _ScrollSpeed("Scroll", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST, _MainTex_TexelSize, _Color, _ScrollSpeed;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 col : COLOR; };
        V vert(A v)
        {
            V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw + _Time.x * _ScrollSpeed.xy;
        #if VERTEX_SRGB
            o.col = v.col.rgb;
        #else
            o.col = pow(max(v.col.rgb, 0), 2.2);
        #endif
            return o;
        }
        half4 frag(V i) : SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(i.uv, _MainTex_TexelSize)) * _Color;
        #if _VERTEX_MULTIPLY
            c.rgb *= i.col;
        #endif
            return c;
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local VERTEX_SRGB
            #pragma shader_feature_local _ _VERTEX_NONE _VERTEX_MULTIPLY
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment none
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #include "EnaShadow.hlsl"
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
