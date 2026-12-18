Shader "RiftRivet/FlightCabin" {
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
  Pass {
   Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float3 uv:TEXCOORD0; half3 tint:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
   float _Speed, _Bearing;
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.position=TransformObjectToHClip(i.vertex.xyz);
      // The FBX stores the two live instrument faces in separate UV ranges.
      float mode=floor(i.uv.x*.25+.5);
      o.uv=float3(i.uv.x-mode*4,i.uv.y,mode);
      o.tint=SRGBToLinear(i.tint.rgb);
      return o;
   }
   float ring(float r,float radius,float w) {
      return 1-smoothstep(w,w+.014,abs(r-radius));
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      if(i.uv.z<.5) return half4(i.tint,1);
      float2 p=i.uv.xy;
      float r=length(p);
      float angle=atan2(p.x,p.y+.00001)/6.2831853;
      bool speed=i.uv.z<1.5;
      float value=speed?.36*_Speed:_Bearing;
      float phase=frac(angle-value);
      float ticks=step(.76,frac(angle*48));
      float arc=1-smoothstep(.004,.012,min(phase,1-phase));
      float mark=ring(r,.93,.009)+.36*ring(r,.745,.007)+ring(r,.83,.04)*ticks;
      mark+=.19*(ring(r,.28,.003)+ring(r,.48,.003))+.8*ring(r,.11,.01);
      mark+=.25*step(min(abs(p.x),abs(p.y)),.008)*step(r,.72);
      mark+=speed?ring(r,.64,.042)*step(abs(angle),abs(value)):ring(r,.62,.038)*step(.36,frac(phase*4+.17));
      float beam=speed?arc:pow(frac(angle-_Time.y*.18),7)*.48;
      float glow=exp(-r*3.3)+.25*exp(-abs(r-.71)*11);
      float3 light=i.tint*(mark+glow*.64+beam*step(r,.75));
      light+=float3(1,.48,.14)*arc*step(.48,r)*step(r,.97);
      return half4(light+float3(.004,.014,.025),1);
   }
   ENDHLSL
  }
 }
}
