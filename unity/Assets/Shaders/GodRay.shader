// Our own version of the game's "Shader Graphs/GodRay", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/GodRay"
{
    Properties
    {
        _LightTex("Light texture", 2D) = "white" {}
        Vector2_E279A306("Tiling", Vector) = (1,1,0,0)
        [HDR] _Color("Color", Color) = (1,1,1,1)
        _Speed("Speed", Float) = 1
        _Falloff("Falloff", Float) = 2
        _Edge("Edge", Float) = 0.9
        Vector1_8e2ce402dcc2441c9abdb3d717f709b2("Rim power", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 Vector2_E279A306, _Color;
        float _Speed, _Falloff, _Edge, Vector1_8e2ce402dcc2441c9abdb3d717f709b2;
        CBUFFER_END
        TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };
        V vert(A v) { V o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.uv = v.uv; o.col = v.col; o.normal = TransformObjectToWorldNormal(v.normal); return o; }
        half4 frag(V i) : SV_Target
        {
            float t = _Time.y * _Speed * 0.01;
            float2 scroll = float2(0, t);
        #if BOOLEAN_F3501C94_ON
            float along = 1 - i.uv.x;      // the light fades sideways over the picture
        #elif BOOLEAN_455D3A8B920E4888920BE6E69330DF8E_ON
            float along = i.uv.y;
        #else
            float along = 1 - i.uv.y;
        #endif
            float d = distance(i.world, _WorldSpaceCameraPos), fade = smoothstep(0, _Edge, pow(max(along, 1e-6), _Falloff)) * smoothstep(0, 6.7, d) * (1 - smoothstep(0, 230, d));
        #if BOOLEAN_085D1A610EB14C4B9260424CC7FBDEEB_ON
            fade *= 1 - pow(max(1 - saturate(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world))), 0), Vector1_8e2ce402dcc2441c9abdb3d717f709b2);      // softer towards the rim
        #endif
            return half4(SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, i.uv * Vector2_E279A306.xy + scroll).rgb * _Color.rgb * min(pow(max(i.col.rgb, 0), 2.2), 1) * fade, 1);
        }

        ENDHLSL
        Pass
        {
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local BOOLEAN_F3501C94_ON
            #pragma shader_feature_local BOOLEAN_085D1A610EB14C4B9260424CC7FBDEEB_ON
            #pragma shader_feature_local BOOLEAN_455D3A8B920E4888920BE6E69330DF8E_ON
            ENDHLSL
        }
    }
}
