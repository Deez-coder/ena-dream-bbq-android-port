// Our own version of the game's "UI/HSVImage", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/UiHsv"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        _HueShift("Hue shift", Range(0,360)) = 0
        _SatShift("Saturation shift", Range(-1,1)) = 0
        _SatScalar("Saturation scale", Range(0,8)) = 1
        _ValShift("Value shift", Range(-1,1)) = 0
        _ValScalar("Value scale", Range(0,8)) = 1
        _StencilComp("Stencil comparison", Float) = 8
        _Stencil("Stencil ID", Float) = 0
        _StencilOp("Stencil operation", Float) = 0
        _StencilWriteMask("Stencil write mask", Float) = 255
        _StencilReadMask("Stencil read mask", Float) = 255
        _ColorMask("Colour mask", Float) = 15
        _UseUIAlphaClip("Use alpha clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Pass
        {
            Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off ZTest [unity_GUIZTestMode] ColorMask [_ColorMask]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "EnaUI.hlsl"
            float _HueShift, _SatShift, _SatScalar, _ValShift, _ValScalar;
            half4 frag(V i) : SV_Target
            {
                half4 t = Tint(i) * (tex2D(_MainTex, i.uv) + _TextureSampleAdd); t.a *= Inside(i); Cut(t.a);
                float3 c = t.rgb * t.a; float top = max(max(c.g, c.b), c.r), range = top - min(min(c.g, c.b), c.r), hue = 0;
                if (range > 0) hue = 60 * (c.r == top ? (c.g - c.b) / range : c.g == top ? (c.b - c.r) / range + 2 : (c.r - c.g) / range + 4);
                hue = fmod(hue + _HueShift, 360);      // stays negative for reds that lean to blue, as in the original
                float v = saturate((top + _ValShift) * _ValScalar), s = saturate(((top > 0 ? range / top : 0) + _SatShift) * _SatScalar);
                float low = v - v * s, mid = v * s * (1 - abs(fmod(hue / 60, 2) - 1)) + low;
                c = hue < 60 ? float3(v, mid, low) : hue < 120 ? float3(mid, v, low) : hue < 180 ? float3(low, v, mid) : hue < 240 ? float3(low, mid, v) : hue < 300 ? float3(mid, low, v) : float3(v, low, mid);
                return half4(c, t.a);
            }
            ENDHLSL
        }
    }
}
