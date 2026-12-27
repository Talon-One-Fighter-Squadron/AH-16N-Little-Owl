using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using UV=UnityEngine.Vector2;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace AH16N {
    // Visual mesh only. Local +Z points through the centre of the dark dome.
    internal static class JavelinRoundArt {
        internal const float Tip=.55f,Tail=-.55f;
        static Mesh sleeve,full,far;
        static Material finish;
        static Texture2D paint,surface;
        static bool failed;
        static V[] blade,normal;
        static UV[] map;
        static int[] faces;
        static readonly Hinge[] pivots=new Hinge[12];
        struct Hinge {
            internal int start,end;
            internal V point,axis;
        }

        // The twelve leaves use one small, per-instance mesh during the
        // unfolding animation. Fully open, the entire round is one draw.
        internal sealed class Wings : MonoBehaviour {
            internal GameObject deployed;
            internal MeshFilter shell;
            Mesh moving;
            V[] positions,normals;
            float previous=-1;
            internal void Bind(){
                moving=new Mesh{name="Owl opening vanes",hideFlags=HideFlags.HideAndDontSave};
                moving.MarkDynamic();
                positions=new V[blade.Length];normals=new V[blade.Length];
                moving.vertices=blade;moving.uv=map;moving.triangles=faces;
                moving.bounds=new Bounds(V.zero,new V(.48f,.48f,1.14f));
                GetComponent<MeshFilter>().sharedMesh=moving;
                Set(0);
            }
            internal void Set(float open){
                float t=Clamp01(open);
                if(t==previous)return;
                if(t>=1){
                    shell.gameObject.SetActive(false);
                    gameObject.SetActive(false);
                    deployed.SetActive(true);
                }else{
                    if(previous<0||previous>=1){
                        deployed.SetActive(false);
                        gameObject.SetActive(true);
                        shell.gameObject.SetActive(true);
                    }
                    // Fold flat along the sleeve. The narrower fan opens
                    // first, followed by the four broad tail paddles.
                    float fan=SmoothStep(0,1,t/.88f),paddle=SmoothStep(0,1,(t-.12f)/.88f);
                    for(int i=0;i<pivots.Length;i++){
                        var h=pivots[i];
                        // Pivot at the trailing corner. The leading edge
                        // tucks into the sleeve while the round is stowed.
                        V origin=h.point-V.forward*(i<8?.017f:.0285f);
                        Q turn=Q.AngleAxis(90*(1-(i<8?fan:paddle)),h.axis);
                        for(int k=h.start;k<h.end;k++){
                            positions[k]=origin+turn*(blade[k]-origin);
                            normals[k]=turn*normal[k];
                        }
                    }
                    moving.SetVertices(positions,0,positions.Length,MeshUpdateFlags.DontRecalculateBounds);
                    moving.SetNormals(normals);
                }
                previous=t;
            }
            void OnDestroy(){if(moving)U.Destroy(moving);}
        }
        internal static Transform Create(Transform parent,out Wings wings){
            wings=null;
            if(!parent||!Prepare())return null;
            Transform Child(string name,Transform owner){
                var go=new GameObject(name){layer=parent.gameObject.layer};
                go.transform.SetParent(owner,false);
                return go.transform;
            }
            MeshRenderer Part(Mesh mesh,Transform owner){
                var child=Child(mesh?mesh.name:"Opening vanes",owner);
                child.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=child.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial=finish;r.allowOcclusionWhenDynamic=false;
                r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;
                return r;
            }
            var body=Child("Owl Javelin",parent);
            var flying=Child("Open",body);
            var lod=flying.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[]{
                new LOD(.036f,new Renderer[]{Part(full,flying)}),
                new LOD(.0003f,new Renderer[]{Part(far,flying)})
            });
            lod.RecalculateBounds();
            wings=Part(null,body).gameObject.AddComponent<Wings>();
            wings.deployed=flying.gameObject;
            wings.shell=Part(sleeve,body).GetComponent<MeshFilter>();
            wings.Bind();
            return body;
        }
        internal static bool Prepare(){
            if(finish&&sleeve&&full&&far)return true;
            if(failed)return false;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return false;
            Release();
            try{
                Atlas();
                finish=new Material(shader){name="Owl round finish",hideFlags=HideFlags.HideAndDontSave};
                finish.SetTexture("_BaseMap",paint);finish.SetColor("_BaseColor",Color.white);
                finish.SetTexture("_MetallicGlossMap",surface);finish.EnableKeyword("_METALLICSPECGLOSSMAP");
                finish.SetTexture("_OcclusionMap",surface);finish.EnableKeyword("_OCCLUSIONMAP");
                finish.SetFloat("_OcclusionStrength",.82f);finish.SetFloat("_Metallic",1);
                finish.SetFloat("_Smoothness",1);finish.enableInstancing=true;
                var hi=new Form(true);
                hi.Blades(true);
                blade=hi.p.ToArray();normal=hi.n.ToArray();map=hi.uv.ToArray();faces=hi.indices.ToArray();
                hi.Clear();hi.Shell();sleeve=hi.Finish("Owl sleeve");
                hi.Blades();full=hi.Finish("Owl flight");
                var lo=new Form(false);lo.Shell();lo.Blades();far=lo.Finish("Owl flight silhouette");
                return true;
            }catch(Exception e){
                Release();failed=true;
                LittleOwl.Log.LogWarning("Owl round mesh unavailable: "+e.Message);
                return false;
            }
        }
        internal static void Release(){
            if(sleeve)U.Destroy(sleeve);if(full)U.Destroy(full);if(far)U.Destroy(far);
            if(finish)U.Destroy(finish);if(paint)U.Destroy(paint);if(surface)U.Destroy(surface);
            sleeve=full=far=null;finish=null;paint=surface=null;
            blade=normal=null;map=null;faces=null;failed=false;
        }

        // A single trilinear atlas holds the body wrap, glass, aged alloy,
        // enamel and shaded recesses. Spare pixels pad every tile for mips.
        enum Tone {Case,Vane,Edge,Steel,Rim,Dome,Soot,Cap,Joint}
        const int W=512,H=256;
        static Texture2D Page(bool linear){
            return new Texture2D(W,H,TextureFormat.RGBA32,true,linear){
                name=linear?"Owl round finish mask":"Owl round paint",hideFlags=HideFlags.HideAndDontSave,
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4
            };
        }
        static void Atlas(){
            int[] rgb={0x43463b,0x343738,0x676962,0x8f9086,0x9a8962,0x222e34,0x191b1b,0xbcb8a5,0x292d2b};
            int[] gloss={101,104,131,153,110,231,39,89,76};
            byte[] metal={43,65,101,169,139,110,3,19,83};
            paint=Page(false);surface=Page(true);
            var color=paint.GetPixelData<Color32>(0);var rough=surface.GetPixelData<Color32>(0);
            uint noise=0x5489ac;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int k=y<192?0:1+x/64;
                noise=unchecked(1664525u*noise+1013904223u);
                int speck=(int)(noise>>28)-8,occlusion=255;
                if(k==0){
                    int a=y%88;
                    if(x<165||x>404)k=(int)Tone.Joint;
                    // Pale longitudinal skin panels and fine inset joins.
                    if(x>=124&&x<392&&a>=36&&a<48){
                        k=(int)Tone.Steel;
                        if(a==36||a==47||x==124||x==391)occlusion=121;
                    }
                    if(x==126||x==164||x==290||x==377||x==404)occlusion=105;
                    if(x==127||x==165||x==291||x==378||x==405)speck+=15;
                    if((x>421&&x<452||x>284&&x<301||x>218&&x<236)&&a>18&&a<28){
                        k=(int)Tone.Cap;
                        if(a%2==1&&x%8>0&&a<26)speck-=43;
                    }
                    if((x+y*3)%41<2&&noise%4==0)speck+=10;
                    if((noise&511)==1)speck+=29;
                }
                if(k==(int)Tone.Dome)speck/=4;
                int c=rgb[k],i=y*W+x;
                byte Channel(int v)=>(byte)Clamp(((v&255)+speck)*occlusion/255,0,255);
                color[i]=new Color32(Channel(c>>16),Channel(c>>8),Channel(c),255);
                rough[i]=new Color32(metal[k],(byte)occlusion,0,(byte)Clamp(gloss[k]+speck,0,255));
            }
            paint.Apply(true,true);surface.Apply(true,true);
        }

        sealed class Form {
            internal readonly List<V> p,n;
            internal readonly List<UV> uv;
            internal readonly List<int> indices;
            readonly bool near;
            internal Form(bool near){
                this.near=near;
                int size=near?3360:288;
                p=new List<V>(size);n=new List<V>(size);uv=new List<UV>(size);
                indices=new List<int>(near?8304:576);
            }
            internal void Clear(){p.Clear();n.Clear();uv.Clear();indices.Clear();}
            internal Mesh Finish(string label){
                var m=new Mesh{name=label,hideFlags=HideFlags.HideAndDontSave};
                m.SetVertices(p);m.SetNormals(n);m.SetUVs(0,uv);
                m.SetTriangles(indices,0,true);m.UploadMeshData(true);return m;
            }
            void Vertex(V pos,V direction,Tone tone,float u,float v){
                p.Add(pos);n.Add(direction);
                uv.Add(tone==Tone.Case?new UV(.5f+pos.z*.875f,(8+176*v)/H):
                    new UV((64*((int)tone-1)+9+46*u)/W,(201+46*v)/H));
            }
            void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            // Sweep each section independently to preserve crisp edge breaks.
            void Ring(Tone tone,float z,float r,float end,float radius,float a0=0,float a1=0){
                int count=near?32:8;
                float dr=radius-r,dz=end-z;
                for(int i=0;i<=count;i++){
                    float v=(float)i/count,a=i==count?0:2*PI*v;
                    V axis=new V(Sin(a),-Cos(a),0);
                    V normal=(axis*dz-V.forward*dr).normalized;
                    int j=p.Count;
                    Vertex(axis*r+V.forward*z,tone==Tone.Dome?axis*Cos(a0)+V.forward*Sin(a0):normal,tone,0,v);
                    Vertex(axis*radius+V.forward*end,tone==Tone.Dome?axis*Cos(a1)+V.forward*Sin(a1):normal,tone,1,v);
                    if(i==0)continue;
                    if(r>0)Tri(j-2,j,j+1);
                    if(radius>0)Tri(j-2,j+1,j-1);
                }
            }
            void Face(V a,V b,V c,V d,Tone tone){
                int j=p.Count;V normal=V.Cross(b-a,c-a).normalized;
                Vertex(a,normal,tone,0,0);Vertex(b,normal,tone,0,1);
                Vertex(c,normal,tone,1,1);Vertex(d,normal,tone,1,0);
                Tri(j,j+1,j+2);Tri(j,j+2,j+3);
            }
            // A closed tapered slab with contrasting narrow edges.
            void Leaf(V at,V outwards,V right,float height,float chord,float tip,float depth,float rake,Tone face,Tone trim){
                V a=at-V.forward*(chord*.5f),b=at+V.forward*(chord*.5f);
                V top=at+outwards*height+V.forward*rake;
                V c=top+V.forward*(tip*.5f),d=top-V.forward*(tip*.5f);
                V h=right*(depth*.5f),j=h*.68f;
                Face(a-h,b-h,c-j,d-j,face);Face(b+h,a+h,d+j,c+j,face);
                if(!near)return;
                Face(c+j,d+j,d-j,c-j,trim);Face(a+h,b+h,b-h,a-h,face);
                Face(b+h,c+j,c-j,b-h,trim);Face(d+j,a+h,a-h,d-j,face);
            }
            internal void Blades(bool remember=false){
                for(int i=0;i<12;i++){
                    bool paddle=i>=8;
                    float a=(paddle?(i-8)*.5f+.125f:i*.25f)*PI;
                    V up=new V(-Sin(a),Cos(a),0),right=new V(up.y,-up.x,0);
                    V at=up*.062f+V.forward*(paddle?-.439f:-.126f);
                    int from=p.Count;
                    if(paddle)Leaf(at,up,right,.096f,.057f,.037f,.005f,-.007f,Tone.Vane,Tone.Edge);
                    else Leaf(at,up,right,.134f,.034f,.022f,.0035f,-.008f,Tone.Vane,Tone.Edge);
                    if(remember)pivots[i]=new Hinge{point=at,axis=right,start=from,end=p.Count};
                }
            }
            internal void Shell(){
                // Closed, recessed dark centre surrounded by a bright lip.
                if(near){
                    Ring(Tone.Soot,-.514f,0,-.514f,.017f);
                    Ring(Tone.Joint,-.514f,.017f,-.539f,.028f);
                    Ring(Tone.Soot,-.539f,.028f,Tail,.031f);
                    Ring(Tone.Rim,Tail,.031f,Tail,.034f);
                    Ring(Tone.Steel,Tail,.034f,-.544f,.037f);
                    Ring(Tone.Joint,-.544f,.037f,-.544f,.052f);
                    Ring(Tone.Steel,-.544f,.052f,-.547f,.054f);
                    Ring(Tone.Rim,-.547f,.054f,-.547f,.057f);
                    Ring(Tone.Cap,-.547f,.057f,-.537f,.061f);
                    Ring(Tone.Cap,-.537f,.061f,-.476f,.061f);
                    Ring(Tone.Edge,-.476f,.061f,-.472f,.062f);
                    for(int i=0;i<12;i++){
                        float a=i*PI/6;
                        V up=new V(-Sin(a),Cos(a),0),right=new V(up.y,-up.x,0);
                        Leaf(up*.045f-V.forward*.545f,up,right,.006f,.003f,.003f,.006f,0,Tone.Steel,Tone.Edge);
                    }
                }else{
                    Ring(Tone.Joint,Tail,0,Tail,.047f);
                    Ring(Tone.Cap,Tail,.047f,-.472f,.062f);
                }
                Ring(Tone.Case,-.472f,.062f,.463f,.062f);
                if(near){
                    foreach(float at in new[]{-.388f,-.067f,.339f,.442f}){
                        Ring(Tone.Joint,at-.003f,.062f,at-.002f,.063f);
                        Ring(Tone.Edge,at-.002f,.063f,at+.002f,.063f);
                        Ring(Tone.Steel,at+.002f,.063f,at+.003f,.062f);
                    }
                    for(int i=0;i<12;i++){
                        var h=pivots[i];V up=V.Cross(V.forward,h.axis);
                        float chord=i<8?.039f:.061f;
                        Leaf(h.point-up*.002f,up,h.axis,.005f,chord+.011f,chord,.010f,0,Tone.Edge,Tone.Steel);
                    }
                }
                Ring(Tone.Rim,.463f,.062f,.482f,.061f);
                Ring(Tone.Edge,.482f,.061f,.491f,.058f);
                Ring(Tone.Steel,.491f,.058f,.495f,.055f);
                const float pole=.495f,R=Tip-pole;
                int arcs=near?10:3;
                for(int i=0;i<arcs;i++){
                    float a=i*(PI*.5f/arcs),b=(i+1)*(PI*.5f/arcs);
                    Ring(Tone.Dome,pole+R*Sin(a),R*Cos(a),pole+R*Sin(b),i==arcs-1?0:R*Cos(b),a,b);
                }
            }
        }
    }
}
