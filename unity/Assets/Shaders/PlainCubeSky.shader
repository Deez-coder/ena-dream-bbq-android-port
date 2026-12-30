// Our own version of the game's "Skybox/FauxSkybox", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/PlainCubeSky"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        [NoScaleOffset] _MainTex("Sky", Cube) = "white" {}
        _Exposure("Exposure", Range(0,50)) = 1
        _Rotation("Rotation", Range(0,360)) = 0
        _StencilComp("Stencil Comparison", Float) = 0
        _StencilOp("Stencil Operation", Float) = 0
        _StencilRef("Stencil Reference", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Stencil { Ref [_StencilRef] Comp [_StencilComp] Pass [_StencilOp] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Exposure, _Rotation;
            CBUFFER_END
            TEXTURECUBE(_MainTex); SAMPLER(sampler_MainTex);
            struct V { float4 pos : SV_POSITION; float3 to : TEXCOORD0; };
            V vert(float4 pos : POSITION)
            {
                V o; float3 w = TransformObjectToWorld(pos.xyz), v = w - _WorldSpaceCameraPos; o.pos = TransformWorldToHClip(w);
                float s, c; sincos(radians(_Rotation), s, c); o.to = float3(c * v.x + s * v.z, v.y, c * v.z - s * v.x); return o;
            }
            half4 frag(V i) : SV_Target { return SAMPLE_TEXTURECUBE(_MainTex, sampler_MainTex, i.to) * _Exposure * _Color; }
            ENDHLSL
        }
    }
}
