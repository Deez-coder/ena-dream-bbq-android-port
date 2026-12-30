// Our own version of the game's "Skybox/CustomSkybox", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/CameraSky"
{
    Properties
    {
        _Exposure("Exposure", Float) = 1
        _Rotation("Rotation", Float) = 0
        [NoScaleOffset] _Tex("Sky", Cube) = "grey" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Exposure, _Rotation;
        CBUFFER_END
        TEXTURECUBE(_Tex); SAMPLER(sampler_Tex);
        TEXTURE2D(_SkyboxCameraColor); SAMPLER(sampler_SkyboxCameraColor);      // set by the game for all shaders: what its far-away camera sees
        struct V { float4 pos : SV_POSITION; float3 to : TEXCOORD0; float4 screen : TEXCOORD1; };
        V vert(float4 pos : POSITION)
        {
            V o; float s, c; sincos(radians(_Rotation), s, c); o.to = pos.xyz;
            o.pos = TransformObjectToHClip(float3(c * pos.x - s * pos.z, pos.y, s * pos.x + c * pos.z)); o.screen = ComputeScreenPos(o.pos); return o;
        }
        float4 frag(V i) : SV_Target
        {
            float4 far = SAMPLE_TEXTURE2D(_SkyboxCameraColor, sampler_SkyboxCameraColor, i.screen.xy / i.screen.w);
            return float4(far.a > 0 ? far.rgb : SAMPLE_TEXTURECUBE(_Tex, sampler_Tex, i.to).rgb * _Exposure, 1);      // the sky only where that camera drew nothing at all
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
