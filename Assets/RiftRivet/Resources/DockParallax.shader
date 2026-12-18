Shader "RiftRivet/DockParallax" {
 Properties {
  [MainTexture] _BaseMap ("Hangar painting", 2D) = "white" {}
  [HideInInspector] _FramingScale ("Framing scale", Float) = 1
  [HideInInspector] _EyeOffset ("Eye offset", Vector) = (0,0,0,0)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   HLSLPROGRAM
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

   TEXTURE2D(_BaseMap);
   SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float4 _EyeOffset;
    float _FramingScale;
   CBUFFER_END
   struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 walls:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

   // Coordinates in the original painting. The rear opening spans the dock lip,
   // the inside faces of the uprights and the top girder, at a reference depth of one.
   static const float2 vanishingPoint = float2(.52,.65);
   Output vert(Input v) {
    Output o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.position = TransformObjectToHClip(v.position.xyz);
    o.uv = lerp(float2(.5,1), v.uv, _FramingScale);
    float2 ray = o.uv - vanishingPoint;
    float2 eye = vanishingPoint + _EyeOffset.xy;
    o.walls = ray.xxyy / (float4(.26,.875,.515,.935) - eye.xxyy);
    return o;
   }

   half4 frag(Output i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    // Intersect the view ray with the nearest wall, floor, ceiling or rear vista.
    // Adjacent planes agree on their shared edge, so no holes need filling.
    float inverseDepth = max(max(i.walls.x,i.walls.y),max(i.walls.z,i.walls.w));
    inverseDepth = max(inverseDepth, rcp(1 - _EyeOffset.z));
    float2 ray = i.uv - vanishingPoint;
    float2 shift = (_EyeOffset.xy - ray * _EyeOffset.z) * inverseDepth / (1 + _EyeOffset.z * inverseDepth);
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv + shift);
   }
   ENDHLSL
  }
 }
}
