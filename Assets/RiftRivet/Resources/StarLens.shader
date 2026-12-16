Shader "RiftRivet/StarLens" {
 Properties {
    _Tint ("Tint", Color) = (.2,.65,1,1)
    _Space ("Nebula", 2D) = "black" {}
    _Orbit ("Orbital scenery", 2D) = "black" {}
    _Theme ("Theme", Float) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float3 dir:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   TEXTURE2D(_Space); SAMPLER(sampler_Space);
   TEXTURE2D(_Orbit); SAMPLER(sampler_Orbit);
   float4 _Tint;
   float _Theme;
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.position=TransformObjectToHClip(i.vertex.xyz);
      o.dir=i.vertex.xyz;
      return o;
   }
   float hash(float3 p) {
      p=frac(p*.1031);
      p+=dot(p,p.yzx+33.33);
      return frac((p.x+p.y)*p.z);
   }
   float noise(float2 p) {
      float2 q=floor(p), f=frac(p);
      f=f*f*(3-2*f);
      return lerp(lerp(hash(float3(q,1)),hash(float3(q+float2(1,0),1)),f.x),
                  lerp(hash(float3(q+float2(0,1),1)),hash(float3(q+1,1)),f.x),f.y);
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      float3 d=normalize(i.dir);
      float3 tint=_Tint.rgb;
      float3 cell=d*340;
      float star=hash(floor(cell));
      float light=(.77+.23*sin(_Time.y*2+star*3700))*smoothstep(.988,1,star)*saturate(1-length(frac(cell)-.5)*2);
      float2 p=float2(d.x,d.y+d.x*(.36-.047*_Theme));
      float2 uv=p*4+_Theme+d.z;
      float gas=noise(uv)*.52+noise(uv*2.7)*.27+noise(uv*6.8)*.14+noise(uv*14)*.07;
      float band=exp(-abs(p.y+.12*(gas-.5))*9);
      float3 col=float3(.002,.004,.012)+light*lerp(float3(.42,.6,1),float3(1,.84,.64),hash(floor(cell)+1));
      float2 clouds=.5+float2(d.x*.49,d.y*.48);
      if(_Theme>=5) clouds.x=1-clouds.x;
      if(_Theme>=10) clouds.y=1-clouds.y;
      float3 nebula=SAMPLE_TEXTURE2D(_Space,sampler_Space,clouds).rgb;
      col+=nebula*.85+band*gas*gas*(.055+tint*.19);
      float style=fmod(_Theme,5);
      float2 q=p-float2(-.3,.16);
      float radius=length(q);
      if(d.z>0) {
         // Project the old orbital artwork in sky space, so it travels with the stars.
         float2 center=_Theme<5?float2(.385,.235):_Theme<10?float2(.51,-.12):float2(-.51,-.19);
         float2 planet=(d.xy-center)/(_Theme<5?.48:_Theme<10?.35:.62)+.5;
         if(all(planet>0) && all(planet<1)) {
            float2 crop=planet*.49+float2(.005+.5*fmod(_Theme,2),.505);
            half4 body=SAMPLE_TEXTURE2D(_Orbit,sampler_Orbit,crop);
            col=lerp(col,body.rgb,body.a);
         }
         if(style<.5) {
            float spiral=sin(atan2(q.y,q.x)*2+log(.01+radius)*5+gas*4);
            col+=tint*exp(-5*radius)*(.19+.17*spiral)+.45*exp(-22*radius);
         } else if(style<1.5) {
            float disk=length(q*float2(1,4));
            col*=smoothstep(.245,.26,radius);
            col+=tint*(exp(-65*abs(radius-.26))+.65*exp(-7*disk)*smoothstep(.25,.26,radius));
            col+=float3(.9,.44,.16)*exp(-70*abs(q.y))*exp(-3*abs(q.x))*(.5+gas);
         } else if(style<2.5) {
            col+=pow(gas,4)*tint*1.8+pow(1-gas,6)*tint.bgr;
         } else if(style<3.5) {
            col+=tint*.018/(.012+radius*radius)+float3(.46,.68,1)*.003/(.004+dot(q-.22,q-.22));
         } else {
            float ring=length(q*float2(1,4));
            col+=tint*smoothstep(.31,.33,ring)*(1-smoothstep(.44,.46,ring))*(.22+.14*cos(420*ring));
            if(radius<.25) col=tint*(.08+gas*.14+.09*sin(q.y*105+3*gas))*(.7+2*q.x)+tint*pow(radius*4,15)*.38;
         }
      }
      return half4(col/(1+col),1);
   }
   ENDHLSL
  }
 }
}
