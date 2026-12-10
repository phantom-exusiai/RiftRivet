Shader "RiftRivet/RewardHullSweep"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-2" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest Equal
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _WorldToHull;
            float4 _Sweep, _Glow;
            struct Input { float3 position:POSITION; float3 normal:NORMAL; };
            struct Output { float4 clip:SV_POSITION; float length:TEXCOORD0; half rim:TEXCOORD1; };
            Output Vert(Input i)
            {
                Output o;
                float3 world=TransformObjectToWorld(i.position);
                o.clip=TransformWorldToHClip(world);
                o.length=(mul(_WorldToHull,float4(world,1)).z-_Sweep.x)*_Sweep.y;
                o.rim=1-saturate(dot(TransformObjectToWorldNormal(i.normal),GetWorldSpaceNormalizeViewDir(world)));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float phase=_Sweep.z;
                float distance=lerp(-.17,1.30,smoothstep(0,1,phase))-i.length;
                half core=exp2(-380*distance*distance);
                half wake=smoothstep(-.035,.03,distance)*(1-smoothstep(.02,.32,distance));
                half edge=i.rim*i.rim*sin(phase*3.14159);
                return half4(_Glow.rgb*(core*1.45+wake*.48+edge*.46)+half3(1,.94,.84)*core*.38,0);
            }
            ENDHLSL
        }
    }
}
