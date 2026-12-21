Shader "Little Owl/Exhaust refraction" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            struct App {
                float4 pos : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct ToPixel {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fade : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            ToPixel Vert(App v) {
                ToPixel o=(ToPixel)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.fade=v.color.a;
                o.uv=v.uv;
                return o;
            }
            half4 Frag(ToPixel i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // Some render paths do not provide scene colour. In those views this pass is clear.
                clip(min(_CameraOpaqueTexture_TexelSize.z,_CameraOpaqueTexture_TexelSize.w)-32.);
                float2 p=i.uv*2.-1.;
                float edge=saturate(1.-dot(p,p));
                float mask=i.fade*edge*edge;
                float t=_Time.y;
                float2 d=float2(sin(dot(p,float2(3.8,13.0))+t*7.2)+.39*sin(p.y*27.-t*6.1),
                              cos(dot(p,float2(11.0,3.5))-t*8.3)+.51*cos(p.x*19.+t*6.2));
                float2 uv=GetNormalizedScreenSpaceUV(i.pos);
                float2 delta=d*edge*_CameraOpaqueTexture_TexelSize.xy*min(2.35,14./max(1.,i.pos.w>0?rcp(i.pos.w):90.));
                half3 scene=SampleSceneColor(uv+delta);
                return half4(scene,.42*mask);
            }
            ENDHLSL
        }
    }
}
