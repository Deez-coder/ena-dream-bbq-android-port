// Our own version of the game's "Shader Graphs/BloodOcean", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/BloodOcean"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        Color_9b946cd3315145529c0a84b8507e661a("Edge color", Color) = (0,0,0,0)
        Vector1_9ceadd1262df493d8a9d8607d056888e("Wave height", Float) = 0
        Vector1_38f9f3dcf2b848ac91f6ca4834df44f2("Rim depth", Float) = 1
        Vector1_5a1582d2c16a4e84b50f853f862a0c8e("Fade distance", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #define EDGE Color_9b946cd3315145529c0a84b8507e661a.rgb
        CBUFFER_START(UnityPerMaterial)
        float4 Color_9b946cd3315145529c0a84b8507e661a;
        float Vector1_9ceadd1262df493d8a9d8607d056888e, Vector1_38f9f3dcf2b848ac91f6ca4834df44f2, Vector1_5a1582d2c16a4e84b50f853f862a0c8e;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float3 view : TEXCOORD3; float4 screen : TEXCOORD4; };
        float Wave(float3 world, float speed, float scale) { return GradientNoise(world.xz + float2(0, _Time.y * speed), scale); }
        float3 Moved(A v) { float3 p = v.pos.xyz; p.z += Vector1_9ceadd1262df493d8a9d8607d056888e * Wave(TransformObjectToWorld(p), 1, 0.25); return p; }
        V vert(A v) { V o; o.world = TransformObjectToWorld(Moved(v)); o.pos = TransformWorldToHClip(o.world); o.screen = ComputeScreenPos(o.pos); o.uv = v.uv; o.normal = TransformObjectToWorldNormal(v.normal); o.view = GetWorldSpaceViewDir(o.world); return o; }
        half4 frag(V i) : SV_Target
        {
            float alpha = smoothstep(0, 1, 2 * (1 - saturate(distance(i.world, _WorldSpaceCameraPos) / Vector1_5a1582d2c16a4e84b50f853f862a0c8e)));
            float3 n = normalize(i.normal), view = normalize(i.view), dx = ddx(i.world), dy = ddy(i.world), a = cross(dy, n), b = cross(n, dx);
            // small waves: the surface direction from how a height changes over the screen
            float high = (Wave(i.world, 1, 0.25) + Wave(i.world, -0.75, 0.25)) * 0.5, d = dot(dx, a); float3 lean = (ddx(high) * a + ddy(high) * b) * (d < 0 ? -1 : 1) / max(abs(d), 1e-10);
            float glow = pow(max(1 - saturate(dot(normalize(n - 0.8 * lean), view)), 0), 33.1), rim = pow(max(1 - saturate(dot(normalize(n - 1.07 * lean), view)), 0), 4.4);
            float shore = 1 - saturate(DepthBehind(i.screen) / Vector1_38f9f3dcf2b848ac91f6ca4834df44f2);      // the wave part is at most 0.8: with shore below a half it can't reach 0.4
            [branch] if (shore > 0.5) rim = min(rim + smoothstep(0.4, 0.5, (Wave(i.world, -0.5, 1) * 0.25 + 0.5) * shore), 1);
            float3 base = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv * 4 + float2(0, _Time.y * 0.003)).rgb;
            float3 c = base * lerp(1, EDGE * (1 - glow), rim);      // the game mixes in a reflection by "glow", but its picture is missing: black
            return half4(c, alpha);
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #include "EnaShadow.hlsl"
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(Moved(v)), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
