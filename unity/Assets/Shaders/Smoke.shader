// Our own version of the game's "Shader Graphs/Smoke", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Smoke"
{
    Properties
    {
        _SmokeTex("Smoke", 2D) = "white" {}
        _SmokeMask("Mask", 2D) = "white" {}
        _Speed("Speed", Float) = 1
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _Opacity("Base opacity", Float) = 0
        Vector1_06bff05fea4f47249b7518e3c450e1db("Wave height", Float) = 1
        Vector1_dd7ebf3c2f514c788a5ba119d5c6f0a5("Wave size", Float) = 10
        Vector1_d654d706560d4a0ca4aaa3f3f17946e3("Total opacity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Speed, _Opacity, Vector1_06bff05fea4f47249b7518e3c450e1db, Vector1_dd7ebf3c2f514c788a5ba119d5c6f0a5, Vector1_d654d706560d4a0ca4aaa3f3f17946e3;
        CBUFFER_END
        TEXTURE2D(_SmokeTex); SAMPLER(sampler_SmokeTex); TEXTURE2D(_SmokeMask); SAMPLER(sampler_SmokeMask);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float4 screen : TEXCOORD1; };
        V vert(A v)
        {
            V o;
        #if BOOLEAN_6F94132A_ON
            v.pos.xyz += v.normal * GradientNoise(TransformObjectToWorld(v.pos.xyz).xz * 2 + _Time.y * 0.016, Vector1_dd7ebf3c2f514c788a5ba119d5c6f0a5) * Vector1_06bff05fea4f47249b7518e3c450e1db * 0.005;
        #endif
            o.pos = TransformObjectToHClip(v.pos.xyz); o.screen = ComputeScreenPos(o.pos); o.uv = v.uv; o.col = v.col; return o;
        }
        half4 frag(V i) : SV_Target
        {
            float a = saturate(SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, i.uv * 2 + _Time.y * _Speed * 0.04).r + SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, i.uv).r) + _Opacity;
            a *= SAMPLE_TEXTURE2D(_SmokeMask, sampler_SmokeMask, i.uv).r * saturate(DepthBehind(i.screen) * 5) * i.col.r;
            return half4(i.col.rgb * i.col.rgb * _Color.rgb, saturate(a * _Color.a) * Vector1_d654d706560d4a0ca4aaa3f3f17946e3);
        }

        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local BOOLEAN_6F94132A_ON
            ENDHLSL
        }
    }
}
