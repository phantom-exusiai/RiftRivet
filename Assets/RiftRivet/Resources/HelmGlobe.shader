Shader "RiftRivet/HelmGlobe" {
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" }
  Pass {
   Blend One One
   ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float3 local:TEXCOORD0; float facing:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
   float _Helm;
   Output vert(Input i) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(i);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.position=TransformObjectToHClip(i.vertex.xyz);
      o.local=i.vertex.xyz*2;
      o.facing=dot(TransformObjectToWorldNormal(i.vertex.xyz),GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.vertex.xyz)));
      return o;
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      float3 n=normalize(i.local);
      float rim=pow(saturate(1-i.facing),4);
      float sweep=pow(saturate(1-abs(n.y-.93*sin(_Time.y))*.98),19);
      float grip=smoothstep(.88,.99,abs(n.x));
      float grid=step(.978,frac(n.y*6+.5));
      float3 light=float3(.025,.68,1)*(.035+.55*rim+.085*sweep+.091*grid);
      light+=lerp(float3(.06,.78,1),float3(1,.53,.13),_Helm)*grip*(.32+.48*_Helm);
      return half4(light,0);
   }
   ENDHLSL
  }
 }
}
