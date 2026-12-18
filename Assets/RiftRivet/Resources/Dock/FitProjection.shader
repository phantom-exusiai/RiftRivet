Shader "RiftRivet/DockFitProjection" {
 Properties {
    _BaseColor("Projection tint",Color)=(.64,.91,.65,1)
    _Hologram("Spatial projection",Float)=0
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   HLSLPROGRAM
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseColor;
   float _Hologram;
   CBUFFER_END
   struct Input {float4 vertex:POSITION;float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output {float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
   Output vert(Input v){Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.world=TransformObjectToWorld(v.vertex.xyz);o.position=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);return o;}
   half4 frag(Output i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.normal);
    half rim=pow(saturate(1-abs(dot(n,GetWorldSpaceNormalizeViewDir(i.world)))),2);
    if(_Hologram>.5)
    {
        // Spatial millimetres keep the stripes aligned across all submeshes and eyes.
        float3 p=i.world;
        float lines=p.y*280;
        float aa=max(.008,fwidth(lines));
        half stripe=(1-smoothstep(.04,.04+aa,abs(frac(lines)-.5)))*(1-saturate(aa));
        half sweep=exp2(-abs(frac(p.y*9-_Time.y*.42)-.5)*32);
        half light=.38+.27*saturate(n.y*.5+.5)+.60*rim+.22*stripe+.48*sweep;
        half3 tint=_BaseColor.rgb*half3(.39,.81,1.18);
        half3 col=tint*light+_BaseColor.rgb*(rim*.48+sweep*.25);
        return half4(col,saturate(.22+.44*rim+.20*stripe+.26*sweep));
    }
    half ruled=1-smoothstep(.03,.14,frac(i.world.y*17));
    return half4(_BaseColor.rgb*(.68+.32*rim),.14+.52*rim+.21*ruled);
   }
   ENDHLSL
  }
 }
}
