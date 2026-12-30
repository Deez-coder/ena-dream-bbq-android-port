// Our own version of the game's "Shader Graphs/SimpleCel", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Cel"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        [HDR] _BaseColor("Color", Color) = (1,1,1,1)
        _ShadowEdge("Shadow edge", Float) = 0.4
        _ShadowSmoothness("Shadow smoothness", Float) = 0
        _ShadowColor("Shadow colour", Color) = (0,0,0,1)
        _LightOffset("Light offset", Vector) = (0,0,0,0)
        _Normal("Normal", 2D) = "bump" {}
        _NormalStrength("Normal strength", Float) = 1
        _Smoothness("Smoothness", Float) = 0.5
        [HDR] _Specular("Specular", Color) = (1,1,1,0)
        Texture2D_DEADE21("Specular colour", 2D) = "white" {}
        _SpecularEdge("Specular edge", Float) = 1
        _OutlineColor("Outline colour", Color) = (0,0,0,0)
        _OutlineEdge("Outline edge", Float) = 0.5
        Vector1_62E9ADBC("Outline smoothness", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Normal_TexelSize;
        float4 _MainTex_TexelSize, _BaseColor, _ShadowColor, _LightOffset, _Specular, _OutlineColor;
        float _ShadowEdge, _ShadowSmoothness, _NormalStrength, _Smoothness, _SpecularEdge, _OutlineEdge, Vector1_62E9ADBC;
        CBUFFER_END
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_Normal); SAMPLER(sampler_Normal); TEXTURE2D(Texture2D_DEADE21); SAMPLER(samplerTexture2D_DEADE21);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float3 normal : TEXCOORD1; float4 tangent : TEXCOORD2; float3 view : TEXCOORD3; };
        V vert(A v)
        {
            V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.uv = v.uv; o.col = v.col; o.view = _WorldSpaceCameraPos - w;
            o.normal = TransformObjectToWorldNormal(v.normal); o.tangent = float4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w); return o;
        }
        half4 frag(V i) : SV_Target
        {
            float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, PixelUV(i.uv, _MainTex_TexelSize)); float3 base = tex.rgb * _BaseColor.rgb;
            float3 flat = normalize(i.normal), view = normalize(i.view);
            float3 n = ToWorld(BumpOf(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, i.uv), _NormalStrength, _Normal_TexelSize), i.normal, i.tangent), light = normalize(_WorldSpaceLightPos0.xyz + _LightOffset.xyz);
            float shade = smoothstep(1 - _ShadowEdge, 1 - _ShadowEdge + max(_ShadowSmoothness, 1e-5), 1 - 0.5 * (dot(light, n) + 1));
            float rim = saturate((smoothstep(1 - _OutlineEdge, 1 - _OutlineEdge + max(Vector1_62E9ADBC, 1e-5), pow(max(1 - saturate(dot(flat, view)), 1e-6), 2.15)) - shade) * _OutlineColor.a);
            float alpha = tex.a + rim; clip(alpha - 0.1);
            float gloss = max(_Smoothness * 100, 3), spec = smoothstep(0, max(_SpecularEdge, 1e-37), pow(max(saturate(dot(normalize(light + view), n)), 1e-6), gloss * gloss)), edge = 1 - saturate(dot(n, view)); edge *= edge;
            float3 tint = SAMPLE_TEXTURE2D(Texture2D_DEADE21, samplerTexture2D_DEADE21, i.uv).rgb * _Specular.rgb; tint = lerp(tint, 1, edge) * spec * _Specular.a;
            float3 c = lerp(base, _ShadowColor.rgb, shade * _ShadowColor.a) + (1 - shade) * tint;
            return half4(saturate(lerp(c, _OutlineColor.rgb, rim) * pow(max(i.col.rgb, 0), 2.2)), alpha);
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
            #pragma fragment fragDepth
            half4 fragDepth(V i) : SV_Target { frag(i); return 0; }
            ENDHLSL
        }
    }
}
