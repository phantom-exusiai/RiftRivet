Shader "RiftRivet/DockFitProjection" {
 Properties { _BaseColor("Projection tint",Color)=(.64,.91,.65,1) }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseColor;
   CBUFFER_END
   struct Input {float4 vertex:POSITION;float3 normal:NORMAL;};
   struct Output {float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1;};
   Output vert(Input v){Output o;o.world=TransformObjectToWorld(v.vertex.xyz);o.position=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);return o;}
   half4 frag(Output i):SV_Target {
    half rim=pow(1-abs(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world))),2);
    half ruled=1-smoothstep(.03,.14,frac(i.world.y*17));
    return half4(_BaseColor.rgb*(.68+.32*rim),.14+.52*rim+.21*ruled);
   }
   ENDHLSL
  }
 }
}
