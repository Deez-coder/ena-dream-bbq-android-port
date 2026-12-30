// Our own version of the game's "UI/GammaPostProcessed", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/UiGamma"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        _GammaValue("Gamma", Range(0,2)) = 1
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
            float _GammaValue;
            half4 frag(V i) : SV_Target
            {
                half4 c = Tint(i) * (tex2D(_MainTex, i.uv) + _TextureSampleAdd); c.a *= Inside(i); Cut(c.a); return half4(pow(max(c.rgb * c.a, 0), 1 / _GammaValue), c.a);
            }
            ENDHLSL
        }
    }
}
