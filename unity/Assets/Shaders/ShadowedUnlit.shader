// Our own version of the game's "Unlit/Unlit Recieve Shadows", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/ShadowedUnlit"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        _ShadowPower("Light left in the shadow", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseMap_TexelSize, _BaseColor;
        float _ShadowPower;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float3 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 col : TEXCOORD2; };
            V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.col = v.col; return o; }
            half4 frag(V i) : SV_Target
            {
                float3 light = saturate(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world)) * _MainLightColor.rgb + _ShadowPower);
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, PixelUV(i.uv, _BaseMap_TexelSize)).rgb * _BaseColor.rgb * light * i.col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #include "EnaShadow.hlsl"
            float4 shadow(float4 pos : POSITION, float3 normal : NORMAL) : SV_POSITION { return ShadowPos(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(normal)); }
            half4 none() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment none
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformWorldToHClip(TransformObjectToWorld(pos.xyz)); }
            half4 none() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
