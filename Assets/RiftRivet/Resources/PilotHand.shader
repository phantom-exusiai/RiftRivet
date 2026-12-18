Shader "RiftRivet/PilotHand"
{
    Properties { _Helm ("Manual control", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Overlay+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Helm;
            CBUFFER_END
            struct Input { float3 pos:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.pos);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normal);
                half rim=1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world)));
                rim*=rim;
                half3 skin=lerp(half3(.055,.115,.215),half3(.52,.66,.84),saturate(.55+.45*n.y));
                half3 idle=lerp(skin,half3(.47,.96,1),rim);
                half3 manual=lerp(half3(.93,.19,.012),half3(1,.73,.16),saturate(.18+.18*n.y+rim));
                return half4(lerp(idle,manual,_Helm),.43+.48*rim);
            }
            ENDHLSL
        }
    }
}
