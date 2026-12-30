// Our own version of the game's "Shader Graphs/Ground", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Ground"
{
    Properties
    {
        Texture2DArray_efeb51be409341029743c114307b24c8("Pictures", 2DArray) = "" {}
        _Intensity("Intensity", Float) = 0.8
        _WorldScale("Metres per picture", Float) = 13
        Vector1_89608CF5("Beats per minute", Float) = 120
        Vector1_e92c571689bb4999846a4effeb47875f("Number of pictures", Float) = 4
        Vector2_add9d0e69f7e47c698c1ee8e50415fae("Offset", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 Vector2_add9d0e69f7e47c698c1ee8e50415fae; float _Intensity, _WorldScale, Vector1_89608CF5, Vector1_e92c571689bb4999846a4effeb47875f;
        CBUFFER_END
        TEXTURE2D_ARRAY(Texture2DArray_efeb51be409341029743c114307b24c8); SAMPLER(samplerTexture2DArray_efeb51be409341029743c114307b24c8);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; };
        struct V { float4 pos : SV_POSITION; float2 at : TEXCOORD0; };
        V vert(A v) { V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.at = w.xz; return o; }
        half4 frag(V i) : SV_Target
        {
            float3 uv = GroundPlace(i.at, _WorldScale, Vector2_add9d0e69f7e47c698c1ee8e50415fae.xy, Vector1_89608CF5, Vector1_e92c571689bb4999846a4effeb47875f);
            return half4(SAMPLE_TEXTURE2D_ARRAY(Texture2DArray_efeb51be409341029743c114307b24c8, samplerTexture2DArray_efeb51be409341029743c114307b24c8, uv.xy, uv.z).rgb * _Intensity, 1);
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
