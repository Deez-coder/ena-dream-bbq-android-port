// Our own version of the game's "UI/Menu_Scrolling_Tiles", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/UiTiles"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        _ScaleX("Scale X", Range(-32,32)) = 1
        _ScaleY("Scale Y", Range(-32,32)) = 1
        _SpeedX("Speed X", Range(-16,16)) = 1
        _SpeedY("Speed Y", Range(-16,16)) = 1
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
            float _ScaleX, _ScaleY, _SpeedX, _SpeedY;
            half4 frag(V i) : SV_Target
            {
                float2 uv = fmod(i.uv * float2(_ScaleX, _ScaleY) + fmod(float2(_SpeedX, _SpeedY) * _Time.x, 1), 1);
                half4 c = Tint(i) * (tex2D(_MainTex, uv) + _TextureSampleAdd); c.a *= Inside(i); Cut(c.a); return half4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
