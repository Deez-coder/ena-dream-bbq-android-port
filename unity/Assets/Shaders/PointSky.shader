// Our own version of the game's "Skybox/skybox_point", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/PointSky"
{
    Properties
    {
        _Tint("Tint", Color) = (0.5,0.5,0.5,0.5)
        [Gamma] _Exposure("Exposure", Range(0,8)) = 1
        _Rotation("Rotation", Range(0,360)) = 0
        [NoScaleOffset] _MainTex("Panorama", 2D) = "grey" {}
        _Mapping("Mapping", Float) = 1
        _ImageType("Image type", Float) = 0
        _MirrorOnBack("Mirror on back", Float) = 0
        _Layout("3D layout", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_TexelSize, _MainTex_HDR, _Tint;
            float _Exposure, _Rotation;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct V { float4 pos : SV_POSITION; float3 to : TEXCOORD0; };
            V vert(float4 pos : POSITION) { V o; float s, c; sincos(radians(_Rotation), s, c); o.to = pos.xyz; o.pos = TransformObjectToHClip(float3(c * pos.x - s * pos.z, pos.y, s * pos.x + c * pos.z)); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 to = normalize(i.to); float2 uv = float2(0.5 - atan2(to.z, to.x) / TWO_PI, 1 - acos(clamp(to.y, -1, 1)) / PI);
                float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(uv, _MainTex_TexelSize));
                return half4(c.rgb * _MainTex_HDR.x * pow(max(_MainTex_HDR.w * (c.a - 1) + 1, 1e-6), _MainTex_HDR.y) * _Tint.rgb * 4.594794 * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
