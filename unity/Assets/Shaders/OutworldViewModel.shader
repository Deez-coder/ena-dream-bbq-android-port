// Our own version of the game's "Shader Graphs/OutworldViewModel", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/OutworldViewModel"
{
    Properties
    {
        _Color("Color", Color) = (0.5457458,0.5433428,0.6226415,0)
        [NoScaleOffset] _SampleCubemap_eff8561f9b2749a899a6fff0886a6053_Cube_1("Pattern around the viewer", Cube) = "" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #define AROUND _SampleCubemap_eff8561f9b2749a899a6fff0886a6053_Cube_1
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        CBUFFER_END
        TEXTURECUBE(AROUND); SAMPLER(sampler_PointRepeat);      // the game reads this picture without smoothing, whatever its own setting is
        struct A { float4 pos : POSITION; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float4 col : COLOR; float3 view : TEXCOORD0; };
        V vert(A v) { V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.col = v.col; o.view = GetWorldSpaceViewDir(w); return o; }
        float3 Overlay(float3 a, float3 b, float much) { return lerp(a, a <= 0.5 ? 2 * a * b : 1 - 2 * (1 - a) * (1 - b), much); }
        half4 frag(V i) : SV_Target
        {
            float3 c = min(pow(max(i.col.rgb, 0), 2.2), 1), dots = SAMPLE_TEXTURECUBE_LOD(AROUND, sampler_PointRepeat, normalize(i.view), 0).rgb;
            return half4(floor(Overlay(c, dots, 0.1) * _Color.rgb * 16) / 16, 1);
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
    }
}
