// Lays the small smoke picture (Mist.shader) over the level: smooth in between, but at the edge of a thing it takes only those of the four nearest small pixels that belong to the same distance. GPL-3.0-or-later.
Shader "EnaPort/MistShow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+1" "DisableBatching" = "True" }
        Pass
        {
            Blend One SrcAlpha, Zero One ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            TEXTURE2D(_EnaMist); float _EnaMistStep, _EnaMistOn; float4 _EnaMistSize;
            float4 vert(float4 pos : POSITION) : SV_POSITION { return _EnaMistOn > 0.5 ? float4(pos.xy, 0.5, 1) : float4(0, 0, 0, 1); }
            float Far(uint2 p) { return LinearEyeDepth(LoadSceneDepth(min(p, (uint2)_ScaledScreenParams.xy - 1)), _ZBufferParams); }
            half4 frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 at = pos.xy / _EnaMistStep - 0.5, f = frac(at); int2 low = (int2)floor(at); float here = Far((uint2)pos.xy); float4 sum = 0; float all = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    int2 o = int2(k & 1, k >> 1), p = clamp(low + o, 0, (int2)_EnaMistSize.xy - 1); float there = Far((uint2)p * _EnaMistStep + (uint)(_EnaMistStep * 0.5));
                    float2 b = o ? f : 1 - f; float w = (b.x * b.y + 0.001) / (0.01 + abs(there - here) / min(there, here)); sum += LOAD_TEXTURE2D(_EnaMist, p) * w; all += w;
                }
                return sum / all;
            }
            ENDHLSL
        }
    }
}
