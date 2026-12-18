Shader "RiftRivet/StereoText" {
 Properties { _MainTex ("Font", 2D) = "white" {} }
 SubShader {
  Tags { "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
   ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma multi_compile_local_fragment _ _OUTLINE
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   float4 _MainTex_TexelSize;
   struct Input { float3 vertex:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   Output vert(Input v) {
      Output o;
      UNITY_SETUP_INSTANCE_ID(v);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      o.pos=TransformObjectToHClip(v.vertex);
      o.color=v.color;
      #ifndef UNITY_COLORSPACE_GAMMA
      o.color.rgb=SRGBToLinear(o.color.rgb);
      #endif
      o.uv=v.uv;
      return o;
   }
   half4 frag(Output i):SV_Target {
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      half a=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
      #if defined(_OUTLINE)
      float2 delta=_MainTex_TexelSize.xy*1.7;
      half border=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+delta).a
                 +SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv-delta).a
                 +SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(delta.x,-delta.y)).a
                 +SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv+float2(-delta.x,delta.y)).a;
      half opacity=saturate(a+border*.64);
      return half4(i.color.rgb*(a/max(opacity,.001)),opacity);
      #else
      return half4(i.color.rgb,i.color.a*a);
      #endif
   }
   ENDHLSL
  }
 }
}
