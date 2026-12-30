// Our own version of Unity's "Sprites/Mask", written from what its PC program computes. It draws no colour; Unity sets the mask's stencil values itself (Sprite Mask). GPL-3.0-or-later.
// The kit can't carry Unity's: Unity keeps it in the engine's own files and never puts it into a bundle.
Shader "EnaPort/SpriteMask"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        _Cutoff("Cut-off", Range(0, 1)) = 0
        _Color("Tint", Color) = (1,1,1,0.2)
        PixelSnap("Pixel snap", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Pass
        {
            Blend One Zero ColorMask 0 ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            float _Cutoff;      // set by each Sprite Mask, so not in the material's own block
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 pos : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(pos.xyz); o.uv = uv; return o; }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
