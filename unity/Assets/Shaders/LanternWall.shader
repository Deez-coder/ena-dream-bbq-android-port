// Our own version of the game's "Shader Graphs/Lantern_Visual", written from what its PC program computes. GPL-3.0-or-later.
// A wall that dissolves in a dot pattern where the lantern is near.
Shader "EnaPort/LanternWall"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Texture", 2D) = "white" {}
        Lantern_Proximity("Distance", Float) = 5
        Lantern_FadeSize("Fade", Float) = 2
        Lantern_ActiveStrength("Strength", Range(0,1)) = 1
        _REVEAL("Reveal (the game does not use it)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float Lantern_Proximity, Lantern_FadeSize, Lantern_ActiveStrength;
        CBUFFER_END
        float3 Lantern_SourcePos;       // set by the game for all shaders
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float4 screen : TEXCOORD2; };
        V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.screen = ComputeScreenPos(o.pos); o.uv = v.uv; return o; }
        // the 4 x 4 dot pattern of Unity's "Dither" node
        static const float kDots[16] = { 1, 9, 3, 11, 13, 5, 15, 7, 4, 12, 2, 10, 16, 8, 14, 6 };
        float Dots(float4 screen) { uint2 p = uint2(screen.xy / screen.w * _ScreenParams.xy) & 3; return kDots[p.x * 4 + p.y] / 17; }
        half4 frag(V i) : SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            float near = saturate((1 - saturate((distance(i.world, Lantern_SourcePos) - Lantern_Proximity) / Lantern_FadeSize)) * c.a * Lantern_ActiveStrength);
            c.a = 0.5 + Dots(i.screen) - smoothstep(0, 0.75, near); clip(c.a - 0.5); return c;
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
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment frag
            #include "EnaShadow.hlsl"
            V shadow(A v) { V o = vert(v); o.pos = ShadowPos(o.world, TransformObjectToWorldNormal(v.normal)); return o; }
            ENDHLSL
        }
    }
}
