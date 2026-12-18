Shader "RiftRivet/Observatory" {
 Properties {
    _Kind ("Surface", Float) = 0
    _Tint ("Light", Color) = (1,.42,.12,1)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "DisableBatching"="True" }
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "StellarNoise.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Tint;
    float _Kind;
   CBUFFER_END
   struct Input { float3 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output {
      float4 position:SV_POSITION;
      float3 local:TEXCOORD0;
      float3 view:TEXCOORD1;
      UNITY_VERTEX_OUTPUT_STEREO
   };
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      float3 world=TransformObjectToWorld(i.vertex);
      o.position=TransformWorldToHClip(world);
      o.local=i.vertex;
      o.view=TransformWorldToObjectDir(GetWorldSpaceViewDir(world),false);
      return o;
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      float3 n=normalize(i.local);
      float facing=saturate(dot(n,normalize(i.view)));
      float limb=1-facing;
      if(_Kind==2) return half4(float3(1,.53,.19)*pow(limb,9)*2,1);
      float t=_Time.y*.055;
      float s,c;
      sincos(t*.31,s,c);
      n.xz=float2(c*n.x-s*n.z,s*n.x+c*n.z);
      float gas=clouds(n*4.7+float3(t,0,0));
      if(_Kind==1) {
         float granules=clouds(n*23+gas*3-t);
         float heat=saturate(2.3*gas+1.35*granules-1.27);
         float3 hot=lerp(_Tint.rgb*.34,_Tint.rgb*1.85,heat);
         hot+=float3(1,.74,.24)*heat*heat*heat;
         return half4(hot*(.52+.59*facing)+_Tint.rgb*pow(limb,4),1);
      }
      float belts=clouds(float3(n.x*4,n.y*36+gas*4,n.z*4));
      float relief=.48+.35*sin(n.y*79+4*gas+belts*2)+.28*belts;
      float sun=dot(n,normalize(float3(-.81,.44,-.29)));
      float3 albedo=lerp(_Tint.rgb*.46,float3(.96,.85,.72),saturate(relief*belts+.18*gas));
      float3 col=albedo*(.012+.82*smoothstep(-.15,.74,sun)*(.42+.58*gas));
      col+=lerp(_Tint.rgb,float3(.45,.81,1),.52)*pow(limb,3)*saturate(sun+.36);
      return half4(col,1);
   }
   ENDHLSL
  }
 }
}
