Shader "RiftRivet/WormholeTransit" {
 Properties {
  _Progress ("Progress", Range(0,1)) = 0
  [HideInInspector] _FieldEntrance ("Sector entrance", Float) = 0
  [HideInInspector] _WorldGate ("World gate", Float) = 0
  [HideInInspector] _Gate ("Aperture", Vector) = (1,0,1,0)
  [HideInInspector] _DepthTest ("Depth test", Float) = 8
 }
 SubShader {
  Tags { "Queue"="Overlay" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   ZTest [_DepthTest]
   Cull Off
   HLSLPROGRAM
   #pragma multi_compile_instancing
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 position:SV_POSITION; float2 xy:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   float _Progress, _WorldGate, _FieldEntrance;
   float4 _Gate;
   Output vert(Input v) {
    Output o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.xy = v.vertex.xy * 2;
    if (_WorldGate > .5) {
     o.position = TransformObjectToHClip(v.vertex.xyz);
     o.xy.y *= _ProjectionParams.x;
    } else {
     o.position = float4(o.xy, UNITY_NEAR_CLIP_VALUE, 1);
    }
    return o;
   }
   half4 frag(Output i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 xy = _WorldGate > .5 ? i.xy * _Gate.z : i.xy * float2(_ScreenParams.x / _ScreenParams.y, 1);
    if (_WorldGate > .5 && dot(i.xy,i.xy) > 1) discard;
    float radius = max(length(xy), .025);
    float angle = atan2(xy.y, xy.x);
    float depth = log(radius);
    float arc = .5 + .5 * cos(angle * 3 + depth * 5 - _Progress * 7);
    float rings = pow(.5 + .5 * cos(depth * 13 - _Progress * 23), 7);
    float streak = pow(.5 + .5 * cos(angle * 39 + depth * 1.8), 18);
    float field = smoothstep(.02, .36, radius);
    half3 color = half3(.014,.022,.065) + field * (
        half3(.055,.075,.19) * arc + half3(.10,.57,.72) * rings * arc * arc
        + half3(.10,.15,.30) * streak * arc);
    float opacity = smoothstep(0,.39,_Progress) * (1 - smoothstep(.55,1,_Progress));
    if (_WorldGate > .5) {
     float edge = length(i.xy);
     if (_FieldEntrance > .5) {
      // Logarithmic arms and inward-travelling ripples fall into a dark central throat.
      float phase = 3*angle + 5.8*depth + _Time.y*1.45;
      float arms = pow(.5+.5*cos(phase), 3);
      float ripple = pow(.5+.5*cos(18*depth + 3.3*_Time.y), 5);
      float haze = smoothstep(.06,.39,edge);
      half3 entranceColor = half3(.021,.010,.032) + haze * (half3(.18,.052,.16)
              + arms*half3(.56,.20,.085) + arms*ripple*half3(.58,.40,.22));
      color = lerp(entranceColor,color,_Gate.y);
     }
     float opening = _Gate.x;
     // Faceted armour plates, an inner rail and recessed amber emitter slots.
     float sector = frac(angle * (16.0 / 6.2831853) + .5);
     float plate = smoothstep(.025,.075,min(sector,1-sector));
     float outer = .945 + .038 * plate;
     float aa = max(fwidth(edge),.002);
     float frame = smoothstep(.783-aa,.783+aa,edge) * (1-smoothstep(outer-aa,outer+aa,edge));
     float face = smoothstep(.805,.835,edge) * (1-smoothstep(.918,.95,edge));
     float light = .55 + .45 * cos(angle - 2.2);
     half3 metal = lerp(half3(.085,.097,.104),half3(.44,.42,.36),face*plate*(.45+.55*light));
     metal += half3(.32,.28,.22) * exp(-100*abs(edge-.80)) * (.4+.6*light);
     float slot = smoothstep(.13,.24,sector)*(1-smoothstep(.76,.87,sector));
     float emitter = exp(-105*abs(edge-.863)) * slot;
     float charge = smoothstep(0,.32,opening);
     metal += half3(1,.55,.17)*emitter*(.15+charge);
     float rim = exp(-48*abs(edge-.78));
     // Two opposed arcs lengthen around the same centre before the throat opens.
     float sweep = .5 + .5*cos(2*angle - opening*2.4);
     float arcs = smoothstep(.96-opening,1.04-opening,sweep);
     float throat = smoothstep(.26,.92,opening);
     float fieldMask = 1-smoothstep(.78*throat, .78*throat+.025, edge);
     float edgeLight = rim * arcs * smoothstep(0,.16,opening);
     opacity = max(throat * fieldMask, edgeLight);
     color += half3(.88,.53,.24) * rim * arcs * (1-_Gate.y);
     color = lerp(color,metal,frame);
     opacity = max(opacity,frame);
    }
    return half4(color / (1 + color), saturate(opacity));
   }
   ENDHLSL
  }
 }
}
