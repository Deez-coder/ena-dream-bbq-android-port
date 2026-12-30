// Our own version of the game's "ScreenEffects/OOBScreenEffect", written from what its PC program computes. GPL-3.0-or-later.
// Outside the level the scene burns out, more and more.
Shader "EnaPort/ScreenOutside"
{
    Properties
    {
        _OOBStrength("Strength", Range(0,1)) = 0.5
    }
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _CameraColorTexture; float _OOBStrength;
            half4 frag(v2f_img i) : SV_Target
            {
                float4 c = tex2D(_CameraColorTexture, i.uv);
                return clamp(lerp(c, c * pow(max(_OOBStrength * 4, 0), 2.2) + pow(max(c, 0), 5.5) + _OOBStrength * 0.25, _OOBStrength), 0, 0.85);
            }
            ENDHLSL
        }
    }
}
