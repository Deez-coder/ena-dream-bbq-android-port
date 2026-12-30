// Smoke puffs drawn into a small picture (Mist.cs), instead of URP's "Particles/Unlit" with soft particles and camera fading, whose result this computes. MistShow.shader lays that picture over the level. GPL-3.0-or-later.
// The small picture holds the smoke's own light and, in alpha, how much of what lies behind still shows.
Shader "EnaPort/Mist"
{
    Properties
    {
        _BaseMap("Smoke", 2D) = "white" {}
        _BaseColor("Color", Color) = (1,1,1,1)
        _SoftParticleFadeParams("", Vector) = (0,0,0,0)
        _CameraFadeParams("", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "EnaMist" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _SoftParticleFadeParams, _CameraFadeParams;
            CBUFFER_END
            float _EnaMistStep;
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct A { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; float2 at : TEXCOORD1; };      // at: distance, fading near the camera
            V vert(A v)
            {
                V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv; o.col = v.col * _BaseColor; o.at = float2(o.pos.w, 1);
                if (v.col.a < 0.001) o.pos = float4(0, 0, 0, 1);      // a puff that can't be seen (yet, or any more): nothing to fill
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.col;
                float behind = LinearEyeDepth(LoadSceneDepth(min((uint2)i.pos.xy * _EnaMistStep + (uint)(_EnaMistStep * 0.5), (uint2)_ScaledScreenParams.xy - 1)), _ZBufferParams);
                c.a *= saturate(_SoftParticleFadeParams.y * (behind - _SoftParticleFadeParams.x - i.at.x)) * saturate((i.at.x - _CameraFadeParams.x) * _CameraFadeParams.y);
                return c;
            }
            ENDHLSL
        }
    }
}
