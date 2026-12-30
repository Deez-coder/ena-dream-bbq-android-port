// Our own version of the game's "Unlit/iridescent", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/GlassShards"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Color (the game does not use it)", Color) = (1,1,1,1)
        _Cutoff("Cutoff (the game does not use it)", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+1" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float4 col : COLOR; };
            V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.normal = v.normal; o.col = v.col; return o; }
            // the color is simply where the surface points, as the mesh has it
            half4 frag(V i) : SV_Target { return half4(min(abs(i.normal), 1) * 0.9 * i.col.rgb, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * i.col.a); }
            ENDHLSL
        }
    }
}
