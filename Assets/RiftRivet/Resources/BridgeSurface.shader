Shader "RiftRivet/BridgeSurface"
{
    Properties
    {
        _MainTex ("Artwork", 2D) = "white" {}
        _Grid ("Grid", 2D) = "white" {}
        _Area ("UV window", Vector) = (0,0,1,1)
        _Layout ("Width, height, style, state", Vector) = (1,1,0,0)
        _Tint ("Accent", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Grid); SAMPLER(sampler_Grid);
            CBUFFER_START(UnityPerMaterial)
                float4 _Layout, _Area, _Tint;
            CBUFFER_END
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; float2 side:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float side:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.uv;
                o.side=v.side.x;
                return o;
            }

            // Work in millimetres so the rivets and the pitch of the mesh stay fixed.
            float2 slice(float2 uv, float2 size, float border, float atlasBorder)
            {
                float2 edge=abs(uv-.5);
                float2 outer=min(.49,border/size);
                float2 inside=edge*(.5-atlasBorder)/(.5-outer);
                float2 outside=.5-(.5-edge)*atlasBorder/outer;
                return .5+sign(uv-.5)*lerp(inside,outside,step(.5-outer,edge));
            }
            half4 frag(Output i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.uv, size=_Layout.xy*1000;
                float2 edge=(.5-abs(uv-.5))*size;
                float rim=min(edge.x,edge.y);
                float mode=_Layout.z, state=_Layout.w;
                if(mode<.5)
                {
                    half4 paint=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,_Area.xy+uv*_Area.zw);
                    clip(paint.a-.36);
                    return half4(paint.rgb*_Tint.rgb,1);
                }
                if(mode<1.5)
                {
                    half4 brace=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,slice(uv,size,25,21./160));
                    half3 grid=SAMPLE_TEXTURE2D(_Grid,sampler_Grid,frac(uv*size/76)).rgb;
                    half3 panel=grid+half3(.003,.010,.018)*(.36+uv.y*uv.y);
                    panel+=half3(.004,.022,.03)*saturate(1-(size.y*(1-uv.y))/50);
                    return half4(lerp(panel,brace.rgb,brace.a),1);
                }
                if(mode<2.5)
                {
                    half4 face=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,slice(uv,size,11,10./64));
                    half3 light=state>1.5 ? half3(1,.48,.085) : half3(.13,.71,.81);
                    if(i.side>.01)
                    {
                        half3 wall=half3(.006,.019,.032)+half3(.07,.12,.16)*saturate(1-i.side*.07)*uv.y;
                        wall+=light*(state>.5?.8:.19)*saturate(1-abs(i.side-3)*.4);
                        return half4(wall*(state<-.5?.42:1),1);
                    }
                    rim-=3;
                    half3 metal=face.rgb+half3(.017,.031,.05)*(.22+.78*uv.y);
                    metal+=light*(.012*uv.y+.055*saturate((uv.y-.86)*7));
                    if(state<-.5) metal*=.48;
                    if(state>.5)
                    {
                        metal+=light*(.035+.09*uv.y);
                        if(rim<1.6 || uv.y*size.y<3.4) metal=light;
                    }
                    else if(rim<1.2) metal=half3(.048,.103,.136);
                    if(_Tint.a>.5)
                    {
                        if(state<.5) metal=metal*.65+_Tint.rgb*.066;
                        if(uv.x*size.x<4) metal=_Tint.rgb;
                    }
                    return half4(metal,1);
                }
                // Segmented instrument bars with a recessed, unlit remainder.
                float level=step(uv.x,state);
                float tick=step(1.5,frac(uv.x*size.x/12)*12);
                return half4(lerp(half3(.012,.033,.041),_Tint.rgb*(.54+.46*uv.y),tick*level),1);
            }
            ENDHLSL
        }
    }
}
