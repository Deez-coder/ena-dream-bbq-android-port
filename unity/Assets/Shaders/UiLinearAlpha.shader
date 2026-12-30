// Our own version of the game's "UI/ColorSpaceCorrectedAlpha", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/UiLinearAlpha"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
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
            half4 frag(V i) : SV_Target      // see-through as if blended in gamma
            {
                half4 c = Tint(i) * (tex2D(_MainTex, i.uv) + _TextureSampleAdd); c.a *= Inside(i); Cut(c.a); c.a = pow(max(c.a, 0), 2.2); return half4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
