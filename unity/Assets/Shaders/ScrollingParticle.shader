// Our own version of the game's "Shader Graphs/ScrollingParticle", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/ScrollingParticle"
{
    Properties
    {
        [NoScaleOffset] MainTexture("Texture", 2D) = "white" {}
        [NoScaleOffset] _ScrollerTexture("Scrolling texture", 2D) = "white" {}
        _Scroll_Speed("Scroll speed", Float) = 0
        ParticleColor("Color", Vector) = (1,1,1,0)
        ParticleAlpha("Alpha", Float) = 1
        SoftParticleDistance("Soft distance", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 ParticleColor;
            float _Scroll_Speed, ParticleAlpha, SoftParticleDistance;
            CBUFFER_END
            float4 _RendererColor;      // white, set by URP for all shaders
            TEXTURE2D(MainTexture); SAMPLER(samplerMainTexture); TEXTURE2D(_ScrollerTexture); SAMPLER(sampler_ScrollerTexture);
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float4 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; float3 normal : TEXCOORD2; float4 screen : TEXCOORD3; float4 col : COLOR; };
            V vert(A v)
            {
                // uv.w: a number of its own for each particle, so that they do not all look the same
                V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.screen = ComputeScreenPos(o.pos); o.uv = v.uv.xy; o.normal = TransformObjectToWorldNormal(v.normal);
                o.at = (w + float3(_Time.y * _Scroll_Speed, v.uv.w, v.uv.w)) * 0.1; o.col = v.col * _RendererColor; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float4 c = SAMPLE_TEXTURE2D(MainTexture, samplerMainTexture, i.uv);
                // laid on from three sides, blending softly into each other
                float3 w = sqrt(abs(normalize(i.normal))); w /= w.x + w.y + w.z;
                float4 s = SAMPLE_TEXTURE2D(_ScrollerTexture, sampler_ScrollerTexture, i.at.zy) * w.x + SAMPLE_TEXTURE2D(_ScrollerTexture, sampler_ScrollerTexture, i.at.xz) * w.y + SAMPLE_TEXTURE2D(_ScrollerTexture, sampler_ScrollerTexture, i.at.xy) * w.z;
                return float4(c.rgb * s.rgb * ParticleColor.rgb, min(c.a, s.a) * ParticleAlpha * smoothstep(0, 1, DepthBehind(i.screen) / max(SoftParticleDistance, 0.001))) * i.col;
            }
            ENDHLSL
        }
    }
}
