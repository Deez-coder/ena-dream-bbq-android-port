// The shadow pass of our solid shaders: moves the surface by the game's bias, as Unity's own passes do. Needs Ena.hlsl. GPL-3.0-or-later.
#ifndef ENA_SHADOW_INCLUDED
#define ENA_SHADOW_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float4 ShadowPos(float3 world, float3 normal)
{
    float4 p = TransformWorldToHClip(ApplyShadowBias(world, normal, _LightDirection));
#if UNITY_REVERSED_Z
    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
#else
    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return p;
}
#endif
