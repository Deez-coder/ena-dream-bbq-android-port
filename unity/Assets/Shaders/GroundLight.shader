// Our own version of the game's "Shader Graphs/GroundLit_AdditivePass", written from what its PC program computes. GPL-3.0-or-later.
// Light from the moving floor on what stands above it.
Shader "EnaPort/GroundLight"
{
    Properties
    {
        Texture2DArray_d34e7373d1bd459cb29cd198820bcb8c("Floor", 2DArray) = "" {}
        Texture2DArray_569b53e927d244fca8ad2ce6ac9991d8("Floor's light", 2DArray) = "" {}
        _WorldScale("Metres per picture", Float) = 13
        _Intensity("Intensity", Float) = 0.8
        _BPM("Beats per minute", Float) = 120
        Vector1_e1660dcb10ce48c69a971f1e0d238bfb("Number of pictures", Float) = 4
        Vector2_76c0f58746424bd6a63e0f2b19421cab("Offset", Vector) = (0,0,0,0)
        Vector1_a68a5d96656449ad9ea0a9bb6ae8bd7b("Height of the floor", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha One, One One ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 Vector2_76c0f58746424bd6a63e0f2b19421cab; float _WorldScale, _Intensity, _BPM, Vector1_e1660dcb10ce48c69a971f1e0d238bfb, Vector1_a68a5d96656449ad9ea0a9bb6ae8bd7b;
            CBUFFER_END
            TEXTURE2D_ARRAY(Texture2DArray_d34e7373d1bd459cb29cd198820bcb8c); SAMPLER(samplerTexture2DArray_d34e7373d1bd459cb29cd198820bcb8c); TEXTURE2D_ARRAY(Texture2DArray_569b53e927d244fca8ad2ce6ac9991d8); SAMPLER(samplerTexture2DArray_569b53e927d244fca8ad2ce6ac9991d8);
            struct A { float4 pos : POSITION; float3 normal : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 normal : TEXCOORD1; };
            V vert(A v) { V o; o.at = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.at); o.normal = TransformObjectToWorldNormal(v.normal); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 uv = GroundPlace(i.at.xz, _WorldScale, Vector2_76c0f58746424bd6a63e0f2b19421cab.xy, _BPM, Vector1_e1660dcb10ce48c69a971f1e0d238bfb);
                float3 near = SAMPLE_TEXTURE2D_ARRAY(Texture2DArray_d34e7373d1bd459cb29cd198820bcb8c, samplerTexture2DArray_d34e7373d1bd459cb29cd198820bcb8c, uv.xy, uv.z).rgb, far = SAMPLE_TEXTURE2D_ARRAY(Texture2DArray_569b53e927d244fca8ad2ce6ac9991d8, samplerTexture2DArray_569b53e927d244fca8ad2ce6ac9991d8, uv.xy, uv.z).rgb;
                float high = abs(i.at.y - Vector1_a68a5d96656449ad9ea0a9bb6ae8bd7b);      // sharp near the floor, blurred higher up, gone at 6 metres; only on faces that look down
                float3 c = saturate(lerp(near, far, smoothstep(0, 1, pow(max(high, 1e-6), 0.51) * 0.884956)) * smoothstep(0, 1, -normalize(i.normal).y));
                return half4(c * smoothstep(0, 1, (6 - high) * 0.136054) * _Intensity, 0.89);
            }
            ENDHLSL
        }
    }
}
