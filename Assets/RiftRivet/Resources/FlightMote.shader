Shader "RiftRivet/FlightMote" {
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
   struct Input {float4 vertex:POSITION;half4 color:COLOR;float2 uv:TEXCOORD0;};
   struct Output {float4 position:SV_POSITION;half4 color:COLOR;float2 uv:TEXCOORD0;};
   Output vert(Input i){Output o;o.position=TransformObjectToHClip(i.vertex.xyz);o.color=i.color;o.uv=i.uv;return o;}
   half4 frag(Output i):SV_Target {
    float2 xy=i.uv*2-1;
    half falloff=saturate(1-dot(xy,xy));
    return half4(lerp(i.color.rgb,half3(1,.96,.86),.55*pow(falloff,7)),i.color.a*falloff*falloff);
   }
   ENDHLSL
  }
 }
}
