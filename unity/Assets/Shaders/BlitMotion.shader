// Our own version of the game's "Hidden/blit_motionblur", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/BlitMotion"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Intensity("Intensity", Range(0,1)) = 0.5
        _ScalingFactor("Scaling", Range(0.1,2)) = 1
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
            sampler2D _MainTex, _LastFrameTexture; float _Intensity, _ScalingFactor;
            half4 frag(v2f_img i) : SV_Target { return lerp(tex2D(_MainTex, i.uv), tex2D(_LastFrameTexture, (i.uv - 0.5) * _ScalingFactor + 0.5), _Intensity); }
            ENDHLSL
        }
    }
}
