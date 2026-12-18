Shader "RiftRivet/SectorSky"
{
    Properties
    {
        [MainTexture] _MainTex ("Nebula", 2D) = "black" {}
        _Landmark ("Sector panorama", 2D) = "black" {}
        _LandmarkScale ("Aspect crop", Vector) = (1,1,0,0)
        _LandmarkWeight ("Panorama strength", Range(0,1)) = 0
        _SkyTint ("Sky tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Landmark); SAMPLER(sampler_Landmark);
            CBUFFER_START(UnityPerMaterial)
            float4 _SkyTint, _LandmarkScale;
            float _LandmarkWeight;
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
                half3 clouds=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb*_SkyTint.rgb;
                float2 uv=(i.uv-.5)*_LandmarkScale.xy+.5;
                half3 landmark=SAMPLE_TEXTURE2D(_Landmark,sampler_Landmark,uv).rgb;
                return half4(lerp(clouds,landmark*.47,_LandmarkWeight),1);
            }
            ENDHLSL
        }
    }
}
