// Our own version of the game's "Shader Graphs/SimplePulsating", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/SimplePulsating"
{
    Properties
    {
        _Magnitude("Magnitude", Float) = 0.5
        _Noise_Scale("Noise scale", Float) = 4
        _Speed("Speed", Float) = 0.25
        [NoScaleOffset] _MainTex("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_TexelSize;
        float _Magnitude, _Noise_Scale, _Speed;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float4 col : COLOR; };
        // every point moves out along its normal by three noises multiplied, as far as the vertex alpha lets it
        float3 Moved(A v)
        {
            float3 p = TransformObjectToWorld(v.pos.xyz) + _Time.y * _Speed;
            return v.pos.xyz + v.normal * (GradientNoise(p.xy, _Noise_Scale) * GradientNoise(p.xz, _Noise_Scale) * GradientNoise(p.yz, _Noise_Scale) * _Magnitude * min(pow(max(v.col.a, 0), 2.2), 1));
        }
        V vert(A v) { V o; o.world = TransformObjectToWorld(Moved(v)); o.pos = TransformWorldToHClip(o.world); o.uv = v.uv; o.col = v.col; return o; }
        half4 frag(V i) : SV_Target { return half4(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(i.uv, _MainTex_TexelSize)).rgb * min(pow(max(i.col.rgb, 0), 2.2), 1), 1); }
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
            V shadow(A v) { V o = vert(v); o.pos = ShadowPos(o.world, TransformObjectToWorldNormal(v.normal)); return o; }
            ENDHLSL
        }
    }
}
