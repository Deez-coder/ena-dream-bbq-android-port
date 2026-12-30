// Our own version of the game's "ScreenEffects/BlurEffect", written from what its PC program computes. GPL-3.0-or-later.
// Adds a sideways blur of the scene to the scene; the picks farther away count more.
Shader "EnaPort/ScreenBlur"
{
    Properties
    {
        _Kernel("Width in pixels", Float) = 0
        _MainTex("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha One ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _CameraColorTexture; float _Kernel;
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            V vert(A v) { V o; o.pos = UnityObjectToClipPos(v.pos); o.uv = v.uv; o.col = v.col; return o; }
            float4 Scene(float2 uv) { return tex2Dlod(_CameraColorTexture, float4(uv, 0, 0)); }
            half4 frag(V i) : SV_Target
            {
                [branch] if (_Kernel <= 0) return Scene(i.uv);
                // 8 picks to each side; the one in the middle counts nothing
                float2 far = float2(_Kernel / _ScreenParams.x, 0); float3 sum = 0;
                [unroll] for (int k = 1; k <= 8; k++) sum += (Scene(i.uv + far * (k / 8.0)).rgb + Scene(i.uv - far * (k / 8.0)).rgb) * k;
                return half4(sum / 72, i.col.a);
            }
            ENDHLSL
        }
    }
}
