Shader "Little Owl/Helmet fusion" {
    Properties {
        [NoScaleOffset] _A ("Chin", 2D) = "black" {}
        [NoScaleOffset] _B ("Port", 2D) = "black" {}
        [NoScaleOffset] _C ("Starboard", 2D) = "black" {}
        [NoScaleOffset] _D ("Port aft", 2D) = "black" {}
        [NoScaleOffset] _E ("Starboard aft", 2D) = "black" {}
        [NoScaleOffset] _F ("Underfloor", 2D) = "black" {}
        [NoScaleOffset] _Rail ("Helmet tape", 2D) = "black" {}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-90" "RenderType"="Transparent" }
        Pass {
            Name "Six sectors"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_A); TEXTURE2D(_B); TEXTURE2D(_C);
            TEXTURE2D(_D); TEXTURE2D(_E); TEXTURE2D(_F);
            SAMPLER(sampler_A);
            float4x4 _IRVP[6];
            float4 _Valid0, _Valid1, _SkidL, _SkidR, _Cue, _IR;
            struct In {
                uint index:SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varying {
                float4 positionCS:SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varying Vert(In v) {
                Varying o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS=GetFullScreenTriangleVertexPosition(v.index);
                return o;
            }
            float lum(float3 colour){return dot(colour,float3(.257,.652,.091));}
            // Per-texel reprojection uses actual scene geometry, including roof
            // edges and decks. Invalid, stale and occluded samples yield to
            // the high resolution eye image so there is no seam or double edge.
            void Take(inout float2 sum, TEXTURE2D_PARAM(feed,ss), float4 p, float ready, float light) {
                float2 ndc=p.xy/max(.002,p.w);
                float lim=max(abs(ndc.x),abs(ndc.y));
                if(ready<=0 || p.w<=.045 || p.w>640 || lim>1) return;
                float ir=lum(SAMPLE_TEXTURE2D_LOD(feed,ss,ndc*.5+.5,0).rgb);
                float w=ready*(1-smoothstep(.48,.99,lim))*smoothstep(.045,.18,p.w);
                float error=abs(ir-light)/(.019+ir+light);
                w*=1-smoothstep(.20,.68,error);
                sum+=float2(ir,1)*w;
            }
            float SegDistance(float2 p,float2 a,float2 b) {
                float2 d=b-a;
                float t=saturate(dot(p-a,d)/max(.001,dot(d,d)));
                return length(a+t*d-p);
            }
            void Shoe(inout float strength,inout half3 c,float2 pos,float4 seg,float enabled,float side,float px) {
                if(enabled<.01)return;
                float2 s=_ScaledScreenParams.xy;
                float2 a=seg.xy*s,b=seg.zw*s;
                float2 up=(a-b)/max(length(a-b),.05);
                float2 inward=side*float2(up.y,-up.x);
                float k=min(18*px,max(3*px,length(a-b)*.18));
                float d=min(SegDistance(pos,a,b),min(SegDistance(pos,a,a+inward*k),SegDistance(pos,b,b+inward*k*.6)));
                float v=enabled*.98;
                strength=max(strength,v*(1-smoothstep(1.7*px,2.9*px,d)));
                c*=1-.75*v*(1-smoothstep(1.6*px,3.0*px,d));
                c=lerp(c,half3(.34,1.30,1.55),v*(1-smoothstep(.84*px,1.76*px,d)));
            }
            half4 Frag(Varying o):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(o);
                float2 uv=o.positionCS.xy/_ScaledScreenParams.xy;
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 eye=SampleSceneColor(uv);
                float l=lum(eye);
                float4 p=float4(world,1);
                float2 accum=0;
                Take(accum,TEXTURE2D_ARGS(_A,sampler_A),mul(_IRVP[0],p),_Valid0.x,l);
                Take(accum,TEXTURE2D_ARGS(_B,sampler_A),mul(_IRVP[1],p),_Valid0.y,l);
                Take(accum,TEXTURE2D_ARGS(_C,sampler_A),mul(_IRVP[2],p),_Valid0.z,l);
                Take(accum,TEXTURE2D_ARGS(_D,sampler_A),mul(_IRVP[3],p),_Valid0.w,l);
                Take(accum,TEXTURE2D_ARGS(_E,sampler_A),mul(_IRVP[4],p),_Valid1.x,l);
                Take(accum,TEXTURE2D_ARGS(_F,sampler_A),mul(_IRVP[5],p),_Valid1.y,l);
                float flux=lerp(l,accum.x/max(.001,accum.y),.42*saturate(accum.y*1.75));
                float y=1-exp2(-1.52*pow(max(flux*_IR.x,.00003),.79));
                float2 h=uv*2-1;
                y*=(1-.072*dot(h,h))*_IR.z;
                half3 result=y*half3(.91,.98,1.03)+half3(.0017,.003,.0046);
                // In daylight let a trace of visible colour through the IR luminance.
                // Yellow taxi lines and the change from turf to concrete stay distinct.
                float3 colourRatio=clamp((eye+.017)/(l+.017),.34,1.78);
                result*=lerp(1,colourRatio,.32*_IR.w);
                float2 screen=float2(uv.x,uv.y);
                // The URP stack renders this pass to an intermediate target.
                // Match its viewport convention to the projected skid points.
                #if UNITY_UV_STARTS_AT_TOP
                    if(_ProjectionParams.x>0)screen.y=1-screen.y;
                #endif
                float2 pixels=screen*_ScaledScreenParams.xy;
                float px=max(1,_ScaledScreenParams.y/950);
                // Preserve distant terrain, weather, cloud silhouettes and lights.
                // The six short-range apertures have no valid radiance there.
                float distanceFromEye=length(world-GetCameraPositionWS());
                float strength=1-smoothstep(160,630,distanceFromEye)*lerp(.74,.98,_Valid1.z);
                Shoe(strength,result,pixels,_SkidL,_Cue.x,1,px);
                Shoe(strength,result,pixels,_SkidR,_Cue.y,-1,px);
                return half4(result,_IR.y*strength);
            }
            ENDHLSL
        }
        Pass {
            Name "Cockpit projection"
            Tags { "LightMode"="LBHelmetProjection" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Project
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D_X(_LBHelmetWorld);
            float4x4 _ViewToBird;
            float4 _Transmission;
            float4 _Boresight[6];
            TEXTURE2D(_Rail); SAMPLER(sampler_Rail);
            float coverage(float3 direction) {
                float ideal=0,live=0;
                [unroll] for(int n=0;n<6;n++) {
                    float alignment=dot(direction,_Boresight[n].xyz);
                    ideal=max(ideal,alignment);
                    live=max(live,alignment*_Boresight[n].w);
                }
                // Partial overlaps keep working following damage. Where the
                // only matching aperture has been lost the cockpit comes back.
                return 1-smoothstep(.025,.395,ideal-live);
            }
            // Short and long tails of the intensifier's point spread. Sample
            // fused radiance *before* painting the flight deck or its lettering.
            // Bright concrete and black sky should not produce a uniform haze.
            float4 _Phosphor;
            float gleam(float2 uv) {
                float3 c=SAMPLE_TEXTURE2D_X_LOD(_LBHelmetWorld,sampler_LinearClamp,uv,0).rgb;
                return min(1.7,dot(c,float3(.21,.67,.12)));
            }
            float four(float2 uv,float2 axis) {
                float2 across=float2(-axis.y,axis.x);
                float2 step=rcp(_ScaledScreenParams.xy)*clamp(_ScaledScreenParams.y/918,.77,2.7);
                return .25*(gleam(uv+axis*step)+gleam(uv-axis*step)+gleam(uv+across*step)+gleam(uv-across*step));
            }
            float3 intensify(float3 scene,float2 screen,float2 uv,float blend) {
                float3 luma=float3(.21,.67,.12);
                float l=max(0,dot(scene,luma));
                float rim=dot(screen-.5,screen-.5);
                float a=four(uv,float2(1.30,.74));
                float b=four(uv,float2(3.44,-2.19));
                float c=four(uv,float2(8.1,2.63));
                float r=.46*a+.34*b+.20*c;
                float glow=max(0,r-.88*l);
                glow*=smoothstep(.048,.46,r);
                float bias=_Phosphor.x*(.93+.65*rim);
                // A pale blue phosphor in the middle tones, a cooler black
                // floor and a small diffuse halo rather than defocusing detail.
                float3 gain=float3(-.204,.027,.297);
                float3 blue=scene*(1+bias*gain);
                blue+=bias*float3(.0002,.0015,.0051)*(1-saturate(l*1.2));
                blue+=_Phosphor.y*glow*float3(.49,.93,1.39);
                blue*=1-.16*rim;
                float warning=max(scene.r-1.65*scene.g,scene.g-1.72*max(scene.r,scene.b));
                return lerp(scene,blue,blend*(1-.71*smoothstep(.045,.29,warning)));
            }
            half4 Strip(float4 scene,float2 uv,float2 rawUV,float amount) {
                scene.rgb=intensify(scene.rgb,uv,rawUV,amount);
                float2 size=_ScaledScreenParams.xy;
                float scale=clamp(min(size.x/1280,size.y/945),.74,3);
                float2 loc=(uv*size-float2(size.x*.5,.032*size.y))/(float2(235,35)*scale)+float2(.5,0);
                if(all(loc>=0)&&all(loc<1)) {
                    half4 strip=SAMPLE_TEXTURE2D_LOD(_Rail,sampler_Rail,loc,0);
                    scene.rgb=lerp(scene.rgb,strip.rgb,_Transmission.x*strip.a);
                }
                return scene;
            }
            // Dimensions are in metres in the aircraft datum. Restrict the
            // exclusion to the front glass, dials, annunciators and inner seals.
            // A hand or a control in front of a display still receives video.
            float3 panel(float3 p,float3 centre,float pitch,float yaw) {
                float sx,cx,sz,cz;
                sincos(radians(pitch),sx,cx);
                sincos(radians(yaw),sz,cz);
                float3 d=p-centre;
                float z=dot(d.xz,float2(-sz,cz));
                return float3(dot(d.xz,float2(cz,sz)),d.y*cx+z*sx,d.y*sx-z*cx);
            }
            float boundary(float2 xy,float2 size,float radius) {
                float2 q=abs(xy)-size+radius;
                return min(max(q.x,q.y),0)+length(max(q,0))-radius;
            }
            float uncovered(float3 p) {
                float3 a=panel(p,float3(-.315,.161,1.127),14,3);
                float3 b=panel(p,float3(.323,.152,1.115),14,-22);
                float3 d=panel(p,float3(0,.115,1.179),9,0);
                float3 r=panel(p,float3(0,-.146,.831),73.4,0);
                float f= max(boundary(a.xy,float2(.126,.106),.010),abs(a.z-.007)-.025);
                f=min(f, max(boundary(b.xy,float2(.117,.099),.010),abs(b.z-.007)-.025));
                f=min(f, max(boundary(d.xy-float2(0,.027),float2(.163,.173),.008),abs(d.z-.010)-.027));
                f=min(f, max(boundary(r.xy-float2(-.027,.132),float2(.057,.027),.004),abs(r.z-.004)-.014));
                return smoothstep(-.001,.015,f);
            }
            float delta(float2 uv,float origin) {
                return saturate(abs(SampleSceneDepth(uv)-origin)/max(.00004,.22*origin));
            }
            half4 Project(Varyings i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                float4 scene=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
                float3 fused=SAMPLE_TEXTURE2D_X_LOD(_LBHelmetWorld,sampler_LinearClamp,uv,0).rgb;
                float2 viewUV=uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if(_ProjectionParams.x>0)viewUV.y=1-viewUV.y;
                #endif
                float raw=SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if(raw<=.000001)return Strip(scene,viewUV,uv,_Transmission.x);
                    float z=raw;
                #else
                    if(raw>=.999999)return Strip(scene,viewUV,uv,_Transmission.x);
                    float z=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                #endif
                float3 view=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_P);
                float3 p=mul(_ViewToBird,float4(view,1)).xyz;
                float cabin=uncovered(p);
                float amount=_Transmission.x;
                float3 ray=normalize(mul((float3x3)_ViewToBird,view));
                // Clear the forward sector most. There is no hard boundary as
                // the pilot pans down across the pedal box and side rails.
                amount*=coverage(ray);
                float front=smoothstep(.25,.91,ray.z);
                float transmission=lerp(_Transmission.y,.827,front);
                if(amount<.001)return Strip(scene,viewUV,uv,amount);
                float2 t=max(1,_ScaledScreenParams.y/1080)/_ScaledScreenParams.xy;
                float edge=max(max(delta(uv+t.xy*float2(1,0),raw),delta(uv-t.xy*float2(1,0),raw)),
                               max(delta(uv+t.xy*float2(0,1),raw),delta(uv-t.xy*float2(0,1),raw)));
                // Use display-referred weights. A straight linear blend with the
                // sunlit apron would wash out dark seat webbing and controls.
                float3 shell=sqrt(max(0,scene.rgb));
                float3 ir=sqrt(max(0,fused));
                float shade=saturate(1-dot(shell,float3(.51,1.34,.15)));
                float3 lit=shell*(1+.47*shade)+float3(.008,.026,.031)*shade;
                float3 colour=lerp(lit,ir,transmission);
                float3 rim=lerp(float3(.42,.67,.70),float3(.06,.15,.17),smoothstep(.36,.74,ir.g));
                colour=lerp(colour,rim,edge*_Transmission.z*(1-.50*front));
                // Preserve contrast of the moving horizon and video. Dark glass
                // receives a restrained projection, with less wash on lettering.
                float bright=dot(shell,float3(.30,.59,.11));
                float ink=smoothstep(.37,.74,bright)+.15*smoothstep(.50,.9,shell.r);
                float transfer=lerp(_Transmission.w-.07,_Transmission.w,front);
                // Green lettering loses far less contrast than the blue/brown
                // attitude fields and the video. Don't double-expose bold ticks.
                float3 glass=lerp(shell,ir,transfer*(1-.45*saturate(ink)));
                colour=lerp(glass,colour,cabin);
                return Strip(float4(lerp(scene.rgb,colour*colour,amount),scene.a),viewUV,uv,amount);
            }
            ENDHLSL
        }
        Pass {
            Name "Runner tint"
            Tags { "LightMode"="LBRunner" }
            Cull Back ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex SkidVertex
            #pragma fragment SkidColour
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _ShoeColour;
            struct Geometry {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Surface {
                float4 pos:SV_POSITION;
                float3 normal:TEXCOORD0;
                float3 sight:TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Surface SkidVertex(Geometry v) {
                Surface o=(Surface)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world=TransformObjectToWorld(v.vertex.xyz);
                o.pos=TransformWorldToHClip(world);
                o.sight=GetWorldSpaceViewDir(world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                return o;
            }
            half4 SkidColour(Surface i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float n=saturate(dot(normalize(i.normal),normalize(i.sight)));
                float rim=(1-n)*(1-n);
                float3 hue=lerp(_ShoeColour.rgb,_ShoeColour.rgb*float3(2.35,1.45,1.25),rim);
                return half4(hue,_ShoeColour.a*(.80+1.15*rim));
            }
            ENDHLSL
        }
        // A one-channel coverage buffer isolates the visible airframe from the
        // world. Positions use the same perspective and depth as the live eye.
        Pass {
            Name "Airframe coverage"
            Tags { "LightMode"="LBMask" }
            Cull Back ZWrite Off ZTest Always ColorMask R
            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment Coverage
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            struct Geometry {
                float4 vertex:POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Surface {
                float4 pos:SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Surface MaskVertex(Geometry i) {
                Surface o=(Surface)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=TransformObjectToHClip(i.vertex.xyz);
                return o;
            }
            half4 Coverage(Surface i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float depth=LoadSceneDepth(uint2(i.pos.xy));
                float tolerance=1.15e-6+min(1.1e-5,.095*fwidth(i.pos.z));
                clip(tolerance-abs(i.pos.z-depth));
                return half4(1,0,0,1);
            }
            ENDHLSL
        }
        Pass {
            Name "Airframe edges"
            Tags { "LightMode"="LBEdges" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Resolve
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            TEXTURE2D_X(_LBBodyMask);
            float4 _EdgeOptions;
            half3 colour(float2 p) {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,p,0).rgb;
            }
            float yOf(half3 c) { return sqrt(max(.000001,dot(c,float3(.235,.653,.112)))); }
            float readY(float2 uv) { return yOf(colour(uv)); }
            float maskAt(float2 uv) {
                return SAMPLE_TEXTURE2D_X_LOD(_LBBodyMask,sampler_PointClamp,uv,0).r;
            }
            // Search along the contour for the nearest change in coverage.
            // Long unbroken straight edges need no reconstruction.
            float endOfRun(float2 mid,float2 direction,float level,float threshold,out float phase) {
                phase=0;
                [unroll] for(int j=1;j<=5;j++) {
                    float t=j==5?7.0:j;
                    phase=readY(mid+t*direction)-level;
                    if(abs(phase)>=threshold)return t;
                }
                phase=0;return 9;
            }
            half4 Resolve(Varyings i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.texcoord;
                float2 x=float2(rcp(_ScaledScreenParams.x),0),y=float2(0,rcp(_ScaledScreenParams.y));
                half4 pixel=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
                float mask=maskAt(uv);
                float covered=max(mask,max(max(maskAt(uv-x),maskAt(uv+x)),max(maskAt(uv-y),maskAt(uv+y))));
                [branch] if(covered<.5)return pixel;
                half3 north=colour(uv-y),south=colour(uv+y),east=colour(uv+x),west=colour(uv-x);
                float n=yOf(north),s=yOf(south),e=yOf(east),w=yOf(west),v=yOf(pixel.rgb);
                float lo=min(v,min(min(n,s),min(w,e))),hi=max(v,max(max(n,s),max(w,e)));
                float contrast=hi-lo;
                [branch] if(contrast<max(.015,hi*.094))return pixel;
                float ne=readY(uv+x-y),se=readY(uv+x+y),nw=readY(uv-x-y),sw=readY(uv-x+y);
                float flat=abs(n+s-2*v)*2+abs(nw+sw-2*w)+abs(ne+se-2*e);
                float tall=abs(w+e-2*v)*2+abs(nw+ne-2*n)+abs(sw+se-2*s);
                bool horizontal=flat>=tall;
                float minus=horizontal?n:w, plus=horizontal?s:e;
                bool up=abs(minus-v)>abs(plus-v);
                float across=up?minus:plus;
                float2 stepAcross=(horizontal?y:x)*(up?-1:1);
                float2 stepAlong=horizontal?x:y;
                float level=.5*(v+across),threshold=max(.009,abs(v-across)*.255);
                float2 edge=uv+.5*stepAcross;
                float a,b;
                float da=endOfRun(edge,-stepAlong,level,threshold,a);
                float db=endOfRun(edge, stepAlong,level,threshold,b);
                float offset=(da<db?a:b)*(level-v)>0?.5-min(da,db)/(da+db):0;
                float mean=(2*(n+s+w+e)+nw+ne+sw+se)/12;
                float discontinuity=saturate(abs(v-mean)/contrast);
                float onePixel=smoothstep(.18,.89,discontinuity);
                float blend=max(offset,.48*onePixel);
                // A solitary glint on a bevel covers less than a sample. Reduce
                // only bright outliers relative to the closest adjacent material.
                float localPeak=max(max(n,s),max(w,e));
                float spike=smoothstep(.19,.78,saturate((v-localPeak)/max(contrast,.015)));
                blend=max(blend,spike*.68);
                // Keep strong isolated glints on bevels at their fractional width.
                // Mix in perceptual space so a bright background will not erode a dark rail.
                half3 other=horizontal?(up?north:south):(up?west:east);
                half3 sum=lerp(sqrt(max(pixel.rgb,0)),sqrt(max(other,0)),saturate(blend*_EdgeOptions.x));
                return half4(sum*sum,pixel.a);
            }
            ENDHLSL
        }
    }
}
