// Our own version of the game's "UI/UI_Halftone", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/UiHalftone"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        _Resolution("Resolution", Range(2,20)) = 6
        _Exposure("Exposure", Range(0,1)) = 1
        _Power("Input power", Float) = 10
        _Offset("Offset", Float) = 5
        _MidTone("Mid tone", Range(1,8)) = 4
        _StencilComp("Stencil comparison", Float) = 8
        _Stencil("Stencil ID", Float) = 0
        _StencilOp("Stencil operation", Float) = 0
        _StencilWriteMask("Stencil write mask", Float) = 255
        _StencilReadMask("Stencil read mask", Float) = 255
        _ColorMask("Colour mask", Float) = 15
        _UseUIAlphaClip("Use alpha clip", Float) = 1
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
            #define ENA_UI_SCREEN 1
            #include "EnaUI.hlsl"
            float _Resolution, _Exposure, _Power, _Offset, _MidTone;
            half4 frag(V i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
#if UNITY_UI_ALPHACLIP
                clip(t.a - 0.01);
#endif
                // a grid of dots, square on the screen and turned a little
                float2 p = i.screen.xy / i.screen.w; p.x *= _ScreenParams.x / _ScreenParams.y; p = float2(dot(float2(0.988771, -0.149438), p), dot(float2(0.149438, 0.988771), p)) - 0.5;
                float2 wave = sin(p * _Resolution * 100); float light = (t.r + t.g + t.b) * 0.3333 * _Exposure * _Power - _Offset + wave.x * wave.y * _MidTone;
                half4 c = saturate(float4(light.xxx, 1) * (Tint(i) + _TextureSampleAdd)); c.a *= Inside(i); return half4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
