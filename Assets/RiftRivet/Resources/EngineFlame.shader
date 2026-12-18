Shader "RiftRivet/EngineFlame" {
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha One
   ZWrite Off
   Cull Off
   HLSLPROGRAM
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 position:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   Output vert(Input v) {
    Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.clip = TransformObjectToHClip(v.position.xyz); o.uv = v.uv; return o;
   }
   half4 frag(Output i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float t = saturate(i.uv.x);
    float ripple = sin(17*t - _Time.y*18) + .4*sin(31*t - _Time.y*23);
    float crossSection = abs(i.uv.y*2 - 1 + t*.15*ripple);
    float edge = 1 - smoothstep(.08, 1, crossSection);
    float core = edge * edge * (1 - smoothstep(.06,.72,t));
    half3 color = lerp(half3(1,.19,.025), half3(1,.89,.57), core);
    float fade = (1-smoothstep(.12,1,t)) * edge * (.93+.07*ripple*t);
    return half4(color, fade);
   }
   ENDHLSL
  }
 }
}
