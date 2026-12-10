Shader "RiftRivet/WorkbenchOutline"
{
    Properties
    {
        _PixelOffset ("Screen offset", Vector) = (0,0,0,0)
        _ColorMask ("Color channels", Int) = 15
        _StencilComp ("Comparison", Int) = 8
        _StencilPass ("Pass", Int) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            ColorMask [_ColorMask]
            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 1
                Comp [_StencilComp]
                Pass [_StencilPass]
            }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _PixelOffset;
            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                float4 clip = TransformObjectToHClip(position);
                float width = clamp(_ScaledScreenParams.y / 650.0, 1.25, 3.0);
                clip.xy += _PixelOffset.xy * (2.0 * width / _ScaledScreenParams.xy) * clip.w;
                return clip;
            }
            half4 Frag() : SV_Target { return half4(1.0, 0.54, 0.13, 1.0); }
            ENDHLSL
        }
    }
}
