Shader "RiftRivet/DeepSpaceStars"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Input { float4 vertex:POSITION; half4 color:COLOR; float3 uvSeed:TEXCOORD0; };
            struct Output { float4 clip:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };

            Output Vert(Input v)
            {
                Output o;
                float seed = v.uvSeed.z;
                float phase = seed * 67.3;
                float twinkle = .5 + .5 * sin(_Time.y * lerp(.85, 2.15, seed) + phase);
                float depth = frac(seed * 17.3);
                float3 world = TransformObjectToWorld(v.vertex.xyz);
                // More distant stars follow more of the camera translation.
                world.xz += _WorldSpaceCameraPos.xz * lerp(.30, .82, depth);
                o.clip = TransformWorldToHClip(world);
                o.uv = v.uvSeed.xy * 2 - 1;
                o.color = half4(v.color.rgb, lerp(.24, 1.0, twinkle) * lerp(1.0, .72, depth));
                return o;
            }

            half4 Frag(Output i):SV_Target
            {
                float radius = dot(i.uv,i.uv);
                half light = exp2(-5.5 * radius) * saturate(1-radius);
                return half4(i.color.rgb, i.color.a * light);
            }
            ENDHLSL
        }
    }
}
