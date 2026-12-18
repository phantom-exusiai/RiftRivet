Shader "RiftRivet/StellarLight" {
 Properties {
    _Motion ("Motion", Float) = 0
    _Tint ("Tint", Color) = (1,1,1,1)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "DisableBatching"="True" }
  Pass {
   Cull Off ZWrite Off Blend One One ColorMask RGB
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Motion;
    float4 _Tint;
   CBUFFER_END
   struct Input {
      float3 center:POSITION;
      float4 shape:TEXCOORD0; // signed corner, radius, phase
      half4 light:COLOR;
      UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct Output {
      float4 pos:SV_POSITION;
      float2 uv:TEXCOORD0;
      half3 light:COLOR;
      UNITY_VERTEX_OUTPUT_STEREO
   };
   Output vert(Input v) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(v);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      float3 p=v.center;
      float t=_Time.y, seed=v.shape.w;
      float intensity=.94+.06*sin(seed*213+t*1.6);
      if(_Motion==1) {
         float age=frac(t*(.32+.51*seed)+seed*16);
         p+=float3(-.94,-.55,.15)*(age-.5);
         intensity*=smoothstep(0,.16,age)*(1-smoothstep(.62,1,age));
      } else if(_Motion==2) {
         float age=frac(t*.133);
         p*=.12+.95*age;
         intensity*=smoothstep(0,.08,age)*(1-smoothstep(.62,1,age));
      } else if(_Motion==3) {
         float s,c;
         sincos(t*(.06+.028/max(.065,length(p.xy))),s,c);
         p.xy=float2(c*p.x-s*p.y,s*p.x+c*p.y);
      }
      float3 world=TransformObjectToWorld(p);
      float3 view=TransformWorldToView(world);
      float size=length(TransformObjectToWorldDir(float3(v.shape.z,0,0),false));
      // Keep point sources sampled in both eyes, conserving energy at subpixel sizes.
      float radius=max(size,abs(view.z)*3.6/(_ScaledScreenParams.y*abs(UNITY_MATRIX_P._m11)));
      view.xy+=v.shape.xy*radius;
      o.pos=mul(UNITY_MATRIX_P,float4(view,1));
      o.uv=v.shape.xy;
      o.light=v.light.rgb*_Tint.rgb*(intensity*size*size/(radius*radius));
      return o;
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      half r=dot(i.uv,i.uv);
      half falloff=saturate(1-r);
      return half4(i.light*falloff*falloff*exp2(-4*r),0);
   }
   ENDHLSL
  }
 }
}
