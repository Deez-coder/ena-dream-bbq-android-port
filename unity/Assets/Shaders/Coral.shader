// Our own version of the game's "Shader Graphs/CoralGraph", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Coral"
{
    Properties
    {
        [NoScaleOffset] Texture2D_2b07b4e7099e46388e07f79e3bfe187d("Texture", 2D) = "white" {}
        [HDR] Color_90a1cff5f7c74358ae938ee5f2e026c8("Color", Color) = (1,1,1,1)
        [HDR] Color_a7b1d484adc14c2a848a310011d28c95("Speckle color, strength in alpha", Color) = (1,1,1,0.007843138)
        Vector1_cb4371d9df1f485ab6edb1b13a616d3d("Cells per metre", Float) = 1
        Vector1_a94a4038ee134230af664bae78a9eaa0("Cell strength (the game does not use it)", Float) = 0.1
        [NoScaleOffset] _Triplanar_c41110eba2fe417f9be5d63441189a44_Texture_1("Speckles", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #define SKIN Texture2D_2b07b4e7099e46388e07f79e3bfe187d
        #define SPECKLES _Triplanar_c41110eba2fe417f9be5d63441189a44_Texture_1
        #define SKIN_COLOR Color_90a1cff5f7c74358ae938ee5f2e026c8
        #define SPECKLE_COLOR Color_a7b1d484adc14c2a848a310011d28c95
        #define DENSITY Vector1_cb4371d9df1f485ab6edb1b13a616d3d
        CBUFFER_START(UnityPerMaterial)
        float4 Color_90a1cff5f7c74358ae938ee5f2e026c8, Color_a7b1d484adc14c2a848a310011d28c95;
        float Vector1_cb4371d9df1f485ab6edb1b13a616d3d, Vector1_a94a4038ee134230af664bae78a9eaa0;
        CBUFFER_END
        TEXTURE2D(SKIN); SAMPLER(samplerTexture2D_2b07b4e7099e46388e07f79e3bfe187d); TEXTURE2D(SPECKLES); SAMPLER(sampler_Triplanar_c41110eba2fe417f9be5d63441189a44_Texture_1);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; };
        struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
        V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.normal = TransformObjectToWorldNormal(v.normal); return o; }
        // a picture laid on from three sides
        float3 Sides(TEXTURE2D_PARAM(t, s), float3 p, float3 w) { return SAMPLE_TEXTURE2D(t, s, p.zy).rgb * w.x + SAMPLE_TEXTURE2D(t, s, p.xz).rgb * w.y + SAMPLE_TEXTURE2D(t, s, p.xy).rgb * w.z; }
        half4 frag(V i) : SV_Target
        {
            float3 p = i.world, n = abs(normalize(i.normal)), w = n / (n.x + n.y + n.z);
            float3 c = Sides(TEXTURE2D_ARGS(SPECKLES, sampler_Triplanar_c41110eba2fe417f9be5d63441189a44_Texture_1), p, w) * SPECKLE_COLOR.rgb * SPECKLE_COLOR.a + Sides(TEXTURE2D_ARGS(SKIN, samplerTexture2D_2b07b4e7099e46388e07f79e3bfe187d), p, w) * SKIN_COLOR.rgb;
            // cells creeping up, from three sides too; a side that hardly counts is left out, as this is the slow part
            float cells = 0; p.y -= _Time.y * 0.2;
            [branch] if (n.x > 0.002) cells += n.x * Cells(p.zy, 2, DENSITY);
            [branch] if (n.y > 0.002) cells += n.y * Cells(p.xz, 2, DENSITY);
            [branch] if (n.z > 0.002) cells += n.z * Cells(p.xy, 2, DENSITY);
            return half4(floor((cells + 0.2) * 8) * 0.125 * c, 1);
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment none
            float4 vertDepth(float4 pos : POSITION) : SV_POSITION { return TransformWorldToHClip(TransformObjectToWorld(pos.xyz)); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #include "EnaShadow.hlsl"
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
