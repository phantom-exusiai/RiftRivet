Shader "RiftRivet/AssemblyPlinth"
{
    Properties
    {
        _Veil ("Projection", Float) = 0
        _Grip ("Grip", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }
        Pass
        {
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input {float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct Output {float4 pos:SV_POSITION; float3 p:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
            float _Veil, _Grip;
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(v.pos);
                o.p=v.pos;
                return o;
            }
            float band(float d,float width,float aa) { return 1-smoothstep(width,width+aa,abs(d)); }
            half4 frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 q=i.p.xz*2;
                float r=length(q);
                float a=atan2(q.y,q.x)/6.2831853+.5;
                float aa=max(fwidth(r),.003);
                float t=_Time.y;
                half3 cyan=half3(.045,.7,1);
                if(_Veil>.5)
                {
                    float h=saturate(i.p.y*.5+.5);
                    float column=pow(saturate(.5+.5*cos(50.2655*a)),64);
                    float pulse=band(frac(h-t*.55)-.5,.006,.018);
                    return half4(cyan+column*.46,(.09+.54*column+.11*pulse)*(1-h)*(1-h));
                }
                float segment=step(.13,frac(a*16));
                float marks=step(.64,frac(a*80))*band(r-.765,.031,aa);
                float sweep=pow(frac(a-.12*t),6);
                half3 surface=half3(.008,.027,.047);
                float2 grid=abs(frac(q*6)-.5);
                surface+=half3(.007,.046,.068)*band(min(grid.x,grid.y),.008,.043)*step(r,.69);
                surface+=half3(.045,.068,.095)*band(r-.895,.08,aa)*segment;
                surface+=cyan*(band(r-.694,.007,aa)+band(r-.978,.011,aa)+marks*.59+
                    (band(r-.89,.017,aa)*segment+band(r-.52,.004,aa))*(.32+sweep));
                surface+=cyan*.22*exp(-23*abs(r-.69));
                half3 rim=lerp(cyan,half3(1,.55,.08),smoothstep(.55,1,_Grip));
                surface=lerp(surface,rim*(.7+.5*segment),_Grip*smoothstep(.82,.92,r));
                return half4(surface,.97);
            }
            ENDHLSL
        }
    }
}
