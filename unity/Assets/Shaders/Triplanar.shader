// Our own version of the game's "Unlit/TilingTriplanarTexture", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Triplanar"
{
    Properties
    {
        _MainTex("Texture", 2D) = "black" {}
        _TriplanarTex("Texture from three sides", 2D) = "black" {}
        _OverlayTex("Second texture from three sides", 2D) = "black" {}
        _OverlayStrength("Second texture's strength", Range(0,1)) = 1
        _YStrength("Strength from above", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" } LOD 100
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST, _TriplanarTex_ST; float _OverlayStrength, _YStrength;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_TriplanarTex); SAMPLER(sampler_TriplanarTex); TEXTURE2D(_OverlayTex); SAMPLER(sampler_OverlayTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float3 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float2 uv : TEXCOORD1; float3 normal : TEXCOORD2; float3 col : COLOR; };
        V vert(A v)
        {
            V o; o.at = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.at); o.uv = TRANSFORM_TEX(v.uv, _MainTex);
            o.normal = normalize(mul((float3x3)GetObjectToWorldMatrix(), v.normal)); o.col = pow(max(v.col, 0), 2.2); return o;
        }
        half4 frag(V i) : SV_Target
        {
            float2 z = frac(TRANSFORM_TEX(i.at.xy, _TriplanarTex)), x = frac(TRANSFORM_TEX(i.at.zy, _TriplanarTex)), y = frac(TRANSFORM_TEX(i.at.xz, _TriplanarTex)); float3 w = abs(i.normal); w.y *= _YStrength;
            float4 c = SAMPLE_TEXTURE2D(_TriplanarTex, sampler_TriplanarTex, z) * w.z + SAMPLE_TEXTURE2D(_TriplanarTex, sampler_TriplanarTex, x) * w.x + SAMPLE_TEXTURE2D(_TriplanarTex, sampler_TriplanarTex, y) * w.y + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            float3 over = SAMPLE_TEXTURE2D(_OverlayTex, sampler_OverlayTex, z).rgb * w.z + SAMPLE_TEXTURE2D(_OverlayTex, sampler_OverlayTex, x).rgb * w.x + SAMPLE_TEXTURE2D(_OverlayTex, sampler_OverlayTex, y).rgb * w.y;
            return half4(saturate(c.rgb + over * _OverlayStrength) * i.col, c.a);
        }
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
            #pragma vertex vertDepth
            #pragma fragment none
            float4 vertDepth(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 none() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
