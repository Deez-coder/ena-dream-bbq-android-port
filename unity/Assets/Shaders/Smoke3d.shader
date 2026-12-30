// Our own version of the game's "Unlit/Smoke3d", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Smoke3d"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _AlphaSmoothStep("Alpha steps", Vector) = (0.25,1.75,0,0)
        _NoiseTex("Noise", 2D) = "white" {}
        _NoiseScale("Noise scale", Float) = 0.06
        _HeightScale("Height scale", Float) = 1.1
        _HeightFalloff("Height falloff", Float) = 1
        _Speed("Speed", Float) = -0.7
        _Amplitude("Amplitude", Float) = 1.25
        _SoftParticlesFadeDistance("Soft distance", Float) = 15
        _YFadeDistance("Bottom fade", Float) = 5
        _CameraFadeDistance("Camera fade", Float) = 2
        _FresnelFalloff("Edge falloff", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color, _AlphaSmoothStep;
        float _NoiseScale, _HeightScale, _HeightFalloff, _Speed, _Amplitude, _SoftParticlesFadeDistance, _YFadeDistance, _CameraFadeDistance, _FresnelFalloff;
        CBUFFER_END
        TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; float4 fade : TEXCOORD1; };      // fade: bottom, distance, -, vertex red
        V vert(A v)
        {
            // a column along the mesh's z that sways more the higher it gets
            V o; float3 p = v.pos.xyz; float up = pow(max(p.z * _HeightScale, 0), _HeightFalloff), at = (up - _Time.y * _Speed) * _NoiseScale;
            p.xy += SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, at.xx, 0).rg * _Amplitude * up;
            o.pos = TransformObjectToHClip(p); o.screen = ComputeScreenPos(o.pos);
            float3 to = TransformWorldToObject(_WorldSpaceCameraPos) - p; float d = length(to);
            o.fade = float4(saturate(v.pos.z / _YFadeDistance), d, 0, v.col.r); return o;
        }
        half4 frag(V i) : SV_Target
        {
            float near = i.fade.y / _CameraFadeDistance;
            float a = smoothstep(_AlphaSmoothStep.x, _AlphaSmoothStep.y, i.fade.w) * saturate(DepthBehind(i.screen) / _SoftParticlesFadeDistance) * _Color.a * i.fade.x * saturate(near * near * near);
            return half4(_Color.rgb, a);
        }
        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
