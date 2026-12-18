Shader "RiftRivet/OrbitalScenery"
{
    Properties
    {
        [MainTexture] _MainTex ("Scenery atlas", 2D) = "white" {}
        _Cell ("Atlas cell", Vector) = (0,0,0,0)
        _Tint ("Distance tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _Cell, _Tint;
            CBUFFER_END
            struct Input { float3 position:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Output Vert(Input i)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clip=TransformObjectToHClip(i.position);
                o.uv=i.uv;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 sampleColor=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,(_Cell.xy+i.uv)*.5);
                // Fade the small atmospheric halo to zero before the atlas cell boundary.
                float2 edge=min(i.uv,1-i.uv);
                return half4(sampleColor.rgb*_Tint.rgb,sampleColor.a*smoothstep(0,.035,min(edge.x,edge.y)));
            }
            ENDHLSL
        }
    }
}
