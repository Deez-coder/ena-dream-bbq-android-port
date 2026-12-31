// The black line around the tiny people (Outlines.cs), instead of the outline package the PC game uses: a soft line of the same width, strength and colour. GPL-3.0-or-later.
Shader "EnaPort/Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #include "Ena.hlsl"
        float4 _EnaLineBox, _EnaLineSize; float _EnaLineStep, _EnaLineWide, _EnaLineStrength;      // box: the part of the screen with people, from -1 to 1; size: of the small pictures; wide: in their pixels
        TEXTURE2D(_EnaLineShape); TEXTURE2D(_EnaLineHalf); TEXTURE2D(_EnaLineSoft); SAMPLER(sampler_LinearClamp);
        float4 Box(uint i : SV_VertexID) : SV_POSITION
        {
            float2 c = float2(i == 1 || i == 2 || i == 4, i == 2 || i == 4 || i == 5), p = lerp(_EnaLineBox.xy, _EnaLineBox.zw, c); return float4(p.x, p.y * _ProjectionParams.x, 0.5, 1);
        }
        // A bell curve half as wide as the line, 0 beyond the line's width, as the game's package adds it up
        half Soft(TEXTURE2D(t), int2 at, int2 way)
        {
            float s = _EnaLineWide * 0.5, sum = 0; int n = min((int)_EnaLineWide, 12);
            for (int k = -n; k <= n; k++) sum += LOAD_TEXTURE2D(t, clamp(at + way * k, 0, (int2)_EnaLineSize.xy - 1)).r * exp(-k * k / (2 * s * s));
            return sum * 0.39894 / s;
        }
        ENDHLSL
        Pass      // 0: where they can be seen
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 pos : SV_POSITION; float far : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.far = o.pos.w; return o; }
            half4 frag(V i) : SV_Target
            {
                float there = LinearEyeDepth(LoadSceneDepth(min((uint2)(i.pos.xy * _EnaLineStep), (uint2)_ScaledScreenParams.xy - 1)), _ZBufferParams); clip(there * 1.03 + 0.05 - i.far); return 1;
            }
            ENDHLSL
        }
        Pass      // 1: softened sideways
        {
            HLSLPROGRAM
            #pragma vertex Box
            #pragma fragment frag
            half4 frag(float4 p : SV_POSITION) : SV_Target { return Soft(_EnaLineShape, (int2)p.xy, int2(1, 0)); }
            ENDHLSL
        }
        Pass      // 2: and up and down
        {
            HLSLPROGRAM
            #pragma vertex Box
            #pragma fragment frag
            half4 frag(float4 p : SV_POSITION) : SV_Target { return Soft(_EnaLineHalf, (int2)p.xy, int2(0, 1)); }
            ENDHLSL
        }
        Pass      // 3: over the level, not over the people themselves
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Box
            #pragma fragment frag
            half4 frag(float4 p : SV_POSITION) : SV_Target
            {
                float2 uv = p.xy / (_EnaLineStep * _EnaLineSize.xy); half soft = SAMPLE_TEXTURE2D(_EnaLineSoft, sampler_LinearClamp, uv).r, a = saturate(soft * _EnaLineStrength) * (1 - smoothstep(0.78, 0.88, soft));      // almost all round is body: a pinhole in it, not the outside
                return half4(0, 0, 0, a * (1 - smoothstep(0.5, 1, SAMPLE_TEXTURE2D(_EnaLineShape, sampler_LinearClamp, uv).r)));
            }
            ENDHLSL
        }
    }
}
