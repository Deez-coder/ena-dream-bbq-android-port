// Our own version of the game's "ScreenEffects/Effect_BBQ", written from what its PC program computes. GPL-3.0-or-later.
// The picture behind the pause menu: the scene as a rough print in three inks, or in one.
Shader "EnaPort/ScreenBBQ"
{
    Properties
    {
        _MainTex("Texture", 2D) = "black" {}
        _GradientTexture("Gradient", 2D) = "white" {}
        _OverlayTex("Overlay", 2D) = "black" {}
        _OverlayOffsetScale("Overlay offset, scale", Vector) = (0,0,1,1)
        _OverlayPower("Overlay power", Range(0,1)) = 0
        _Brightness("Brightness", Float) = 1
        _Progress("Progress", Range(0,1)) = 1
        _Alpha("Alpha", Range(0,1)) = 1
        _Half_BBQ("One ink", Float) = 0
    }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma multi_compile_local _ HALF_BBQ
            #include "UnityCG.cginc"
            sampler2D _CameraColorTexture, _OverlayTex; float4 _OverlayOffsetScale; float _OverlayPower, _Brightness, _Progress, _Alpha, _UnscaledTime;
            float Dark(float2 uv) { return dot(1 - tex2D(_CameraColorTexture, uv).rgb, 1 / 3.0); }
            half4 frag(v2f_img i) : SV_Target
            {
                float3 scene = tex2D(_CameraColorTexture, i.uv).rgb; float dark = dot(1 - scene, 1 / 3.0), lit = saturate(floor(dot(scene, 1 / 3.0) + 0.998));      // lit: 0 only where the scene is black
            #if HALF_BBQ
                float ink = round(pow(max(dark, 0), 10.5) * 3) / 3; float3 c = lerp(ink, min(ink + 0.0025, 1) * lit, _Progress);
            #else
                float shake = sin(_UnscaledTime * 30), over = tex2D(_OverlayTex, (i.uv + _OverlayOffsetScale.xy - 0.5) / _OverlayOffsetScale.zw + 0.5 + shake * 0.000075).r;
                float ink = round(pow(max(dark, 0), 10.5 * (1 + _OverlayPower * (2 * over / max(dark, 1e-6) - 1))) * 3) / 3;
                float3 inks = float3(ink + 0.0025, round(pow(max(float2(Dark(i.uv + shake * 0.00015 + 0.001), Dark(i.uv - 0.001)), 0), 10.5))) * float3(0.941176, 0.9, 0.804);
                float3 c = lerp(ink, min(inks, 1) * lit, _Progress);
            #endif
                float2 v = i.uv / _ScreenParams.wz; v *= 1 - v.yx;      // the game mixes up the two, seen only in the outermost pixels
                return half4(saturate((c * _Brightness + 0.005) * pow(max(v.x * v.y * 15, 0), 0.15)), _Alpha);
            }
            ENDHLSL
        }
    }
}
