// Our own version of the game's "Unlit/Hub/NeonWall", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/NeonWall"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _NeonTex("Neon", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "black" {}
        _Color("Color", Color) = (1,1,1,1)
        _Intensity("Intensity", Float) = 1
        _Speed("Speed", Float) = 0.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST, _MainTex_TexelSize, _Color;
        float _Intensity, _Speed;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_NeonTex); SAMPLER(sampler_NeonTex); TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 col : COLOR; };
        V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = float4(v.uv, v.uv2) * _MainTex_ST.xyxy + _MainTex_ST.zwzw; o.col = pow(max(v.col, 0), 2.2); return o; }
        half4 frag(V i) : SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(i.uv.xy, _MainTex_TexelSize)) * i.col * _Color;
            float3 neon = SAMPLE_TEXTURE2D(_NeonTex, sampler_NeonTex, i.uv.zw + float2(_Time.x * _Speed, 0)).rgb * _Intensity;
            return half4(lerp(c.rgb, neon, SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv.xy).rgb), c.a);
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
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
