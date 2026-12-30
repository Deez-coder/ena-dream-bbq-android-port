// Our own version of the game's "Shader Graphs/SimpleCel_Transparent", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Glass"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _BaseColor("Color", Color) = (1,1,1,1)
        _ShadowEdge("Shadow edge", Float) = 0.4
        _ShadowSmoothness("Shadow smoothness", Float) = 0
        _ShadowColor("Shadow colour", Color) = (0,0,0,1)
        _LightOffset("Light offset", Vector) = (0,0,0,0)
        _Normal("Normal", 2D) = "bump" {}
        _NormalStrength("Normal strength", Float) = 1
        _Smoothness("Smoothness", Float) = 0.5
        _Specular("Specular", Color) = (1,1,1,0)
        _SpecularEdge("Specular edge", Float) = 1
        _OutlineColor("Outline colour", Color) = (0,0,0,0)
        _OutlineWidth("Outline width", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Normal_TexelSize;
        float4 _MainTex_TexelSize, _BaseColor, _ShadowColor, _LightOffset, _Specular, _OutlineColor;
        float _ShadowEdge, _ShadowSmoothness, _NormalStrength, _Smoothness, _SpecularEdge, _OutlineWidth;
        CBUFFER_END
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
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
            float rim = saturate((step(_OutlineWidth, pow(max(1 - saturate(dot(flat, view)), 1e-6), 2.15)) - shade) * _OutlineColor.a);
            float alpha = saturate(tex.a * _BaseColor.a); clip(alpha - 0.1);
            float gloss = max(_Smoothness * 100, 3), spec = smoothstep(0, max(_SpecularEdge, 1e-5), pow(max(saturate(dot(normalize(light + view), n)), 1e-6), gloss * gloss)), edge = 1 - saturate(dot(n, view)); edge *= edge;
            float3 tint = _Specular.rgb; tint = lerp(tint, 1, edge) * spec * _Specular.a;
            float3 c = lerp(base, _ShadowColor.rgb, shade * _ShadowColor.a) + (1 - shade) * tint;
            return half4(lerp(c, _OutlineColor.rgb, rim), alpha);
        }

        ENDHLSL
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
}
