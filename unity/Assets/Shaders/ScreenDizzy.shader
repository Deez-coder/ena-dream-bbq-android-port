// Our own version of the game's "ScreenEffects/DizzyEffect", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/ScreenDizzy"
{
    Properties
    {
        _OverlayTex("Overlay", 2D) = "white" {}
        _DizzyAmount("Amount", Range(0,1)) = 1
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
            sampler2D _CameraOpaqueTexture, _OverlayTex; float4 _OverlayTex_ST; float _DizzyAmount;
            half4 frag(v2f_img i) : SV_Target
            {
                // the scene once more, swaying and a little larger, with the overlay coming in towards the edges
                float t = _Time.y, slow = cos(_Time.x); float2 from = i.uv - 0.5; float away = dot(from, from);
                float2 sway = float2(cos(slow + t), sin(t)) * 0.12 * cos(sqrt(away));
                float3 over = tex2D(_OverlayTex, i.uv * _OverlayTex_ST.xy + _OverlayTex_ST.zw + _Time.xy).rgb, scene = tex2D(_CameraOpaqueTexture, (i.uv + sway) * 0.9 + 0.05).rgb;
                return half4(scene * lerp(1, over, away), (cos(t * 1.23) * slow * 0.5 + 0.5) * _DizzyAmount);
            }
            ENDHLSL
        }
    }
}
