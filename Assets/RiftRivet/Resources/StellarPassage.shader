Shader "RiftRivet/StellarPassage"
{
    Properties
    {
        _Cloud ("Star field", 2D) = "black" {}
        _Progress ("Progress", Float) = 0
        _WorldGate ("World gate", Float) = 0
        _Gate ("Aperture", Vector) = (1,0,1,0)
        _DepthTest ("Depth test", Float) = 8
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest [_DepthTest]
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma multi_compile_instancing
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Cloud); SAMPLER(sampler_Cloud);
            float _WorldGate, _Progress;
            float4 _Gate;
            struct Input { float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float2 xy:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.xy=v.pos.xy*2;
                if(_WorldGate>.5) o.pos=TransformObjectToHClip(v.pos);
                else
                {
                    o.pos=float4(o.xy,UNITY_NEAR_CLIP_VALUE,1);
                    // Recover the view ray for each eye, including off-axis projections.
                    float4 view=mul(UNITY_MATRIX_I_P,o.pos);
                    o.xy=view.xy/max(.00001,abs(view.z));
                }
                return o;
            }
            float hash(float x)
            {
                float3 q=frac(x*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            // One star per angular lane. Travel in log radius accelerates the near end.
            float trails(float angle,float d,float travel,float speed,float count)
            {
                float lane=angle*(count/6.2831853);
                float id=floor(lane);
                float seed=hash(id+count);
                float across=abs(frac(lane)-(.15+.70*seed));
                float along=abs(frac(d*.43+hash(id+9)*7-travel*(.5+seed))-.5);
                float width=.048+.066*seed;
                float extent=.002+.004*seed+speed*(.017+.058*seed);
                float pixels=min(.40,fwidth(lane));
                float intensity=saturate(1-across/(width+pixels*.65));
                return intensity*saturate(1-along/extent)*(1+seed*3)*width/max(width,pixels*.65);
            }
            half4 frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                bool gate=_WorldGate>.5;
                float p=_Progress;
                float speed=gate?_Gate.y:smoothstep(0,.48,p)*(1-smoothstep(.67,1,p));
                float t=gate?_Time.y*.48:p*3.1;
                float2 q=i.xy;
                float r=max(.001,length(q));
                float a=atan2(q.y,q.x+.000001);
                float d=log(r);
                float lip=gate?.424:lerp(.28,.105,speed);
                float dr=r-lip;
                float s,c;
                sincos(a+1.7*d+t*.64,s,c);
                float2 uv=float2(c,s);
                float gas=SAMPLE_TEXTURE2D(_Cloud,sampler_Cloud,.5+uv*(.19+.28*frac(r*.65))).g;
                float dust=SAMPLE_TEXTURE2D(_Cloud,sampler_Cloud,.5+uv.yx*(.33-.11*sin(8*d-2*t))).b;
                float arms=.5+.5*sin(2*a+4.3*d+t+gas*3);
                float flow=saturate(gas*2.5+dust*1.45+.16);
                float spiral=pow(arms,4)*(.09+flow*flow);
                float filament=pow(saturate(.5+.5*cos(a*8+d*24-2*t+dust*5)),6);
                float field=smoothstep(-.07,.008,dr);
                float glow=exp(-abs(dr)*(dr<0?28:13));
                float edge=exp(-abs(dr)*120);
                float whirl=spiral*(.34+.66*filament)+flow*.15;
                float3 blue=float3(.015,.25,1);
                float3 ice=float3(.23,.69,1);
                float3 color=float3(.0007,.0025,.009)+blue*glow*.14;
                color+=field*(float3(.004,.015,.043)+blue*(.6+glow)*whirl);
                color+=ice*glow*(.23+flow*.56+.3*arms)+float3(.69,.96,1)*edge*2.4;
                color+=blue*.46*exp(-abs(dr-.036-.009*sin(3*a+t))*180);
                float alpha;
                if(gate)
                {
                    // An oblique outer orbit winds behind the event horizon.
                    float2 orbit=float2(dot(q,float2(.86,.51)),dot(q,float2(-.51,.86)));
                    float disk=length(orbit*float2(1,2.46))-.81;
                    float stripe=exp(-abs(disk)*11);
                    float sparkle=pow(saturate(.5+.5*cos(disk*103+2*t+a*7)),4);
                    color+=field*stripe*ice*(.10+flow+.65*sparkle)*(.53+flow);
                    float stars=trails(a+d*.65-t*.07,d,-.07*t,.055,201);
                    float pin=pow(saturate(.5+.5*sin(a*17+disk*4+t*1.4)),28);
                    color+=field*(stars*ice+float3(.64,.89,1)*pin*exp(-abs(disk)*36)*3);
                    alpha=_Gate.x*(1-smoothstep(.82,1,r))*saturate(1-smoothstep(.56,.95,r)+stripe+spiral+stars);
                }
                else
                {
                    float rays=trails(a+.14*d,d,p*p*1.83,speed,183)
                        +trails(a+.057*d,d,p*1.6,speed,317)*.52;
                    float wave=pow(saturate(.5+.5*cos(14*d-31*p+gas*5+2*a)),7);
                    color+=field*(ice*rays+blue*(wave*.47+spiral*.35))*(.36+speed);
                    color+=ice*.21*exp(-abs(p-.56)*22);
                    alpha=smoothstep(0,.38,p)*(1-smoothstep(.58,1,p));
                }
                return half4(1-exp(-color),alpha);
            }
            ENDHLSL
        }
    }
}
