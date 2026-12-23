Shader "Little Owl/Enamel lettering" {
    Properties {
        [MainTexture] _BaseMap("Lettering",2D)="white"{}
        [MainColor] _BaseColor("Ink",Color)=(1,1,1,1)
        _Cabin("Deck legends",Float)=0
        _Flood("Panel lighting",Range(0,1))=0
        _Plate("Solid instrument",Float)=0
        _Badge("Airframe insignia",Float)=0
        _BadgeRect("Faction sprite",Vector)=(0,0,1,1)
        _BadgeFit("Insignia proportions",Vector)=(1,1,0,0)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-24" "IgnoreProjector"="True" }
        Pass {
            Name "Enamel"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite [_Plate] ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Cabin, _Flood, _Plate, _Badge;
                float4 _BadgeRect, _BadgeFit;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Input {
                float4 p:POSITION;
                float3 n:NORMAL;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Raster {
                float4 p:SV_POSITION;
                float2 uv:TEXCOORD0;
                half3 light:TEXCOORD1;
                float2 localUV:TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Raster Vert(Input v) {
                Raster o=(Raster)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=TransformObjectToHClip(v.p.xyz);
                o.localUV=(v.uv-.5)*_BadgeFit.xy+.5;
                o.uv=o.localUV*_BadgeRect.zw+_BadgeRect.xy;
                half3 n=TransformObjectToWorldNormal(v.n);
                Light sun=GetMainLight();
                half3 sh=max(0.0h,SampleSH(n));
                half3 direct=sun.color*saturate(dot(n,sun.direction));
                half3 deck=min(.76h,.029h+sh*1.18h+sun.color*.182h);
                deck+=half3(.206h,.24h,.219h)*_Flood;
                half3 shell=min(1.44h,.005h+sh*1.075h+direct*.31h);
                o.light=lerp(shell,deck,_Cabin);
                return o;
            }
            half4 Frag(Raster i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // The mip alpha measures the fraction of a pixel covered by paint.
                // A hard test here fills small letter counters and breaks fine lines.
                half4 raw=SAMPLE_TEXTURE2D_BIAS(_BaseMap,sampler_BaseMap,i.uv,-.38);
                if(_Badge>.5h){
                    raw.a*=all(abs(i.localUV-.5)<=.5)?1.0h:0.0h;
                    raw.rgb=lerp(raw.rgb,dot(raw.rgb,half3(.213h,.715h,.072h)).xxx,.18h);
                }
                float2 footprint=fwidth(i.uv)*lerp(2048,212,_Badge);
                half fade=1-smoothstep(10,22,max(footprint.x,footprint.y));
                half a=saturate(raw.a*(1.0h+_Cabin*.115h))*_BaseColor.a*fade;
                a=lerp(a,1,_Plate);
                return half4(raw.rgb*i.light*_BaseColor.rgb*a,a);
            }
            ENDHLSL
        }
    }
}
