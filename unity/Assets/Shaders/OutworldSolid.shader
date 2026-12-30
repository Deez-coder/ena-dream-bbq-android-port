// Our own version of the game's "Shader Graphs/OutworldSolid", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/OutworldSolid"
{
    Properties
    {
        [NoScaleOffset] _SampleCubemap_eff8561f9b2749a899a6fff0886a6053_Cube_1("Pattern around the viewer", Cube) = "" {}
        [NoScaleOffset] _SampleTexture3D_d725f75399ba4882be61b7038ceabb6c_Texture_1("Pattern in the room", 3D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #define AROUND _SampleCubemap_eff8561f9b2749a899a6fff0886a6053_Cube_1
        #define ROOM _SampleTexture3D_d725f75399ba4882be61b7038ceabb6c_Texture_1
        TEXTURECUBE(AROUND); SAMPLER(sampler_PointRepeat);      // the game reads this picture without smoothing, whatever its own setting is
        TEXTURE3D(ROOM); SAMPLER(sampler_SampleTexture3D_d725f75399ba4882be61b7038ceabb6c_Texture_1);
        struct A { float4 pos : POSITION; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float4 col : COLOR; float3 world : TEXCOORD0; float3 view : TEXCOORD1; float4 screen : TEXCOORD2; };
        V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.screen = ComputeScreenPos(o.pos); o.col = v.col; o.view = GetWorldSpaceViewDir(o.world); return o; }
        float3 Overlay(float3 a, float3 b, float much) { return lerp(a, a <= 0.5 ? 2 * a * b : 1 - 2 * (1 - a) * (1 - b), much); }
        float3 SoftLight(float3 a, float3 b) { return b < 0.5 ? 2 * a * b + a * a * (1 - 2 * b) : sqrt(max(a, 0)) * (2 * b - 1) + 2 * a * (1 - b); }
        half4 frag(V i) : SV_Target
        {
            float far = LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams);
            float3 c = saturate(min(pow(max(i.col.rgb, 0), 2.2), 1) + (far - 4) * float3(0.000108015, 0.000108015, 0.00154465));      // a little bluer far away
            float3 dots = SAMPLE_TEXTURECUBE_LOD(AROUND, sampler_PointRepeat, normalize(i.view), 0).rgb, room = SAMPLE_TEXTURE3D(ROOM, sampler_SampleTexture3D_d725f75399ba4882be61b7038ceabb6c_Texture_1, i.world * 0.2).rgb;
            dots = lerp(dots, SoftLight(dots, room), saturate((6 - far) * 0.25));      // nearer than 6 m the pattern fixed in the room comes in, fully from 2 m
            return half4(floor(Overlay(c, dots, 0.1) * 16) / 16, 1);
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
