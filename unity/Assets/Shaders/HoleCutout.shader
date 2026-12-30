// Our own version of the game's "Stencil/Stencil_Cutout", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/HoleCutout"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+1" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST, _Color;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct V { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; };      // z = what the fog leaves
        V vert(float4 pos : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.uv = float3(uv * _MainTex_ST.xy + _MainTex_ST.zw, FogLeft(o.pos.z)); return o; }
        half4 frag(V i) : SV_Target
        {
            half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy) * _Color;
        #if FOG_EXP2
            c.rgb = lerp(unity_FogColor.rgb, c.rgb, i.uv.z);
        #endif
            return c;
        }
        ENDHLSL
        Pass
        {
            ZTest Always Stencil { Ref 1 Comp Equal }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ FOG_EXP2
            ENDHLSL
        }
    }
}
