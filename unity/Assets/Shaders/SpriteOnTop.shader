// Our own version of the game's "Sprites/Default_ZForce", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/SpriteOnTop"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        PixelSnap("Pixel snap", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.col = v.col * _Color; o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target { float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.col; return half4(c.rgb * c.a, c.a); }
            ENDHLSL
        }
    }
}
