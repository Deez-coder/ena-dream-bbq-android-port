// Our own version of the game's "Unlit/CensorBar", written from what its PC program computes. GPL-3.0-or-later.
// A bar that always faces the viewer, centred on the object; the mesh only has to cover it.
Shader "EnaPort/CensorBar"
{
    Properties
    {
        _Color("Color", Color) = (0,0,0,1)
        _Width("Bar width", Float) = 1.2
        _Height("Bar height", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Ena.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Width, _Height;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; float4 bar : TEXCOORD1; };      // bar: its middle on the screen, and what one screen is worth there
            V vert(float4 pos : POSITION)
            {
                V o; o.pos = TransformObjectToHClip(pos.xyz); o.screen = ComputeScreenPos(o.pos);
                float3 middle = TransformObjectToWorld(float3(0, 0, 0)); float4 c = ComputeScreenPos(TransformWorldToHClip(middle));
                o.bar = float4(c.xy / c.w, float2(_ScreenParams.x / _ScreenParams.y, 1) * -TransformWorldToView(middle).z / unity_CameraProjection._m11 * 10); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float2 at = abs((i.screen.xy / i.screen.w - i.bar.xy) * i.bar.zw);
                clip((at.x <= _Width && at.y <= _Height ? _Color.a : 0) - 0.1); return _Color;
            }
            ENDHLSL
        }
    }
}
