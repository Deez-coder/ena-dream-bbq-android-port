// Our own version of the game's "Shader Graphs/sellerSmoke", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/SellerSmoke"
{
    Properties
    {
        Texture2DArray_efeb51be409341029743c114307b24c8("Smoke", 2DArray) = "" {}
        _Smoke_Colour("Color in the room", 3D) = "white" {}
        Vector1_e92c571689bb4999846a4effeb47875f("Pictures", Float) = 4
        _Alpha_Clip_Threshold("Alpha limit", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float Vector1_e92c571689bb4999846a4effeb47875f, _Alpha_Clip_Threshold;
        CBUFFER_END
        TEXTURE2D_ARRAY(Texture2DArray_efeb51be409341029743c114307b24c8); SAMPLER(samplerTexture2DArray_efeb51be409341029743c114307b24c8); TEXTURE3D(_Smoke_Colour); SAMPLER(sampler_Smoke_Colour);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };
        V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.uv = v.uv; o.normal = TransformObjectToWorldNormal(v.normal); return o; }
        half4 frag(V i) : SV_Target
        {
            float2 t = SAMPLE_TEXTURE2D_ARRAY(Texture2DArray_efeb51be409341029743c114307b24c8, samplerTexture2DArray_efeb51be409341029743c114307b24c8, i.uv * 0.83, frac(_Time.y) * Vector1_e92c571689bb4999846a4effeb47875f).ra;
            float facing = dot(normalize(i.normal), float3(UNITY_MATRIX_I_V._m02, UNITY_MATRIX_I_V._m12, UNITY_MATRIX_I_V._m22)); clip(t.y * facing - pow(max(_Alpha_Clip_Threshold, 0), 2.2));
            float4 k = saturate((t.x * facing - float4(0.080888, 0.108827, 0.276478, 0.498527)) * float4(35.791977, 5.964775, 4.503504, 1.994127));
            float3 c = lerp(0.01, float3(0.033707, 0.027451, 0.07451), k.x); c = lerp(c, float3(0.12549, 0.146369, 0.207843), k.y); c = lerp(c, float3(0.306493, 0.424885, 0.448113), k.z); c = lerp(c, float3(0.59434, 0.564663, 0.557894), k.w);
            return half4(c * SAMPLE_TEXTURE3D(_Smoke_Colour, sampler_Smoke_Colour, i.world).rgb, t.y * facing);
        }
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
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment frag
            #include "EnaShadow.hlsl"
            V shadow(A v) { V o = vert(v); o.pos = ShadowPos(o.world, o.normal); return o; }
            ENDHLSL
        }
    }
}
