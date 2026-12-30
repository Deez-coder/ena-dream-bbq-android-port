// Our own version of the game's "Shader Graphs/FauxSkybox", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/CubeSky"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Sky", Cube) = "" {}
        _Rotation("Rotation", Range(0,360)) = 0
        [NoScaleOffset] Cubemap_1e7e2af2fe1142c2823816db06747c18("Other sky", Cube) = "" {}
        Vector1_5ece39e1b55843bea416b849bf919d87("Blend", Range(0,1)) = 0
        Vector3_ff6abfc4074b4afa82c3020dbb394971("Offset", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 Vector3_ff6abfc4074b4afa82c3020dbb394971;
        float _Rotation, Vector1_5ece39e1b55843bea416b849bf919d87;
        CBUFFER_END
        TEXTURECUBE(_MainTex); SAMPLER(sampler_MainTex); TEXTURECUBE(Cubemap_1e7e2af2fe1142c2823816db06747c18); SAMPLER(samplerCubemap_1e7e2af2fe1142c2823816db06747c18);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; };
        struct V { float4 pos : SV_POSITION; float3 view : TEXCOORD0; };
        V vert(A v) { V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.view = GetWorldSpaceViewDir(w); return o; }
        half4 frag(V i) : SV_Target
        {
            float3 v = normalize(i.view) + Vector3_ff6abfc4074b4afa82c3020dbb394971.xyz; float s, c; sincos(radians(_Rotation), s, c);
            float3 to = float3(-c * v.x - s * v.z, -v.y, s * v.x - c * v.z); to *= 2 * dot(to, to) - 1;
            return half4(lerp(SAMPLE_TEXTURECUBE_LOD(_MainTex, sampler_MainTex, to, 0).rgb, SAMPLE_TEXTURECUBE_LOD(Cubemap_1e7e2af2fe1142c2823816db06747c18, samplerCubemap_1e7e2af2fe1142c2823816db06747c18, to, 0).rgb, Vector1_5ece39e1b55843bea416b849bf919d87), 1);
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment none
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #include "EnaShadow.hlsl"
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
