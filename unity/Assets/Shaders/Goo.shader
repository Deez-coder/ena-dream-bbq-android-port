// Our own version of the game's "RayMarching/AmoebaGuy", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Goo"
{
    Properties
    {
        _MAX_STEPS("Steps", Float) = 100
        _MAX_DIST("Distance", Float) = 100
        _SURF_DIST("Surface", Float) = 0.001
        [NoScaleOffset] _CubeMap("Reflection", Cube) = "" {}
        _CubePower("Reflection strength", Float) = 0.1
        _LightColor("Light color", Color) = (1,1,1,1)
        _LightDirection("Light direction", Vector) = (1,2,0,0)
        _Color("Color", Color) = (1,1,1,1)
        _Opacity("Opacity", Range(0,2)) = 1
        _OutlineColor("Outline color", Color) = (0,0,0,1)
        _OutlinePower("Outline", Float) = 1
        _posHead("", Vector) = (0,0,0,0)
        _posChest("", Vector) = (0,0,0,0)
        _posWaist("", Vector) = (0,0,0,0)
        _posShoulderL("", Vector) = (0,0,0,0)
        _posShoulderR("", Vector) = (0,0,0,0)
        _posElbowL("", Vector) = (0,0,0,0)
        _posElbowR("", Vector) = (0,0,0,0)
        _posHandL("", Vector) = (0,0,0,0)
        _posHandR("", Vector) = (0,0,0,0)
        _posFootL("", Vector) = (0,0,0,0)
        _posFootR("", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _LightDirection, _LightColor, _Color, _OutlineColor;
        float4 _posHead, _posChest, _posWaist, _posShoulderL, _posShoulderR, _posElbowL, _posElbowR, _posHandL, _posHandR, _posFootL, _posFootR;      // xyz place in the box, w thickness
        float _MAX_STEPS, _MAX_DIST, _SURF_DIST, _CubePower, _Opacity, _OutlinePower;
        CBUFFER_END
        TEXTURECUBE(_CubeMap); SAMPLER(sampler_CubeMap);
        struct V { float4 pos : SV_POSITION; float3 eye : TEXCOORD0; float3 at : TEXCOORD1; float3 ray : TEXCOORD2; };
        V vert(float4 pos : POSITION) { V o; float3 w = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(w); o.eye = TransformWorldToObject(_WorldSpaceCameraPos); o.at = pos.xyz; o.ray = w - _WorldSpaceCameraPos; return o; }
        // two shapes flowing into each other
        float Melt(float a, float b) { float h = max(0.1 - abs(a - b), 0) * 10; return min(a, b) - h * h * 0.025; }
        float Limb(float3 p, float3 a, float3 b, float thick) { p -= a; b -= a; return length(p - b * saturate(dot(p, b) / dot(b, b))) - thick * 0.25; }
        float Body(float3 p)
        {
            float d = min(length(p - _posHead.xyz) - _posHead.w * 0.25, _MAX_DIST);
            d = Melt(d, Limb(p, _posChest.xyz, _posWaist.xyz, _posChest.w)); d = Melt(d, length(p - _posWaist.xyz) - _posWaist.w * 0.25);
            d = Melt(d, Limb(p, _posShoulderR.xyz, _posElbowR.xyz, _posElbowR.w)); d = Melt(d, Limb(p, _posShoulderL.xyz, _posElbowL.xyz, _posElbowL.w));
            d = Melt(d, Limb(p, _posElbowR.xyz, _posHandR.xyz, _posHandR.w)); d = Melt(d, Limb(p, _posElbowL.xyz, _posHandL.xyz, _posHandL.w));
            d = Melt(d, Limb(p, _posWaist.xyz, _posFootL.xyz, _posFootL.w)); return Melt(d, Limb(p, _posWaist.xyz, _posFootR.xyz, _posFootR.w));
        }
        half4 frag(V i) : SV_Target
        {
            float3 dir = normalize(i.at - i.eye); float far = 0; int steps = (int)_MAX_STEPS;
            [loop] for (int k = 0; k < steps; k++) { float d = Body(i.eye + dir * far); far += d; if (d < _SURF_DIST || far > _MAX_DIST) break; }
            clip(_MAX_DIST - far - 1e-4);
            float3 p = i.eye + dir * far; float2 e = float2(0.01, 0); float3 n = normalize(Body(p) - float3(Body(p - e.xyy), Body(p - e.yxy), Body(p - e.yyx)));
            float side = 1 - dot(n, -dir), edge = sqrt(clamp(side, 0.3, 1)) >= _OutlinePower ? 1 : 0;
            float3 c = _Color.rgb + smoothstep(0.6, 0.9, pow(saturate(dot(n, _LightDirection.xyz / length(_LightDirection))), 32)) * _LightColor.rgb * _LightColor.a;
            c += saturate(SAMPLE_TEXTURECUBE(_CubeMap, sampler_CubeMap, reflect(i.ray, n)).rgb * _CubePower);
            return half4(lerp(c, _OutlineColor.rgb, edge * _OutlineColor.a), saturate(sqrt(clamp(_OutlineColor.a * edge + side, 0.3, 1)) * _Opacity));
        }
        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
