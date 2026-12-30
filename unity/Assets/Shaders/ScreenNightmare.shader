// Our own version of the game's "ScreenEffects/Nightmare Effect", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/ScreenNightmare"
{
    Properties
    {
        _NightmareTex("Nightmare", 2D) = "black" {}
        _GlitchTex("Glitch", 2D) = "white" {}
        _GlitchTime("Glitch over time", 2D) = "black" {}
        _NoiseTex("Noise", 2D) = "black" {}
        _Power("Power", Range(0,1)) = 1
        _Vignette("Vignette", Range(0,2)) = 1
    }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _CameraColorTexture, _NightmareTex, _GlitchTex, _GlitchTime, _NoiseTex; float _Power, _Vignette;
            half4 frag(v2f_img i) : SV_Target
            {
                float noise = tex2D(_NoiseTex, i.uv * 1.8 + floor(_Time.y * 5) * 0.25).r, jump = floor(tex2D(_GlitchTime, float2(_Time.x * 0.25, 0.5)).r);
                float2 p = i.uv * float2(i.uv.x * _ScreenParams.x / _ScreenParams.y, 1) + float2(jump, jump * 0.12), from = i.uv - 0.5, inner = from * 0.7 + 0.5;
                float edge = smoothstep(0, 1, length(from) * _Vignette);
                float3 g = tex2D(_GlitchTex, p).rgb, scene = tex2D(_CameraColorTexture, i.uv).rgb; float4 near = tex2D(_CameraColorTexture, inner), dream = tex2D(_NightmareTex, inner);
                float3 c = scene + g * (near.rgb - scene);
                c.r += edge * 6 * tex2D(_GlitchTex, p * 1.2).r + noise * pow(max(edge, 0), 1.3) * 0.8;
                c.g += edge * 0.15 * tex2D(_GlitchTex, p * 1.3).g;
                c.b += edge * 0.1 * tex2D(_GlitchTex, p * 1.1).b;
                return half4(lerp(c, dream.rgb, saturate(dream.a * tex2D(_GlitchTex, p * 0.6).r * 20)), edge * _Power * near.a);
            }
            ENDHLSL
        }
    }
}
