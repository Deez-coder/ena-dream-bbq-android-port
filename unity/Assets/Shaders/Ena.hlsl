// Shared by our versions of the game's shaders. GPL-3.0-or-later.
#ifndef ENA_INCLUDED
#define ENA_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

// Hard-edged pixels with edges one screen pixel wide: a filtered texture sampled at texel centres except in a thin band between them.
float2 PixelUV(float2 uv, float4 texel)
{
    float2 p = uv * texel.zw, w = max(fwidth(p), 1e-5), middle = floor(p - 0.5) + 0.5;
    return (middle + smoothstep(0.5 - 0.5 * w, 0.5 + 0.5 * w, p - middle)) * texel.xy;
}
// Distance along the view between this pixel and what lies behind it.
float DepthBehind(float4 screen) { return LinearEyeDepth(SampleSceneDepth(screen.xy / screen.w), _ZBufferParams) - screen.w; }
// Unity's scene fog, the "exponential squared" kind: how much of the colour is left. Only the level Core switches it on (black). Takes the z of the clip-space position, as the game's programs do.
float FogLeft(float z) { float f = UNITY_Z_0_FAR_FROM_CLIPSPACE(z) * unity_FogParams.x; return saturate(exp2(-f * f)); }
// The game's lit shaders read this light variable of Unity's older renderer, not URP's _MainLightPosition. Unity still sets it, for the sky.
float4 _WorldSpaceLightPos0;
// The noise Unity's shader editor makes ("Gradient Noise", version 12).
float2 NoiseDir(float2 p) { p = fmod(p, 289); float x = fmod((34 * p.x + 1) * p.x, 289) + p.y; x = fmod((34 * x + 1) * x, 289); x = frac(x / 41) * 2 - 1; return normalize(float2(x - floor(x + 0.5), abs(x) - 0.5)); }
float GradientNoise(float2 uv, float scale)
{
    float2 p = uv * scale, i = floor(p), f = frac(p), w = f * f * f * (f * (f * 6 - 15) + 10);
    float a = dot(NoiseDir(i), f), b = dot(NoiseDir(i + float2(0, 1)), f - float2(0, 1)), c = dot(NoiseDir(i + float2(1, 0)), f - float2(1, 0)), d = dot(NoiseDir(i + 1), f - 1);
    return lerp(lerp(a, b, w.y), lerp(c, d, w.y), w.x) + 0.5;
}
// Its "Voronoi" node: distance to the nearest of one moving point per cell.
float Cells(float2 uv, float turn, float density)
{
    float2 g = floor(uv * density), f = frac(uv * density); float near = 8;
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { float2 c = float2(x, y), h = frac(sin(float2(dot(g + c, float2(47.63, 89.98)), dot(g + c, float2(15.27, 99.41))))) * turn; near = min(near, length(c + float2(sin(h.x), cos(h.y)) * 0.5 + 0.5 - f)); }
    return near;
}
// The game's bump maps are the PC kind: x in alpha times red, y in green. strength as in Shader Graph's "Normal Strength".
// size = the map's _TexelSize: a material without a map gets Unity's blank 4x4 one, whose values are not the same on every platform, so it counts as flat.
float3 BumpOf(float4 t, float strength, float4 size) { if (size.z <= 4) t = float4(127, 127, 255, 255) / 255; float3 n; n.xy = float2(t.a * t.r, t.g) * 2 - 1; n.z = sqrt(1 - min(dot(n.xy, n.xy), 1)); return normalize(float3(n.xy * strength, lerp(1, n.z, saturate(strength)))); }
float3 ToWorld(float3 bump, float3 normal, float4 tangent) { return normalize(bump.x * tangent.xyz + bump.y * cross(normal, tangent.xyz) * (tangent.w > 0 ? 1 : -1) * GetOddNegativeScale() + bump.z * normal); }
// Where a floor of moving pictures reads its texture array: the place on the ground (one picture is "metres" wide) and the picture of this beat.
float3 GroundPlace(float2 at, float metres, float2 offset, float beats, float count) { return float3(frac((at + 6.5) / metres) + offset, fmod(floor(_Time.y * beats / 60) / count, 1) * count); }
#endif
