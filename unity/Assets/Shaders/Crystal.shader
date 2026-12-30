// Our own version of the game's "Shader Graphs/Crystal_USBright", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Crystal"
{
    Properties
    {
        [NoScaleOffset] _Color("Texture (the game calls it Color)", 2D) = "white" {}
        _GradientStep("Fade starts at", Float) = 1
        Vector3_da17406d84ca4160a7f812a9c24614c9("Rotation axis", Vector) = (1,0,0,0)
        Vector1_8e6d679bcd924a37aaf6e2ba55bc0225("Rotation in degrees", Float) = 0
        Vector1_181971a4b43f4fd7ade3263d3580b0e5("Scale", Float) = 1
        Vector1_3df9ed3f054d4b838ccc966e16ee1a09("Reflection strength", Float) = 0.25
        [NoScaleOffset] Cubemap_186be7cd70fe4584a88cbb42198a6538("Reflection", Cube) = "" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #define AXIS Vector3_da17406d84ca4160a7f812a9c24614c9.xyz
        #define DEGREES Vector1_8e6d679bcd924a37aaf6e2ba55bc0225
        #define SCALE Vector1_181971a4b43f4fd7ade3263d3580b0e5
        #define SHINE Vector1_3df9ed3f054d4b838ccc966e16ee1a09
        #define SKY Cubemap_186be7cd70fe4584a88cbb42198a6538
        CBUFFER_START(UnityPerMaterial)
        float4 Vector3_da17406d84ca4160a7f812a9c24614c9;
        float _GradientStep, Vector1_8e6d679bcd924a37aaf6e2ba55bc0225, Vector1_181971a4b43f4fd7ade3263d3580b0e5, Vector1_3df9ed3f054d4b838ccc966e16ee1a09;
        CBUFFER_END
        TEXTURE2D(_Color); SAMPLER(sampler_Color); TEXTURECUBE(SKY); SAMPLER(samplerCubemap_186be7cd70fe4584a88cbb42198a6538);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
        struct V { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; float3 normal : TEXCOORD1; float4 tangent : TEXCOORD2; float3 view : TEXCOORD3; };      // uv.z: the fade, from the second UVs
        V vert(A v)
        {
            V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.uv = float3(v.uv, v.uv1.x); o.view = GetWorldSpaceViewDir(w);
            o.normal = TransformObjectToWorldNormal(v.normal); o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w); return o;
        }
        float3 Turn(float3 p) { float s, c; sincos(radians(DEGREES), s, c); float3 k = normalize(AXIS); return p * c + cross(k, p) * s + k * dot(k, p) * (1 - c); }
        float3 Overlay(float3 a, float3 b, float much) { return lerp(a, a <= 0.5 ? 2 * a * b : 1 - 2 * (1 - a) * (1 - b), much); }
        half4 frag(V i) : SV_Target
        {
            float3 n = i.normal, side = cross(n, i.tangent.xyz) * (i.tangent.w > 0 ? 1 : -1) * GetOddNegativeScale(), v = normalize(i.view); float size = 1 / length(n);
            // the game throws the view back in mixed-up directions: the view as the surface sees it, the normal as the object has it
            float3 to = Turn(reflect(float3(dot(i.tangent.xyz, v), dot(side, v), dot(n, v)) * size, TransformWorldToObjectDir(n * size))) * SCALE;
            float3 c = SAMPLE_TEXTURE2D(_Color, sampler_Color, i.uv.xy).rgb;
            return half4(Overlay(c, SAMPLE_TEXTURECUBE_LOD(SKY, samplerCubemap_186be7cd70fe4584a88cbb42198a6538, to, 0).rgb, SHINE), smoothstep(0, 1, (i.uv.z - _GradientStep) * 20));
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off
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
            #pragma fragment none
            #include "EnaShadow.hlsl"
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
