Shader "RiftRivet/FleetRibbon" {
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha One
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 vertex:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
   struct Output { float4 position:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
   Output vert(Input v){Output o;o.position=TransformObjectToHClip(v.vertex.xyz);o.color=v.color;o.uv=v.uv;return o;}
   half4 frag(Output i):SV_Target {half edge=saturate(1-abs(i.uv.y*2-1));return half4(i.color.rgb+pow(edge,8)*.65,i.color.a*edge);}
   ENDHLSL
  }
 }
}
