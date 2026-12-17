Shader "RiftRivet/Observatory" {
 Properties {
    _Plate ("Hubble observation", 2D) = "black" {}
    _Kind ("Subject", Float) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" }
  Pass {
   Cull Off ZWrite Off Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float2 p:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   TEXTURE2D(_Plate); SAMPLER(sampler_Plate);
   float _Kind;
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.position=TransformObjectToHClip(i.vertex.xyz);
      o.p=i.vertex.xy*2;
      return o;
   }
   float h(float2 p) {
      float3 q=frac(p.xyx*.1031);
      q+=dot(q,q.yzx+33.33);
      return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p) {
      float2 q=floor(p), f=frac(p);
      f=f*f*(3-2*f);
      return lerp(lerp(h(q),h(q+float2(1,0)),f.x),lerp(h(q+float2(0,1)),h(q+1),f.x),f.y);
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      float2 p=i.p;
      float t=_Time.y,r=length(p),a=atan2(p.y,p.x+.0001);
      float3 warm=float3(1,.31,.056),cool=float3(.23,.62,1);
      float3 col=0;
      float mask=0;
      if(_Kind<.5 || abs(_Kind-3)<.5 || _Kind>4.5) {
         float aspect=_Kind<.5?1.438:_Kind>4.5?1.24:.96;
         float2 v=p*float2(1,aspect);
         float edge=max(abs(v.x),abs(v.y));
         float3 plate=SAMPLE_TEXTURE2D(_Plate,sampler_Plate,v*.5+.5).rgb;
         float window=(1-smoothstep(.65,1,edge))*(1-smoothstep(.57,1.08,length(v)));
         mask=window*(_Kind<.5?smoothstep(.002,.075,dot(plate,float3(.25,.6,.15))):1);
         col=(plate*1.56+.08*cool*exp(-r*3))*window;
         if(_Kind>4.5) {
            float age=frac(t*.136);
            float rad=length(p*float2(.93,1.28));
            float shock=exp(-82*abs(rad-.77*age))*(1-age);
            col+=warm*(shock*2.4+exp(-r*13-age*6)*9);
            col+=float3(1,.8,.57)*exp(-r*32-age*10)*15;
         }
      } else if(_Kind<1.5) {
         float2 st=p/(1+sqrt(saturate(1-r*r*4)));
         float cell=noise(st*16+t*.18)*.6+noise(st*57-t*.24)*.4;
         float surface=.476+.013*sin(5*a+t*.86)+.019*cell;
         float rim=exp(-10*abs(r-surface))*(cell+.32);
         mask=1-smoothstep(surface,surface+.012,r);
         col=warm*(.72+1.2*cell)*mask+float3(1,.13,.018)*rim*1.2;
         col+=float3(1,.51,.21)*pow(saturate(1-r*2),2);
         mask=max(mask,rim*.5);
      } else if(_Kind<2.5) {
         float2 v=mul(float2x2(.956,-.292,.292,.956),p);
         float disk=length(v*float2(1,4.8));
         float bands=.68+.29*sin(disk*135+noise(p*25)*6+t);
         float light=exp(-abs(disk-.45)*4)*bands*smoothstep(.23,.33,disk);
         float jet=exp(-abs(v.x)*65)*smoothstep(.29,.46,abs(v.y));
         float3 plate=SAMPLE_TEXTURE2D(_Plate,sampler_Plate,p*.5+.5).rgb;
         mask=1-smoothstep(.26,.295,r);
         col=(light*warm+plate*.24*smoothstep(.05,.36,max(plate.r,plate.b))+cool*jet)*(1-mask);
         col+=float3(1,.7,.35)*exp(-95*abs(r-.279))+.2*warm*exp(-15*abs(r-.28));
      } else {
         float2 axis=mul(float2x2(.83,.558,-.558,.83),p);
         float row=floor(axis.y*11);
         float speed=.26+.7*h(row+37);
         float x=frac(axis.x*.44+t*speed+h(row+14)+.11)-.11;
         float y=abs(frac(axis.y*11)-.5);
         float tail=exp(-max(0,x)*18-y*19)*smoothstep(-.003,.004,x);
         float head=exp(-length(float2(x*2.27,y/11))*156);
         col=(cool*tail*1.25+head*3.5)*(.45+.8*h(row+3));
         float arc=abs(length(p-float2(0,-2.72))-2.3);
         col+=cool*(.86*exp(-arc*48)+.24*exp(-arc*8));
      }
      float fade=1-smoothstep(.73,1,r);
      return half4(col*fade,mask*fade);
   }
   ENDHLSL
  }
 }
}
