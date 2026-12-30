// Our own version of the game's "Hidden/blit_crt", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/BlitCrt"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _ScanlineTex("Scan lines", 2D) = "white" {}
        _ScanelineWeight("Scan line weight", Range(0,1)) = 0
        _FlashWeight("Flash weight", Range(-4,4)) = 0
        _Size("Size", Float) = 32
        _ScanSpeed("Scan speed", Float) = 1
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
            sampler2D _MainTex, _ScanlineTex; float _ScanelineWeight, _FlashWeight, _Size, _Strength, _FlashStrength, _UnscaledTime, _ScanSpeed;
            half4 frag(v2f_img i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv), lines = tex2D(_ScanlineTex, i.uv * _Size + float2(0, _Size * _UnscaledTime * _ScanSpeed));
                c.rgb = lerp(c.rgb, 1 - c.rgb, _FlashWeight * _FlashStrength); return lerp(c, c * lines, _Strength * _ScanelineWeight);
            }
            ENDHLSL
        }
    }
}
