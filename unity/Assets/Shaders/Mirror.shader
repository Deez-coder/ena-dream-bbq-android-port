// Our own version of the game's "Shader Graphs/Unlit_ReflectionMapping", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Mirror"
{
    Properties
    {
        Vector1_0fd23796785f4397981f8d282fe529f6("Scale", Float) = 1
        Texture2D_5b5588ddb8394e1cba3d2aedcf028dbe("Reflection", 2D) = "white" {}
        Vector3_9e5c010a41b9496d88c145089c02502c("Axis", Vector) = (1,0,0,0)
        Vector1_ec7f183cb369444ea475c05089753a80("Turn", Float) = 0
        _NormalMap("Normal", 2D) = "bump" {}
        _NormalStrength("Normal strength", Float) = 1
        Color_88492e55fd6441aba658bca68c7a0eb6("Color", Color) = (1,1,1,0)
        Vector1_72537decf71c480ba0aae490336741af("Haze", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _NormalMap_TexelSize;
            float4 Vector3_9e5c010a41b9496d88c145089c02502c, Color_88492e55fd6441aba658bca68c7a0eb6;
            float Vector1_0fd23796785f4397981f8d282fe529f6, Vector1_ec7f183cb369444ea475c05089753a80, _NormalStrength, Vector1_72537decf71c480ba0aae490336741af;
            CBUFFER_END
            TEXTURE2D(Texture2D_5b5588ddb8394e1cba3d2aedcf028dbe); SAMPLER(samplerTexture2D_5b5588ddb8394e1cba3d2aedcf028dbe); TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            struct A { float4 pos : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float4 tangent : TEXCOORD3; };
            V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.uv = v.uv; o.normal = TransformObjectToWorldNormal(v.normal); o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w); return o; }
            half4 frag(V i) : SV_Target
            {
                // the view, reflected and turned in the object's own directions, picks a place in a flat picture
                float3 n = normalize(mul((float3x3)UNITY_MATRIX_I_M, ToWorld(BumpOf(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv), _NormalStrength, _NormalMap_TexelSize), i.normal, i.tangent)));
                float3 r = reflect(normalize(mul((float3x3)UNITY_MATRIX_I_M, _WorldSpaceCameraPos - i.world)), n), a = normalize(Vector3_9e5c010a41b9496d88c145089c02502c.xyz);
                float s, c; sincos(radians(Vector1_ec7f183cb369444ea475c05089753a80), s, c); r = r * c + cross(a, r) * s + a * dot(a, r) * (1 - c);
                float3 tint = Color_88492e55fd6441aba658bca68c7a0eb6.rgb;
                return half4(lerp(SAMPLE_TEXTURE2D(Texture2D_5b5588ddb8394e1cba3d2aedcf028dbe, samplerTexture2D_5b5588ddb8394e1cba3d2aedcf028dbe, r.xy * Vector1_0fd23796785f4397981f8d282fe529f6).rgb * tint, tint, Vector1_72537decf71c480ba0aae490336741af), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _NormalMap_TexelSize;
            float4 Vector3_9e5c010a41b9496d88c145089c02502c, Color_88492e55fd6441aba658bca68c7a0eb6;
            float Vector1_0fd23796785f4397981f8d282fe529f6, Vector1_ec7f183cb369444ea475c05089753a80, _NormalStrength, Vector1_72537decf71c480ba0aae490336741af;
            CBUFFER_END
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
