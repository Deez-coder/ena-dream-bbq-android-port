// Our own version of the game's "PostEffects/RadialLighting", written from what its PC program computes. GPL-3.0-or-later.
// Lays a second drawing of the scene over the first, inside (or outside) a ball of light with an uneven, coloured edge.
Shader "EnaPort/RadialLight"
{
    Properties
    {
        _MainTex("Texture", 2D) = "black" {}
        _BaseColor("Shade", Color) = (0,0,0,1)
        [HDR] _EdgeColor("Edge", Color) = (0.1,0.1,0.1,1)
        _Radius("Radius", Float) = 1
        _EdgeWidth("Edge width", Float) = 2
        _Freq("Noise size", Float) = 1
        _Speed("Noise speed", Float) = 1
        _Invert("Outside instead of inside", Float) = 1
        Lantern_SourcePos("Light's place", Vector) = (0,0,0,0)
        _Strength("Strength", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D_FLOAT(_DepthTex); SAMPLER(sampler_DepthTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _EdgeColor, Lantern_SourcePos; float _Radius, _EdgeWidth, _Freq, _Speed, _Strength, _Invert;
            CBUFFER_END
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            float3 Wrap(float3 x) { return x - floor(x / 289) * 289; }
            float4 Wrap(float4 x) { return x - floor(x / 289) * 289; }
            float4 Mix(float4 x) { return Wrap((x * 34 + 1) * x); }
            // Simplex noise in three dimensions by Ashima Arts and Stefan Gustavson (MIT licence), -1 to 1
            float Noise(float3 v)
            {
                float3 i = floor(v + dot(v, 1 / 3.0)), x0 = v - i + dot(i, 1 / 6.0), g = step(x0.yzx, x0.xyz), l = 1 - g, i1 = min(g, l.zxy), i2 = max(g, l.zxy);
                float3 x1 = x0 - i1 + 1 / 6.0, x2 = x0 - i2 + 1 / 3.0, x3 = x0 - 0.5; i = Wrap(i);
                float4 p = Mix(Mix(Mix(i.z + float4(0, i1.z, i2.z, 1)) + i.y + float4(0, i1.y, i2.y, 1)) + i.x + float4(0, i1.x, i2.x, 1)), j = p - 49 * floor(p / 49), a = floor(j / 7), b = floor(j - 7 * a);
                float4 x = (a * 2 + 0.5) / 7 - 1, y = (b * 2 + 0.5) / 7 - 1, h = 1 - abs(x) - abs(y), b0 = float4(x.xy, y.xy), b1 = float4(x.zw, y.zw), s0 = floor(b0) * 2 + 1, s1 = floor(b1) * 2 + 1, sh = -step(h, 0);
                float4 a0 = b0.xzyw + s0.xzyw * sh.xxyy, a1 = b1.xzyw + s1.xzyw * sh.zzww; float3 g0 = float3(a0.xy, h.x), g1 = float3(a0.zw, h.y), g2 = float3(a1.xy, h.z), g3 = float3(a1.zw, h.w);
                float4 n = 1.79284291400159 - 0.85373472095314 * float4(dot(g0, g0), dot(g1, g1), dot(g2, g2), dot(g3, g3)), m = max(0.6 - float4(dot(x0, x0), dot(x1, x1), dot(x2, x2), dot(x3, x3)), 0); m *= m; m *= m;
                return 42 * dot(m, n * float4(dot(g0, x0), dot(g1, x1), dot(g2, x2), dot(g3, x3)));
            }
            half4 frag(float4 pos : SV_POSITION, out float depth : SV_Depth) : SV_Target
            {
                clip(_Invert + _Strength - 0.001);
                float2 uv = pos.xy / _ScaledScreenParams.xy; float d = SAMPLE_TEXTURE2D(_DepthTex, sampler_DepthTex, uv).r; depth = d;
            #if UNITY_REVERSED_Z
                bool empty = d < 0.0001;
            #else
                bool empty = d > 0.9999; d = lerp(UNITY_NEAR_CLIP_VALUE, 1, d);
            #endif
                float3 at = ComputeWorldSpacePosition(uv, d, UNITY_MATRIX_I_VP), p = at * _Freq; p.y += _Time.y * _Speed; float4 over = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float away = length(at - Lantern_SourcePos.xyz) - _Radius * _Strength - _Radius - (Noise(p) * _Freq * 0.5 + 0.5);
                float inside = step(away, 0), edge = step(away - _EdgeWidth, 0) - inside;
                float4 rest = over * _Invert, c = lerp(rest, over * (inside > 0 ? 1 - _Invert : _Invert) + _EdgeColor * edge, _Strength > 0.99 ? 1 : _Strength);
                if (empty) return 0;
                if (c.a < 0.01) depth = UNITY_RAW_FAR_CLIP_VALUE;
                return c;
            }
            ENDHLSL
        }
    }
}
