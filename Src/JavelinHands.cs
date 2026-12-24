using System.Collections.Generic;
using UnityEngine;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using UV=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N {
    // The stock crew mesh has no finger chains. These closed-grip poses
    // stay registered to the handles while the arm IK follows each cuff.
    internal static class JavelinHands {
        static Mesh right,left,rightLow,leftLow;
        static Material fabric;
        static Texture2D swatches;
        static V Grip(bool support)=>support?JavelinArt.SupportHand:JavelinArt.FiringHand;
        internal static V Wrist(bool support)=>Grip(support)+new V(support?-.032f:.032f,-.010f,-.061f);
        internal static Transform Create(Transform tube,bool support){
            if(!tube)return null;
            if(!fabric){
                var shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader)return null;
                MakeFabric(shader);
                right=new Pose(false,false).Build(); left=new Pose(true,false).Build();
                rightLow=new Pose(false,true).Build(); leftLow=new Pose(true,true).Build();
            }
            var go=new GameObject(support?"Support grip":"Firing grip"){layer=tube.gameObject.layer};
            go.transform.SetParent(tube,false);
            var group=go.AddComponent<LODGroup>();
            LOD Level(Mesh mesh,float size){
                var part=new GameObject(mesh.name){layer=go.layer};
                part.transform.SetParent(go.transform,false);
                part.transform.localPosition=Grip(support);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var draw=part.AddComponent<MeshRenderer>();
                draw.sharedMaterial=fabric;
                draw.allowOcclusionWhenDynamic=false;
                return new LOD(size,new Renderer[]{draw});
            }
            group.SetLODs(new[]{Level(support?left:right,.016f),Level(support?leftLow:rightLow,.0004f)});
            group.RecalculateBounds();
            return go.transform;
        }
        internal static void Release(){
            if(right)U.Destroy(right);
            if(left)U.Destroy(left);
            if(rightLow)U.Destroy(rightLow);
            if(leftLow)U.Destroy(leftLow);
            if(fabric)U.Destroy(fabric);
            if(swatches)U.Destroy(swatches);
            right=left=rightLow=leftLow=null;
            fabric=null;swatches=null;
        }
        enum Cloth { Hide,Binding,Pad,Seam }
        static void MakeFabric(Shader shader){
            // Worn charcoal leather, dark stretch panels, woven knuckle pads.
            int[] rgb={0x34342e,0x252624,0x383a37,0x40413b};
            var pixels=new Color32[256*64];
            uint seed=19217;
            for(int i=0;i<pixels.Length;i++){
                int x=i%256,y=i/256,k=x/64,col=rgb[k];
                seed=unchecked(seed*1664525u+1013904223u);
                int grain=(int)(seed>>28)-8;
                if(k==2)grain+=((x+y*2)&3)*7-10;
                pixels[i]=new Color32((byte)((col>>16)+grain),(byte)(((col>>8)&255)+grain),
                    (byte)((col&255)+grain),255);
            }
            swatches=new Texture2D(256,64,TextureFormat.RGBA32,true,false){
                name="Owl gloves",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,anisoLevel=2};
            swatches.SetPixels32(pixels);swatches.Apply(true,true);
            fabric=new Material(shader){name="Owl glove leather",hideFlags=HideFlags.HideAndDontSave};
            fabric.SetTexture("_BaseMap",swatches);
            fabric.SetColor("_BaseColor",Color.white);
            fabric.SetFloat("_Metallic",0);
            fabric.SetFloat("_Smoothness",.22f);
        }
        readonly struct Ring {
            internal readonly V p;
            internal readonly float width,height;
            internal Ring(float x,float y,float z,float w,float h=0){
                p=new V(x,y,z);width=w;height=h>0?h:w;
            }
        }
        sealed class Pose {
            readonly List<V> points=new List<V>(960);
            readonly List<UV> uv=new List<UV>(960);
            readonly List<int> indices=new List<int>(5400);
            readonly bool left,low;
            internal Pose(bool support,bool distant){left=support;low=distant;}
            void Face(int a,int b,int c){
                indices.Add(a);indices.Add(left?c:b);indices.Add(left?b:c);
            }
            // A continuous section sweeps from the back of each knuckle
            // around the handle. Shared ring vertices keep the folds soft.
            void Sweep(Cloth k,int n,params Ring[] path){
                int first=points.Count;
                for(int i=0;i<path.Length;i++){
                    Ring ring=path[i];
                    V t=path[Min(i+1,path.Length-1)].p-path[Max(i-1,0)].p;
                    V normal=new V(t.z,0,-t.x).normalized;
                    int start=points.Count;
                    for(int j=0;j<n;j++){
                        float a=2*PI*j/n;
                        V p=ring.p+normal*(Cos(a)*ring.width)+V.up*(Sin(a)*ring.height);
                        points.Add(new V(left?-p.x:p.x,p.y,p.z)*.001f);
                        uv.Add(new UV(((int)k*64+6+52*i/(path.Length-1f))/256f,(32+25*Sin(a))/64f));
                        if(i==0)continue;
                        int b=start+j,c=start+(j+1)%n;
                        Face(b-n,c-n,c);Face(b-n,c,b);
                    }
                }
                int last=points.Count-n;
                for(int j=1;j<n-1;j++){
                    Face(first,first+j+1,first+j);Face(last,last+j,last+j+1);
                }
            }
            void Palm(){
                int n=low?8:14;
                Sweep(Cloth.Hide,n,
                    new Ring(32,-10,-78,24,29),new Ring(32,-10,-61,26,32),
                    new Ring(30,-9,-44,26,39),new Ring(31,-6,-30,22,44),
                    new Ring(35,-5,-16,15,45),new Ring(37,-5,0,14,44),
                    new Ring(37,-5,10,12,39),new Ring(36,-6,15,8,31));
                if(low)return;
                Sweep(Cloth.Binding,12,
                    new Ring(32,-10,-84,24,30),new Ring(32,-10,-82,28,34),
                    new Ring(32,-10,-65,28,35),new Ring(32,-10,-62,26,32));
                Sweep(Cloth.Seam,12,new Ring(32,-10,-68,28.6f,35.4f),new Ring(32,-10,-66,28.6f,35.4f));
                Sweep(Cloth.Binding,10,new Ring(52,-8,-58,4,16),new Ring(52,-7,-49,6,28),
                    new Ring(49,-6,-30,6,34),new Ring(48,-6,-13,5,32),new Ring(47,-6,-6,4,23));
                Sweep(Cloth.Pad,12,new Ring(55,-7,-53,3,16),new Ring(54,-6,-48,5,25),
                    new Ring(52,-6,-30,5,30),new Ring(50,-6,-16,4,27),new Ring(49,-6,-10,3,18));
            }
            void Finger(int digit){
                float y=27-digit*21;
                float w=digit==3?9.1f:10.4f;
                float rise=digit==0?11:digit==1?2:0;
                float z=32-y*.105f+rise;
                float end=digit==3?19:digit==0?25:31;
                if(low){
                    Sweep(Cloth.Hide,5,new Ring(36,y,0,11),new Ring(32,y,z-11,11),
                        new Ring(18,y,z,w),new Ring(-17,y,z,w),new Ring(-end,y,z-13,8));
                    return;
                }
                Sweep(Cloth.Hide,9,
                    new Ring(36,y,-8,10),new Ring(37,y,3,12,11),
                    new Ring(36,y,11,12,10.8f),new Ring(33,y+1,z-14,10.7f,w),
                    new Ring(29,y+1,z-6,11,w),new Ring(21,y,z-1,11,w),
                    new Ring(11,y,z,10,w-.4f),new Ring(-2,y,z,10.8f,w),
                    new Ring(-14,y,z-1,10,w),new Ring(-end*.86f,y,z-7,9.5f,w-.5f),
                    new Ring(-end,y-1,z-13,9,w-1),new Ring(-end,y-1,z-17,6,6),
                    new Ring(-end,y-1,z-19,3));
                Sweep(Cloth.Binding,8,new Ring(46,y,-2,3,6),new Ring(46,y,5,5,9),
                    new Ring(45,y,12,5,9),new Ring(42,y,18,3,6));
                Sweep(Cloth.Pad,8,new Ring(49,y,0,2,5),new Ring(49,y,6,3,7),
                    new Ring(48,y,11,3,7),new Ring(45,y,16,2,4));
            }
            internal Mesh Build(){
                Palm();
                for(int i=0;i<4;i++)Finger(i);
                // The opposing thumb wraps behind the grip, ending below
                // the index finger on the inside of the control assembly.
                Sweep(Cloth.Hide,low?5:10,new Ring(27,-3,-48,16,24),
                    new Ring(12,6,-42,17,20),new Ring(-4,10,-37,16,17),
                    new Ring(-21,13,-32,13,14),new Ring(-31,15,-21,13,13),
                    new Ring(-34,16,-6,11,12),new Ring(-34,15,3,10),
                    new Ring(-33,14,8,6),new Ring(-33,14,10,3));
                var mesh=new Mesh{name=low?"Glove profile":"Glove detail",hideFlags=HideFlags.HideAndDontSave};
                mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
