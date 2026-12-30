// Our own version of the game's "Shader Graphs/Unlit_Dithered", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Dithered"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Texture", 2D) = "white" {}
        _Dither("Dither", Range(0,1)) = 0.9
        [HDR] _Color("Color", Color) = (0.2,0.2,0.2,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Dither;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; };
        V vert(A v) { V o; o.pos = TransformWorldToHClip(TransformObjectToWorld(v.pos.xyz)); o.screen = ComputeScreenPos(o.pos); o.uv = v.uv; return o; }
        // the 4 x 4 dot pattern of Unity's "Dither" node
        static const float kDots[16] = { 1, 9, 3, 11, 13, 5, 15, 7, 4, 12, 2, 10, 16, 8, 14, 6 };
        float Dots(float4 screen) { uint2 p = uint2(screen.xy / screen.w * _ScreenParams.xy) & 3; return kDots[p.x * 4 + p.y] / 17; }
        half4 frag(V i) : SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv); c.a = c.a * _Dither - Dots(i.screen); clip(c.a - 0.5);
            return half4(c.rgb * _Color.rgb, c.a);
        }
        ENDHLSL
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0 ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment frag
            #include "EnaShadow.hlsl"
            V shadow(A v) { V o = vert(v); o.pos = ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); return o; }
            ENDHLSL
        }
    }
}
