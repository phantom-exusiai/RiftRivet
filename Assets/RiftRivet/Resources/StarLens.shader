Shader "RiftRivet/StarLens" {
 Properties {
    _Tint ("Tint", Color) = (.2,.65,1,1)
    _Theme ("Theme", Float) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+490" "DisableBatching"="True" }
  Pass {
   Cull Front
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "StellarNoise.hlsl"
   struct Input { float3 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float3 dir:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   CBUFFER_START(UnityPerMaterial)
    float4 _Tint;
    float _Theme;
   CBUFFER_END
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      // The diffuse sky has no stereo translation. Foreground stars and models retain depth.
      float3 ray=TransformObjectToWorldDir(i.vertex);
      o.position=mul(UNITY_MATRIX_P,float4(mul((float3x3)UNITY_MATRIX_V,ray)*490,1));
      o.dir=i.vertex;
      return o;
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      float3 d=normalize(i.dir);
      float3 p=d*3.7+_Theme*.71;
      float field=clouds(p);
      float dust=clouds(p.zxy*4.31+field*2.8);
      float y=d.y+d.x*(.42-.055*_Theme)-.18+.34*(field-.5);
      float band=exp2(-abs(y)*6.5);
      float density=saturate(field*1.8+dust*.85-1.04);
      float veil=smoothstep(.32,.67,dust+.17*field);
      float3 light=lerp(float3(.16,.25,.62),_Tint.rgb,field);
      light=lerp(light,float3(1,.45,.24),smoothstep(.55,.82,dust)*.7);
      float3 gas=light*band*density*density*(.11+.4*veil);
      return half4(float3(.0009,.0017,.005)+gas,1);
   }
   ENDHLSL
  }
 }
}
