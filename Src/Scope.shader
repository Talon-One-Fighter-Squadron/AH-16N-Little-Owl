Shader "Little Owl/Multifunction display" {
    Properties {
        [MainTexture] _BaseMap("Symbology", 2D) = "black" {}
        [MainColor] _BaseColor("Display colour", Color) = (0,0,0,1)
        [NoScaleOffset] _Feed("Sensor video", 2D) = "black" {}
        _Window("Viewport",Vector)=(0,0,0,0)
        _Region("Source",Vector)=(0,0,1,1)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass {
            Name "Scope"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Feed); SAMPLER(sampler_Feed);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _Window;
                float4 _Region;
            CBUFFER_END
            struct Vertex {
                float4 vertex:POSITION;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Raster {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Raster Vert(Vertex v) {
                Raster o=(Raster)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Raster i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 q=(i.uv-_Window.xy)/max(_Window.zw,.00001);
                half4 mark=SAMPLE_TEXTURE2D_BIAS(_BaseMap,sampler_BaseMap,i.uv,-.36);
                half3 c=mark.rgb*_BaseColor.rgb;
                // The game's camera already contains its own target marks, thermal mode
                // and identification. One sample in the original aspect, no readback.
                if(_Window.z>0 && all(q>=0) && all(q<=1)) {
                    half3 live=SAMPLE_TEXTURE2D(_Feed,sampler_Feed,_Region.xy+q*_Region.zw).rgb;
                    c=lerp(live*_BaseColor.rgb,c,mark.a);
                }
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
