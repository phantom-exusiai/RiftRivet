Shader "RiftRivet/WorkbenchOutline"
{
    Properties
    {
        _EdgeColor ("Edge", Color) = (1, .54, .13, 1)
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
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _PixelOffset;
            half4 _EdgeColor;
            struct Input { float3 position:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position:SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 clip = TransformObjectToHClip(v.position);
                float width = clamp(_ScaledScreenParams.y / 650.0, 1.25, 3.0);
                clip.xy += _PixelOffset.xy * (2.0 * width / _ScaledScreenParams.xy) * clip.w;
                o.position=clip; return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return _EdgeColor;
            }
            ENDHLSL
        }
    }
}
