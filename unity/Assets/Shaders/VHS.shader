// Our own version of the game's "Sprites/VHS", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/VHS"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Radius("Filter radius", Float) = 4
        _Divergence("Divergence", Float) = 2
        _RadialBias("Radial bias", Float) = 0
        _ContrastBias("Contrast bias", Float) = 0
        _NoiseAmplitude("Noise amplitude", Float) = 1
        _NoiseFrequency("Noise frequency", Float) = 1
        _Blend("Blend with original", Range(0,1)) = 0
        _FilterScale("Filter scale", Range(0,5)) = 1
        _ALPHATEST("Alpha clip", Float) = 1
        _Cutoff("Cutoff", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_TexelSize; float _Radius, _Divergence, _FilterScale, _NoiseAmplitude, _NoiseFrequency, _Blend, _RadialBias, _ContrastBias, _Cutoff;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv; return o; }
            // Sorts the texels around this one into four groups by brightness and shows the average of the first group that is large enough, from dark to bright.
            half4 frag(V i) : SV_Target
            {
                float4 own = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); float a = own.a;
            #if _ALPHATEST_ON
                clip(a - _Cutoff);
            #endif
                float2 size = _FilterScale / _MainTex_TexelSize.xy, mid = (floor(size * i.uv) + 0.25) / size; float turn = _Time.y * _NoiseFrequency * 40;
                mid += float2(sin(turn), cos(turn)) * _MainTex_TexelSize.xy * _NoiseAmplitude * 0.1;
                float4 g0 = 0, g1 = 0, g2 = 0, g3 = 0; int r = (int)_Radius;
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mid + float2(x, y) / size).rgb; int group = (int)((c.r + c.g + c.b) / 3 / (1.25 + _ContrastBias) * 4 + 0.5); float4 add = float4(c, a) + _RadialBias;
                        if (group == 0) g0 += add; else if (group == 1) g1 += add; else if (group == 2) g2 += add; else if (group == 3) g3 += add;
                    }
                float need = floor((r * 1.8 + _RadialBias - 1) * (2 * r + 1) * 0.5) * _Divergence, more = need * 1.3, seen = g0.a;
                float3 c = need >= 0 ? g0.rgb / max(g0.a, 1e-6) : own.rgb * a;
                c = more >= seen ? g1.rgb / max(g1.a, 1e-6) : c * a; seen += g1.a;
                c = more >= seen ? g2.rgb / max(g2.a, 1e-6) : c * a; seen += g2.a;
                c = saturate(more >= seen ? g3.rgb / max(g3.a, 1e-6) : c * a);
                return half4(lerp(c, own.rgb, _Blend), a);
            }
            ENDHLSL
        }
    }
}
