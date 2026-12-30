// Our own version of the game's "Shader Graphs/lines_theodora", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Lines"
{
    Properties
    {
        _SampleTexture2D_7052fff333a840ac9280610a96a909b0_Texture_1("Colours", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            TEXTURE2D(_SampleTexture2D_7052fff333a840ac9280610a96a909b0_Texture_1); SAMPLER(sampler_SampleTexture2D_7052fff333a840ac9280610a96a909b0_Texture_1);
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float4 tangent : TEXCOORD3; };
            V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.uv = v.uv; o.normal = TransformObjectToWorldNormal(v.normal); o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w); return o; }
            half4 frag(V i) : SV_Target
            {
                // bends the surface by noise, then draws thin moving lines across the bent direction
                float h = GradientNoise(i.uv + 2.4, 2.46), t = _Time.y * 0.01; float3 n = normalize(i.normal), dx = ddx(i.world), dy = ddy(i.world), up = cross(dy, n);
                float d = dot(dx, up); n = normalize(n - 0.2 * (up * ddx(h) + cross(n, dx) * ddy(h)) * (d < 0 ? -1 : 1) / max(abs(d), 1e-12));
                float2 p = n.xy + i.uv; float across = 1 - 2 * t + p.x - p.y, wide = max(max(abs(ddx(i.uv.x)), abs(ddy(i.uv.y))), 1e-6), band = fmod((1 - across) * 29.702971, 1);
                float ink = saturate((smoothstep(0, 1, saturate((band * 1.01 - 0.98) * 50)) - 0.23 * wide) / wide);
                return half4(SAMPLE_TEXTURE2D(_SampleTexture2D_7052fff333a840ac9280610a96a909b0_Texture_1, sampler_SampleTexture2D_7052fff333a840ac9280610a96a909b0_Texture_1, float2((across + 1) * 0.5, 0.5)).rgb * ink, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
