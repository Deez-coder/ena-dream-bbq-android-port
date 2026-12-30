// Our own version of the game's "Unlit/CustomUnlitMaster", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Master"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _Cutoff("Cutoff", Range(0,1)) = 0.5
        _ScrollSpeed("Scroll", Vector) = (0,0,0,0)
        _FogColor("Fog color", Color) = (0,0,0,1)
        _FogStart("Fog start", Float) = 0
        _FogEnd("Fog end", Float) = 1
        [NoScaleOffset] _FogSkybox("Fog sky", Cube) = "white" {}
        _SrcBlend("", Float) = 1
        _DstBlend("", Float) = 0
        _ZWrite("", Float) = 1
        _Cull("", Float) = 2
        _StencilRef("", Float) = 0
        _StencilComp("", Float) = 0
        _StencilPass("", Float) = 0
        _Vertex("", Float) = 0
        _VertexAlpha("", Float) = 0
        _Filter("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST, _MainTex_TexelSize, _Color, _ScrollSpeed;
        float4 _FogColor, _FogSkybox_TexelSize;
        float _Cutoff, _FogStart, _FogEnd;
        CBUFFER_END
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURECUBE(_FogSkybox); SAMPLER(sampler_FogSkybox);
        struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR;
        #if CUSTOMFOG
            float3 world : TEXCOORD1;
        #elif SCENEFOG
            float clip : TEXCOORD1;
        #endif
        };
        V vert(A v)
        {
            V o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw + _Time.x * _ScrollSpeed.xy;
        #if VERTEX_SRGB
            o.col = v.col;
        #else
            o.col = pow(max(v.col, 0), 2.2);
        #endif
        #if CUSTOMFOG
            o.world = TransformObjectToWorld(v.pos.xyz);
        #elif SCENEFOG
            o.clip = o.pos.z;
        #endif
            return o;
        }
        half4 frag(V i) : SV_Target
        {
        #if _FILTER_POINT
            float2 uv = PixelUV(i.uv, _MainTex_TexelSize);
        #else
            float2 uv = i.uv;
        #endif
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * _Color;
        #if _ALPHATEST_ON
            clip(c.a - _Cutoff);
        #endif
        #if _VERTEX_MULTIPLY
            c.rgb *= i.col.rgb;
        #elif _VERTEX_ADD
            c.rgb += i.col.rgb;
        #endif
        #if _VERTEXALPHA_RED
            c.a *= saturate(i.col.r);
        #elif _VERTEXALPHA_ALPHA
            c.a *= saturate(i.col.a);
        #endif
        #if CUSTOMFOG
            // the game's own fog, by distance; a material can have a sky picture for its color (a white dot means none)
            float3 to = i.world - _WorldSpaceCameraPos, sky = _FogColor.rgb; float fog = 1 - saturate((_FogEnd - length(to)) / (_FogEnd - _FogStart));
            [branch] if (_FogSkybox_TexelSize.x < 0.9) sky *= SAMPLE_TEXTURECUBE_LOD(_FogSkybox, sampler_FogSkybox, to, 0).rgb;
            c.rgb = lerp(c.rgb, sky, fog);
        #if !_ALPHAAFFECTSFOG_ON
            c.a = saturate(c.a + fog);
        #endif
        #elif SCENEFOG && FOG_EXP2
            c.rgb = lerp(unity_FogColor.rgb, c.rgb, FogLeft(i.clip));
        #endif
            return c;
        }

        ENDHLSL
        Pass
        {
            Blend [_SrcBlend] [_DstBlend] ZWrite [_ZWrite] Cull [_Cull] Stencil { Ref [_StencilRef] Comp [_StencilComp] Pass [_StencilPass] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ FOG_EXP2
            #pragma shader_feature_local VERTEX_SRGB
            #pragma shader_feature_local _ CUSTOMFOG SCENEFOG
            #pragma shader_feature_local _ALPHAAFFECTSFOG_ON
            #pragma shader_feature_local _FILTER_POINT
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _ _VERTEX_MULTIPLY _VERTEX_ADD
            #pragma shader_feature_local _ _VERTEXALPHA_RED _VERTEXALPHA_ALPHA
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma shader_feature_local VERTEX_SRGB
            #pragma shader_feature_local _ CUSTOMFOG SCENEFOG
            #pragma shader_feature_local _ALPHAAFFECTSFOG_ON
            #pragma shader_feature_local _FILTER_POINT
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _ _VERTEX_MULTIPLY _VERTEX_ADD
            #pragma shader_feature_local _ _VERTEXALPHA_RED _VERTEXALPHA_ALPHA
            half4 fragDepth(V i) : SV_Target { frag(i); return 0; }
            ENDHLSL
        }
    }
}
