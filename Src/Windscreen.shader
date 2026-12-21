Shader "Little Owl/Optical acrylic"
{
    Properties { _BaseColor("Absorption",Color)=(0.33,0.46,0.48,0.105)
        _Stress("Stress",Range(0,1))=0
        _Side("Impact side",Float)=1
        _Crazing("Fracture stages",2D)="black"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Stress, _Side;
            CBUFFER_END
            TEXTURE2D(_Crazing); SAMPLER(sampler_Crazing);
            struct Vertex {
                float4 p:POSITION;
                float3 n:NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Vary {
                float4 p:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 world:TEXCOORD1;
                float height:TEXCOORD2;
                float2 crack:TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Vary Vert(Vertex v) {
                Vary o=(Vary)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.p.xyz);
                o.p=TransformWorldToHClip(o.world);
                o.height=v.p.y;
                float2 flatPos=float2(v.p.x*1.22*_Side,v.p.y-.11);
                float l=max(.0001,length(flatPos));
                o.crack=.5+.257*atan2(l,v.p.z-.055)*flatPos/l;
                o.n=TransformObjectToWorldNormal(v.n);
                return o;
            }
            half4 Frag(Vary i, FRONT_FACE_TYPE side:FRONT_FACE_SEMANTIC):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half exterior=IS_FRONT_VFACE(side,1.0h,0.0h);
                float3 n=normalize(i.n), v=GetWorldSpaceNormalizeViewDir(i.world);
                half edge=1.0h-saturate(abs(dot(n,v)));
                half f=0.039h+0.81h*edge*edge*edge*edge;
                float3 ray=reflect(-v,n);
                half4 cube=SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0,samplerunity_SpecCube0,ray,1.15);
                half3 env=DecodeHDREnvironment(cube,unity_SpecCube0_HDR);
                Light sun=GetMainLight();
                half shine=pow(saturate(dot(ray,sun.direction)),730.0);
                half k=f*lerp(0.028h,1.0h,exterior);
                half tint=_BaseColor.a*lerp(0.105h,1.0h,exterior)*(0.84h+0.7h*edge);
                tint+=0.12h*exterior*(1.0h-smoothstep(-0.255h,0.396h,i.height));
                half3 color=env*k+_BaseColor.rgb*tint*0.28h+sun.color*(shine*exterior*0.36h);
                half opacity=saturate(tint+k);
                UNITY_BRANCH if (_Stress>0.003h) {
                    half3 lines=SAMPLE_TEXTURE2D(_Crazing,sampler_Crazing,i.crack).rgb;
                    half3 stages=smoothstep(half3(.02h,.28h,.63h),half3(.27h,.60h,.95h),_Stress.xxx);
                    half cracks=saturate(dot(stages,lines))*lerp(.58h,.93h,exterior);
                    color=lerp(color,.16h+env*.38h+sun.color*.11h,cracks);
                    opacity+=cracks*(1.-opacity);
                }
                return half4(color,opacity);
            }
            ENDHLSL
        }
    }
}
