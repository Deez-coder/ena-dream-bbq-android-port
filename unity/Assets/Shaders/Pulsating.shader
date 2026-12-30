// Our own version of the game's "Shader Graphs/Pulsating", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Pulsating"
{
    Properties
    {
        _Magnitude("Magnitude", Float) = 0.5
        _Noise_Scale("Noise scale", Float) = 4
        _Speed("Speed", Float) = 0.25
        _MainTex("Texture", 2D) = "white" {}
        _CastShadows("", Float) = 1
        _Surface("", Float) = 0
        _Blend("", Float) = 0
        _AlphaClip("", Float) = 0
        _SrcBlend("", Float) = 1
        _DstBlend("", Float) = 0
        _ZWrite("", Float) = 1
        _ZWriteControl("", Float) = 0
        _ZTest("", Float) = 4
        _Cull("", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_TexelSize, _MainTex_ST;
        float _Magnitude, _Noise_Scale, _Speed;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float4 col : COLOR; };
        // every point drifts by three noises, as far as the vertex alpha lets it
        float3 Moved(A v)
        {
            float3 p = TransformObjectToWorld(v.pos.xyz) + _Time.y * _Speed;
            return v.pos.xyz + (float3(GradientNoise(p.xy, _Noise_Scale), GradientNoise(p.xz, _Noise_Scale), GradientNoise(p.yz, _Noise_Scale)) - 0.5) * _Magnitude * min(pow(max(v.col.a, 0), 2.2), 1);
        }
        V vert(A v) { V o; o.world = TransformObjectToWorld(Moved(v)); o.pos = TransformWorldToHClip(o.world); o.uv = v.uv; o.col = v.col; return o; }
        half4 frag(V i) : SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(i.uv, _MainTex_TexelSize) * _MainTex_ST.xy + _MainTex_ST.zw);
        #if _ALPHATEST_ON
            clip(c.a - 0.5);
        #elif !_SURFACE_TYPE_TRANSPARENT
            c.a = 1;
        #endif
            return half4(c.rgb * min(pow(max(i.col.rgb, 0), 2.2), 1), c.a);
        }
        // depth and shadow: the picture matters only when it has holes
        half4 fragDepth(V i) : SV_Target
        {
        #if _ALPHATEST_ON
            frag(i);
        #endif
            return 0;
        }
        ENDHLSL
        Pass
        {
            Blend [_SrcBlend] [_DstBlend] ZTest [_ZTest] ZWrite [_ZWrite] Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _SURFACE_TYPE_TRANSPARENT
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma shader_feature_local _ALPHATEST_ON
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment fragDepth
            #pragma shader_feature_local _ALPHATEST_ON
            #include "EnaShadow.hlsl"
            V shadow(A v) { V o = vert(v); o.pos = ShadowPos(o.world, TransformObjectToWorldNormal(v.normal)); return o; }
            ENDHLSL
        }
    }
}
