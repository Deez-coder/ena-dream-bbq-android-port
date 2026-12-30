// Our own version of the game's "Shader Graphs/Door3_VFX", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/DoorVfx"
{
    Properties
    {
        Texture2D_1177EF13("Trail", 2D) = "white" {}
        [HDR] _Color("Color", Color) = (0,0,0,0)
        _Speed("Speed", Float) = 0.4
        Vector1_9662463E("Hide", Range(0,1)) = 0
        Texture2D_4574e7af7d454707b10ee0f08fc5f805("Normal", 2D) = "white" {}
        _SampleTexture2D_78cbd27765fc738c9c956751d6e0bb9d_Texture_1("Noise", 2D) = "white" {}
        _SampleTexture2D_0c8351f013c5658e8d7333d40cbf0fbc_Texture_1("Moving noise", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
        #define TRAIL Texture2D_1177EF13
        #define BUMP Texture2D_4574e7af7d454707b10ee0f08fc5f805
        #define STILL _SampleTexture2D_78cbd27765fc738c9c956751d6e0bb9d_Texture_1
        #define MOVING _SampleTexture2D_0c8351f013c5658e8d7333d40cbf0fbc_Texture_1
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Speed, Vector1_9662463E;
        CBUFFER_END
        TEXTURE2D(TRAIL); TEXTURE2D(BUMP); TEXTURE2D(STILL); TEXTURE2D(MOVING);
        SAMPLER(samplerTexture2D_1177EF13); SAMPLER(samplerTexture2D_4574e7af7d454707b10ee0f08fc5f805); SAMPLER(sampler_SampleTexture2D_78cbd27765fc738c9c956751d6e0bb9d_Texture_1); SAMPLER(sampler_SampleTexture2D_0c8351f013c5658e8d7333d40cbf0fbc_Texture_1);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; };
        V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.screen = ComputeScreenPos(o.pos); o.uv = v.uv; return o; }
        half4 frag(V i) : SV_Target
        {
            float s = _Time.y * _Speed, hide = Vector1_9662463E, open = smoothstep(hide, 1.35, i.uv.x), bend = smoothstep(hide, 4.99, i.uv.x); float2 at = i.uv + float2(s, 0), screen = i.screen.xy / i.screen.w;
            float trail = SAMPLE_TEXTURE2D(TRAIL, samplerTexture2D_1177EF13, i.uv * float2(1, 3.56) + s).a;
            float4 b = SAMPLE_TEXTURE2D(BUMP, samplerTexture2D_4574e7af7d454707b10ee0f08fc5f805, at); float2 n = float2(b.r * b.a, b.g) * 2 - 1; float up = lerp(1, sqrt(1 - min(dot(n, n), 1)), min(bend, 1)); n *= bend;
            float3 behind = SampleSceneColor(screen * (up - dot(screen, n)) + n);
            float beat = smoothstep(0.26, 1, 2 * dot(SAMPLE_TEXTURE2D(MOVING, sampler_SampleTexture2D_0c8351f013c5658e8d7333d40cbf0fbc_Texture_1, at).rgb, 1));
            float3 c = beat * smoothstep(-0.41, 1, SAMPLE_TEXTURE2D(STILL, sampler_SampleTexture2D_78cbd27765fc738c9c956751d6e0bb9d_Texture_1, i.uv).rgb) * open * _Color.rgb + _Color.rgb * 0.1 * trail + smoothstep(0, 2.17, i.uv.x);
            return half4(open * 20 * c + behind, 1 - hide);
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
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
