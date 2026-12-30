// Shared by our versions of the game's interface shaders: everything around the colour, as in Unity's own "UI/Default". GPL-3.0-or-later.
// ENA_UI_SCREEN adds the place on the screen, ENA_UI_OLD is the older kind (hard clip edges, vertex colours always as they come).
#ifndef ENA_UI_INCLUDED
#define ENA_UI_INCLUDED
#include "UnityCG.cginc"
#include "UnityUI.cginc"
sampler2D _MainTex; float4 _MainTex_ST, _ClipRect; half4 _Color, _TextureSampleAdd; float _UIMaskSoftnessX, _UIMaskSoftnessY; int _UIVertexColorAlwaysGammaSpace;
struct A { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
struct V
{
    float4 pos : SV_POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; float4 mask : TEXCOORD1;
#if ENA_UI_SCREEN
    float4 screen : TEXCOORD2;
#endif
};
V vert(A v)
{
    V o; o.pos = UnityObjectToClipPos(v.pos); o.uv = TRANSFORM_TEX(v.uv, _MainTex);
#if ENA_UI_OLD
    o.mask = v.pos;
#else
    if (_UIVertexColorAlwaysGammaSpace) v.col.rgb = UIGammaToLinear(v.col.rgb);
    float2 pixel = o.pos.w / abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy)); float4 area = clamp(_ClipRect, -2e10, 2e10);
    o.mask = float4(v.pos.xy * 2 - area.xy - area.zw, 0.25 / (0.25 * float2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixel)));
#endif
#if ENA_UI_SCREEN
    o.screen = ComputeScreenPos(o.pos);
#endif
    o.col = v.col * _Color; return o;
}
// The colour from the element, its alpha in whole steps of 1/255 so that a fade ends at exactly 0.
half4 Tint(V i) { return half4(i.col.rgb, round(i.col.a * 255) * (1 / 255.0)); }
// How much of this pixel the surrounding mask leaves.
half Inside(V i)
{
#if !UNITY_UI_CLIP_RECT
    return 1;
#elif ENA_UI_OLD
    return UnityGet2DClipping(i.mask.xy, _ClipRect);
#else
    half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw); return m.x * m.y;
#endif
}
void Cut(half alpha)
{
#if UNITY_UI_ALPHACLIP
    clip(alpha - 0.001);
#endif
}
#endif
