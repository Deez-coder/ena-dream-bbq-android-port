// Our own version of the game's "Shader Graphs/ColoredDisplacement", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/Wobble"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (0,0,0,0)
        _Amplitude("Amplitude", Float) = 0.1
        Vector1_6C61A867("Frequency", Float) = 2
        Vector1_19FF0567("Speed", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Color;
        float _Amplitude, Vector1_6C61A867, Vector1_19FF0567;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 normal : NORMAL; };
        float3 Moved(A v)
        {
            float2 at = TransformObjectToWorld(v.pos.xyz).xy; float s = _Time.y * Vector1_19FF0567;
            return v.pos.xyz + v.normal * pow(max(Cells(at + s, 5.78, Vector1_6C61A867), 0), Cells(at - 0.4 * s, 19.3, 2.86)) * GradientNoise(at + s, 5.88) * _Amplitude;
        }
        float4 vert(A v) : SV_POSITION { return TransformObjectToHClip(Moved(v)); }
        half4 frag() : SV_Target { return half4(_Color.rgb, 1); }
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
            float4 shadow(A v) : SV_POSITION { return ShadowPos(TransformObjectToWorld(Moved(v)), TransformObjectToWorldNormal(v.normal)); }
            ENDHLSL
        }
    }
}
