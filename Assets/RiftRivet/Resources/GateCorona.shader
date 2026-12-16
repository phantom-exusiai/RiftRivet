Shader "RiftRivet/GateCorona" {
 Properties {
    _Space ("Starlight", 2D) = "black" {}
    _Jump ("Jump portal", Float) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
  Pass {
   Cull Off ZWrite Off Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float2 p:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   TEXTURE2D(_Space); SAMPLER(sampler_Space);
   float _Jump;
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.position=TransformObjectToHClip(i.vertex.xyz);
      o.p=i.vertex.xy*2;
      return o;
   }
   float hash(float2 p) {
      float3 q=frac(p.xyx*.1031);
      q+=dot(q,q.yzx+33.33);
      return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p) {
      float2 q=floor(p), f=frac(p);
      f=f*f*(3-2*f);
      return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),
                  lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);
   }
   float sparks(float2 p) {
      float h=hash(floor(p));
      return smoothstep(.88,1,h)*saturate(1-length(frac(p)-.5)*3.8);
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      float2 p=i.p;
      float r=length(p);
      clip(1-r);
      float t=_Time.y*(.19+.13*_Jump);
      float a=atan2(p.y,p.x+.00001);
      float swirl=a+1.9*log(r+.21)-t;
      float2 q=float2(cos(swirl),sin(swirl));
      float2 st=q*(r+.28);
      float cloud=noise(st*5)*.55+noise(st*15)*.3+noise(st*44)*.15;
      float grain=noise(st*115);
      float d=r-.536;
      float dist=abs(d);
      float haze=exp(-8*dist);
      float filament=abs(d+(cloud-.5)*.026+(grain-.5)*.008);
      float width=max(.004,.55*fwidth(r));
      float thread=exp(-filament/width);
      float stream=noise(q*11+r*6);
      float bands=sin(r*153+cloud*12+stream*4+t*3)*.5+.5;
      float debris=sparks(st*68)+.63*sparks(q*(r+.72)*106);
      float corona=pow(saturate(cloud+.18),3)*(.36+grain+bands)*haze;
      float energy=thread*(.94+1.5*stream)+exp(-filament*56)*(.3+cloud);
      float3 fire=lerp(float3(1,.39,.125),float3(.065,.62,1),_Jump);
      float3 hot=lerp(float3(1,.83,.59),float3(.64,.97,1),_Jump);
      // The interior shows a refracted, star-filled vista instead of an opaque spiral.
      float2 uv=p*(.41-.18*smoothstep(.28,.55,r));
      uv.y+=uv.x*.28;
      float3 vista=SAMPLE_TEXTURE2D(_Space,sampler_Space,.5+uv).rgb;
      float field=sparks(uv*120)+.62*sparks(uv*245);
      float inner=1-smoothstep(.518,.545,r);
      float3 color=(float3(.003,.008,.023)+vista*.77+field*hot+.045*fire*haze)*inner;
      float edge=smoothstep(.385,.539,r);
      color+=fire*(corona*1.85+debris*haze*5+.11*haze)*edge+hot*energy;
      color+=hot*pow(bands,5)*smoothstep(.59,.94,stream)*haze*.82*edge;
      float flare=exp(-abs(p.y-p.x*.19)*65-abs(abs(p.x)-.52)*7);
      color+=hot*(.42+_Jump)*flare;
      if(_Jump>.5) {
         float arc=step(.33,frac((a-t)*.95493));
         color+=fire*arc*(exp(-120*abs(r-.716))+.72*exp(-145*abs(r-.753)));
      }
      float fade=1-smoothstep(.78,.99,r);
      return half4(color*fade,saturate(inner+.79*haze)*fade);
   }
   ENDHLSL
  }
 }
}
