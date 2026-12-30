// Our own version of the game's "Shader Graphs/OutworldLiquid", written from what its PC program computes. GPL-3.0-or-later.
Shader "EnaPort/OutworldLiquid"
{
    Properties
    {
        Vector3_812f08d42f49477785771fd6abaeee5a("Rotation axis", Vector) = (0,1,0,0)
        Vector1_e9fc27e926034be597ec2c1340958ebd("Rotation in degrees", Float) = 0
        Vector1_29fc3519e6d64b349e84096de95c6027("Pictures per second", Float) = 2
        [NoScaleOffset] _SampleTexture2DArray_307bc3d4fd0c469b98396556bc50f92b_TextureArray_1("Liquid", 2DArray) = "" {}
        [NoScaleOffset] _SampleTexture2D_c538566d2309484c8f7ccd2e0e529052_Texture_1("Screen pattern", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Ena.hlsl"
        #define AXIS Vector3_812f08d42f49477785771fd6abaeee5a.xyz
        #define DEGREES Vector1_e9fc27e926034be597ec2c1340958ebd
        #define BEATS Vector1_29fc3519e6d64b349e84096de95c6027
        #define LIQUID _SampleTexture2DArray_307bc3d4fd0c469b98396556bc50f92b_TextureArray_1
        #define PATTERN _SampleTexture2D_c538566d2309484c8f7ccd2e0e529052_Texture_1
        CBUFFER_START(UnityPerMaterial)
        float4 Vector3_812f08d42f49477785771fd6abaeee5a;
        float Vector1_e9fc27e926034be597ec2c1340958ebd, Vector1_29fc3519e6d64b349e84096de95c6027;
        CBUFFER_END
        TEXTURE2D_ARRAY(LIQUID); SAMPLER(sampler_SampleTexture2DArray_307bc3d4fd0c469b98396556bc50f92b_TextureArray_1);
        TEXTURE2D(PATTERN); SAMPLER(sampler_SampleTexture2D_c538566d2309484c8f7ccd2e0e529052_Texture_1);
        struct A { float4 pos : POSITION; float3 normal : NORMAL; };
        struct V { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; float4 screen : TEXCOORD2; };
        V vert(A v) { V o; float3 w = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(w); o.screen = ComputeScreenPos(o.pos); o.normal = TransformObjectToWorldNormal(v.normal); o.view = GetWorldSpaceViewDir(w); return o; }
        float3 Turn(float3 p) { float s, c; sincos(radians(DEGREES), s, c); float3 k = normalize(AXIS); return p * c + cross(k, p) * s + k * dot(k, p) * (1 - c); }
        float3 Overlay(float3 a, float3 b, float much) { return lerp(a, a <= 0.5 ? 2 * a * b : 1 - 2 * (1 - a) * (1 - b), much); }
        half4 frag(V i) : SV_Target
        {
            float2 at = i.screen.xy / i.screen.w; float far = LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams);
            // grey that gets paler with the distance, four steps up to 240 m
            float grey = lerp(0.386793, 0.729467, saturate(far * 0.0337281)); grey = lerp(grey, 0.9, saturate((far / 240 - 0.123537) * 3.26923)); grey = lerp(grey, 0.96, saturate((far / 240 - 0.429419) * 1.752601));
            grey = pow((grey + 0.055) / 1.055, 2.4);
            // the liquid's picture is looked up where the view is thrown back, all in the object's own directions
            float3 back = Turn(reflect(TransformWorldToObjectDir(normalize(i.view)), TransformWorldToObjectNormal(normalize(i.normal))));
            float3 c = SAMPLE_TEXTURE2D_ARRAY(LIQUID, sampler_SampleTexture2DArray_307bc3d4fd0c469b98396556bc50f92b_TextureArray_1, back.xy, fmod(floor(_Time.y * BEATS), 5)).rgb;
            c = saturate(c * (0.06 + far * 0.0104444) + grey);
            float3 dots = SAMPLE_TEXTURE2D(PATTERN, sampler_SampleTexture2D_c538566d2309484c8f7ccd2e0e529052_Texture_1, at * float2(_ScreenParams.x / _ScreenParams.y, 1)).rgb;
            return half4(floor(Overlay(c, dots, 0.08 + (far - 30) * 0.00283333) * 10) * 0.1, 1);
        }
        half4 none() : SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask 0 ZWrite On
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment none
            float4 vertDepth(float4 pos : POSITION) : SV_POSITION { return TransformWorldToHClip(TransformObjectToWorld(pos.xyz)); }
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
