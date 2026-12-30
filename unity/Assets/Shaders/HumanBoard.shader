// Our own version of the game's "Shader Graphs/HumanBoard", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/HumanBoard"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _FreezeTex("Frozen", 2D) = "white" {}
        _Height("Height", Float) = 1
        _Slope("Slope", Float) = 1
        _FreezeValue("How frozen", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Height, _Slope, _FreezeValue;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_FreezeTex); SAMPLER(sampler_FreezeTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        // bends the flat board into steps
        float3 Steps(float3 p) { p.y += min(max(floor(abs(_Slope / max(p.z, 5) - p.z)) * _Slope, 0), _Height); return p; }
        V vert(A v) { V o; o.pos = TransformObjectToHClip(Steps(v.pos.xyz)); o.uv = v.uv; return o; }
        half4 frag(V i) : SV_Target { return half4(lerp(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb, SAMPLE_TEXTURE2D(_FreezeTex, sampler_FreezeTex, i.uv).rgb, _FreezeValue), 1); }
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
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(Steps(v.pos.xyz)), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
