// Our own version of the game's "Skybox/FauxSkybox_point", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/FauxSky"
{
    Properties
    {
        _Tint("Tint", Color) = (0.5,0.5,0.5,0.5)
        _Exposure("Exposure", Float) = 1
        _Rotation("Rotation", Float) = 0
        _MainTex("Panorama", 2D) = "grey" {}
        _AltTex("Other panorama", 2D) = "grey" {}
        _Elevation("Elevation", Float) = 0
        _AltBlend("Blend", Float) = 0
        _Opacity("Opacity", Float) = 1
        _SkySrc("", Float) = 5      // Screens.cs makes it 1 and 0 while the sky is solid: then the chip can skip what lies behind other things
        _SkyDst("", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Tint, _MainTex_TexelSize, _MainTex_HDR, _AltTex_TexelSize, _AltTex_HDR;
        float _Exposure, _Rotation, _Elevation, _AltBlend, _Opacity;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_AltTex); SAMPLER(sampler_AltTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; };
        struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
        V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.normal = mul((float3x3)UNITY_MATRIX_M, v.normal); return o; }
        float3 Decode(float4 c, float4 hdr) { return c.rgb * hdr.x * pow(max(hdr.w * (c.a - 1) + 1, 1e-6), hdr.y); }
        half4 frag(V i) : SV_Target
        {
            // nearer than 1 m the picture follows the surface instead of the view
            float3 to = _WorldSpaceCameraPos - i.world; float d = length(to); to = normalize(lerp(i.normal, to / max(d, 1e-5), min(d, 1)));
            float2 uv = float2(frac(1 - (atan2(to.z, to.x) / TWO_PI + 0.5) + _Rotation / 360), saturate(1 - (asin(clamp(to.y, -1, 1)) / PI + 0.5 + _Elevation * 0.01)));
            // only the picture that shows (mostly one of the two)
            float3 a = 0, b = 0;
            [branch] if (_AltBlend != 1) a = Decode(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(uv, _MainTex_TexelSize)), _MainTex_HDR);
            [branch] if (_AltBlend != 0) b = Decode(SAMPLE_TEXTURE2D(_AltTex, sampler_AltTex, PixelUV(uv, _AltTex_TexelSize)), _AltTex_HDR);
            float alpha = 1;
        #if !_ALPHACLIP
            alpha = _Opacity;
        #endif
            return half4(lerp(a, b, _AltBlend) * _Tint.rgb * 4.594794 * _Exposure, alpha);
        }

        ENDHLSL
        Pass
        {
            Blend [_SkySrc] [_SkyDst]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHACLIP
            ENDHLSL
        }
    }
}
