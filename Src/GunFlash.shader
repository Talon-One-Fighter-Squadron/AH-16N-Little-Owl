Shader "Little Owl/Muzzle" {
    Properties { [HideInInspector] _Pulse("Pulse", Vector) = (0,0,0,0) }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One
            ZWrite Off
            ColorMask RGB
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Pulse;
            CBUFFER_END
            struct App { float4 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Pixel {
                float4 p:SV_POSITION;
                float3 local:TEXCOORD0;
                float3 eye:TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Pixel Vert(App v){
                Pixel o=(Pixel)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local=v.p.xyz;
                o.p=TransformObjectToHClip(v.p.xyz);
                o.eye=TransformWorldToObject(GetCameraPositionWS());
                return o;
            }
            // Integrate through the small forward box in muzzle space. The
            // plume starts at z=0 in every view, even looking straight into it.
            half4 Frag(Pixel i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 ray=normalize(i.local-i.eye);
                float3 hi=float3(.16,.16,.64),lo=float3(-.16,-.16,0);
                float3 exitDist=lerp(i.local-lo,hi-i.local,step(0.,ray))/max(abs(ray),.00001);
                float reach=min(exitDist.x,min(exitDist.y,exitDist.z));
                float3 stride=ray*(reach/20.);
                float3 p=i.local+.5*stride;
                float energy=0.,fringe=0.;
                [unroll] for(int n=0;n<20;n++,p+=stride){
                    float z=saturate(p.z*_Pulse.z);
                    float phase=_Pulse.x+z*31.;
                    float2 q=p.xy+float2(sin(phase),cos(phase*1.31))*(.001+.004*z);
                    float radius=(.015+.022*saturate(z*8.))*(1.-.80*z)*_Pulse.w;
                    float d=dot(q,q)/max(1e-6,radius*radius);
                    float wisp=sin(phase*1.5+q.x*176.+q.y*101.)*cos(phase+q.y*205.-q.x*172.);
                    float streak=saturate(.64+.52*wisp+.26*sin(phase+q.x*111.));
                    float feather=(1.-z)*(1.-z);
                    energy+=exp2(-4.8*d)*feather*(.88+.26*wisp);
                    fringe+=exp2(-1.18*d)*(1.-z)*streak;
                }
                float3 rgb=energy*float3(4.4,2.45,.9)+fringe*float3(1.20,.26,.028);
                return half4(rgb*(reach*1.77*_Pulse.y),0);
            }
            ENDHLSL
        }
    }
}
