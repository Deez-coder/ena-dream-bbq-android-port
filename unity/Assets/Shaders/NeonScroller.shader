// Our own version of the game's "Shader Graphs/NeonScroller", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/NeonScroller"
{
    Properties
    {
        _MainTex("Shape (alpha)", 2D) = "white" {}
        _NeonTex("Light", 2D) = "black" {}
        _Speed("Speed", Float) = 1
        _Hue("Hue offset", Range(0,1)) = 0
        _Intensity("Intensity", Range(0,30)) = 1
        _Offset("Offset", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Offset; float _Speed, _Hue, _Intensity;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_NeonTex); SAMPLER(sampler_NeonTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
        V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv; o.uv2 = v.uv2 + _Offset.xy + float2(_Time.y * _Speed * 0.4, 0); return o; }
        float Shape(float2 uv) { float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a; clip(a - 0.1); return a; }
        half4 frag(V i) : SV_Target
        {
            float a = Shape(i.uv); float3 c = SAMPLE_TEXTURE2D(_NeonTex, sampler_NeonTex, i.uv2).rgb;
            // turns the hue
            float4 p = c.g >= c.b ? float4(c.gb, 0, -1 / 3.0) : float4(c.bg, -1, 2 / 3.0), q = c.r >= p.x ? float4(c.r, p.yzx) : float4(p.xyw, c.r);
            float range = q.x - min(q.w, q.y), hue = abs(q.z + (q.w - q.y) / (6 * range + 1e-10)) + _Hue; hue = hue < 0 ? hue + 1 : hue > 1 ? hue - 1 : hue;
            float top = range == 0 ? q.x : q.x + 1e-10; float3 k = saturate(abs(frac(hue + float3(1, 2 / 3.0, 1 / 3.0)) * 6 - 3) - 1);
            return half4(top * lerp(1, k, range / (q.x + 1e-10)) * _Intensity, a);
        }
        half4 none(V i) : SV_Target { Shape(i.uv); return 0; }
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
            V shadow(A v) { V o = vert(v); o.pos = ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); return o; }
            ENDHLSL
        }
    }
}
