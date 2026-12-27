using UnityEngine;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Timer=System.Diagnostics.Stopwatch;
using V=UnityEngine.Vector3;

namespace AH16N {
    // Listen on the actual rigid body. This is separate from the game's damage handling.
    internal sealed class StrikeSurface:MonoBehaviour {
        internal Action<V,V,float> contact;
        void OnCollisionEnter(Collision e){
            if(contact==null||e.contactCount==0||e.relativeVelocity.sqrMagnitude<22)return;
            var c=e.GetContact(0);
            contact(c.point,c.normal,Mathf.Abs(V.Dot(c.normal,e.relativeVelocity)));
        }
    }

    internal sealed partial class FlightDeck {
        void Watch(Panel p){
            if(p.skid||p.wing||p.skins==null)return;
            var receiver=p.part.gameObject.AddComponent<StrikeSurface>();
            receiver.contact=(at,normal,speed)=>{
                if(!this||!p.part||p.detached||speed<4.8f)return;
                if(speed>=13f&&(p.key=="Cabin"||p.key=="Keel"||p.key=="Nose")&&
                   a&&a.rb&&TryGetComponent<Transport>(out var passengers))
                    passengers.Crash(a.rb.linearVelocity-normal*speed,speed);
                var tr=p.part.transform;
                Hit(p,p.reference.MultiplyPoint3x4(tr.InverseTransformPoint(at)),
                    p.reference.MultiplyVector(tr.InverseTransformDirection(normal)).normalized,speed);
            };
        }
        static void Hit(Panel p,V point,V axis,float speed){
            if(speed<=p.energy)return;
            p.energy=speed;p.hit=point;p.direction=axis;
        }
        // A single neutral-space fold function is shared by distant and near geometry,
        // including bolts, placards, glazing and both sides of a thin sheet.
        static float Hash(float x){
            float n=x*482.352f;
            n-=Mathf.Floor(n);n*=(n+17.17f)*(n+19.89f);
            return n-Mathf.Floor(n);
        }
        Material tornAlloy;
        // Damage callbacks run serially on the Unity main thread. Only the final
        // private mesh belongs to the wreck. Reuse all staging storage across hits.
        static class DentBuffer {
            internal static readonly List<V> points=new List<V>(),before=new List<V>(),after=new List<V>();
            internal static readonly List<int> indices=new List<int>(),alloy=new List<int>();
            internal static float[] load=Array.Empty<float>(),strain=Array.Empty<float>();
            internal static V[] output=Array.Empty<V>();
            internal static readonly int lanes=Math.Max(1,Math.Min(6,Environment.ProcessorCount/2));
            internal static readonly float[] peaks=new float[lanes];
            static bool prepared;
            internal static void Prepare(){
                if(prepared)return;
                prepared=true;
                // The nose and cabin exceed 65,536 vertices. Reserve room for
                // the largest authored skin once, shared by all aircraft, so a
                // first impact doesn't discard six large staging buffers.
                Size(81920);
                if(indices.Capacity<81920)indices.Capacity=81920;
                if(alloy.Capacity<4096)alloy.Capacity=4096;
                // Let Mono initialize the parallel loop off the render thread.
                // This touches neither the live scratch arrays nor any Unity object.
                int n=lanes;
                if(n>1)Task.Run(()=>Parallel.For(0,n,_=>{}));
            }
            internal static void Size(int size){
                if(load.Length>=size)return;
                int capacity=size<=81920?81920:Mathf.NextPowerOfTwo(size);
                load=new float[capacity];strain=new float[capacity];
                output=new V[capacity];
                points.Capacity=before.Capacity=after.Capacity=capacity;
            }
        }
        // A hit updates positions, tears, material assignments and normals immediately.
        // Keep the existing tangent basis while the engine rebuilds the final ones.
        // Only normal-mapped materials consume tangents. Always service the visible
        // meshes first and drain the queue even after the pilot loses the aircraft.
        readonly List<Mesh> relight=new List<Mesh>(16);
        int lastFoldFrame=-1;
        int deferredLighting;
        readonly List<Material> damageMaterials=new List<Material>(16);
        void QueueRelight(MeshRenderer skin,Mesh mesh){
            lastFoldFrame=Time.frameCount;
            skin.GetSharedMaterials(damageMaterials);
            foreach(var material in damageMaterials){
                if(!material||!material.IsKeywordEnabled("_NORMALMAP"))continue;
                if(skin.isVisible)relight.Insert(0,mesh);else relight.Add(mesh);
                break;
            }
            damageMaterials.Clear();
        }
        void FinishLighting(){
            if(relight.Count==0){deferredLighting=0;return;}
            // Avoid adding another large native operation to a busy impact frame.
            // Bound starvation under sustained damage.
            if(lastFoldFrame==Time.frameCount&&deferredLighting++<3)return;
            deferredLighting=0;
            long start=Timer.GetTimestamp();
            do{
                var mesh=relight[0];
                relight.RemoveAt(0);
                if(mesh)mesh.RecalculateTangents();
            }while(relight.Count>0&&Timer.GetTimestamp()-start<Timer.Frequency/700);
        }
        Material Alloy(){
            if(!tornAlloy){
                var t=Shader.Find("Universal Render Pipeline/Lit");
                if(!t)return null;
                tornAlloy=new Material(t){name="AH16N • torn alloy"};
                tornAlloy.SetColor("_BaseColor",new Color(.157f,.147f,.125f,1));
                tornAlloy.SetFloat("_Metallic",.61f);tornAlloy.SetFloat("_Smoothness",.38f);
                tornAlloy.SetFloat("_Cull",0);
            }
            return tornAlloy;
        }
        void Crumple(Panel piece){
            string id=piece.key;
            bool bow=id=="BowL"||id=="BowR";
            bool post=id=="PostL"||id=="PostR";
            bool cover=id=="CoverL"||id=="CoverR";
            bool pad=id=="Keel";
            bool tailplane=id.StartsWith("Tailplane",StringComparison.Ordinal);
            bool sheet=pad||cover||bow||post||id=="Cowl"||id=="Heel"||tailplane;
            bool tube=id=="Boom"||id=="Saddle"||id=="Fin";
            // The instrument support and seats survive attached to a relatively stiff cage.
            if(!sheet&&!tube&&id!="Nose"&&id!="Cabin"&&id!="Engine")return;
            V point=piece.hit,axis=piece.direction;
            float speed=piece.energy;
            if(speed<4.8f||axis.sqrMagnitude<.6f){
                if(!piece.detached&&!sheet&&!tube)return;
                float s=piece.side;
                if(bow) {point=new V(.348f*s,.362f,1.836f);axis=new V(-.325f*s,-.066f,-1);}
                else if(cover){point=new V(.602f*s,-.148f,-.856f);axis=new V(-s,.15f,.18f);}
                else if(post){point=new V(.678f*s,-.14f,.834f);axis=new V(-s,.216f,.18f);}
                else if(id=="Boom"){point=new V(.103f,.569f,-3.476f);axis=new V(-.6f,-.8f,0);}
                else if(id=="Fin"){point=new V(.17f,1.05f,-5.021f);axis=V.left;}
                else if(id=="Saddle"){point=new V(.24f,.65f,-1.78f);axis=new V(-.7f,-.42f,0);}
                else if(tailplane){
                    point=new V(.164f+(id=="Tailplane1"?-.62f:.62f),1.67f,-5.23f);axis=V.down;
                }
                else if(pad){point=new V(0,-.733f,.12f);axis=V.up;}
                else {point=piece.reference.MultiplyPoint3x4(V.zero);axis=new V(.34f*s,-.7f,-.21f);}
                axis.Normalize();speed=14;
            }
            float t=Mathf.Clamp01((speed-4.4f)/20f);
            // Rebuild each stage from the same authored positions. A burst
            // crossing several health thresholds at once gives the same fold
            // as separate hits, and the final release can still tear the skin.
            float progress=piece.stage*.25f;
            float amount=piece.detached?.14f+.85f*t:progress*(.18f+.48f*t);
            bool bendTip=tailplane&&!piece.detached;
            bool smooth=!piece.detached&&(id=="Cowl"||id=="Heel");
            float radius=pad?.83f:post?.484f:sheet?.572f:tube?.645f:.736f;
            float depth=pad?.169f:post?.127f:bow?.187f:cover?.186f:tube?.138f:sheet?.139f:id=="Nose"?.093f:.069f;
            float bias=piece.side*(.32f+point.y*.9f)+point.z;
            var r=V.Cross(axis,new V(.47f,.78f,.697f)).normalized;
            if(r.sqrMagnitude<.1f)r=V.forward;
            var q=V.Cross(axis,r).normalized;
            for(int i=0;i<piece.skins.Length;i++){
                var skin=piece.skins[i];
                if(skin&&skin.name.StartsWith("LB_",StringComparison.Ordinal))Dent(skin,false,i);
            }
            if(piece.pane)Dent(piece.pane,true,piece.skins.Length);
            if(piece.detached)piece.undamaged=null;

            void Dent(MeshRenderer skin,bool window,int slot){
                var f=skin.GetComponent<MeshFilter>();
                if(!f||!f.sharedMesh||!f.sharedMesh.isReadable)return;
                var matrix=piece.reference*piece.part.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                var back=matrix.inverse;
                var original=piece.undamaged?[slot];
                var source=original?original:f.sharedMesh;
                int count=source.vertexCount;
                DentBuffer.Size(count);
                var pts=DentBuffer.points;
                source.GetVertices(pts);
                var field=DentBuffer.load;
                var mask=DentBuffer.strain;
                var output=DentBuffer.output;
                int lanes=Math.Min(DentBuffer.lanes,Math.Max(1,count/3800));
                float sideOffset=piece.side;
                float inv=1f/(radius*radius);
                // Workers only see numeric snapshots. Every vertex has one writer.
                // The main thread joins before editing any Unity object or reusing scratch.
                void FoldRange(int lane){
                  int start=count*lane/lanes,end=count*(lane+1)/lanes;
                  float peak=-1;
                  for(int j=start;j<end;j++){
                    V v=matrix.MultiplyPoint3x4(pts[j]);
                    // The thin stabilizers share a rigid centre fitting.
                    // A spanwise bend avoids folding their long, narrow
                    // trailing-edge triangles back across one another.
                    if(bendTip){
                        float arm=Mathf.Max(0,Mathf.Abs(v.x-.164f)-.08f);
                        float bend=amount*arm*arm;
                        output[j]=pts[j]+back.MultiplyVector(axis*(depth*bend));
                        field[j]=mask[j]=bend;
                        if(bend>peak)peak=bend;
                        continue;
                    }
                    V d=v-point;
                    float u=V.Dot(d,r),w=V.Dot(d,q),a=V.Dot(d,axis);
                    float d2=(u*u+w*w+.62f*a*a)*inv;
                    if(d2>=1f){output[j]=pts[j];field[j]=mask[j]=0;continue;}
                    float m=1f-d2;
                    m=m*m*(3-2*m);
                    if(smooth){
                        float sag=amount*m;
                        output[j]=pts[j]+back.MultiplyVector(axis*(depth*.82f*sag));
                        field[j]=mask[j]=sag;
                        if(sag>peak)peak=sag;
                        continue;
                    }
                    float sharp=u+.277f*w+.021f*Mathf.Sin(11.8f*w+bias);
                    float buckle=Mathf.Sin(24.7f*sharp+bias+.72f*Mathf.Sin(13*w));
                    float shred=Mathf.Sin(73.6f*sharp+1.3f*Mathf.Sin(35.5f*w)+2f*bias);
                    float f0=amount*m;
                    V displacement=axis*(f0*depth*(.76f+.275f*buckle+.105f*shred));
                    displacement+=q*(f0*depth*.168f*Mathf.Sin(8.6f*w+2.3f*bias));
                    displacement+=r*(f0*depth*(.064f*shred-.219f*u/radius));
                    if(post)displacement.x+=sideOffset*f0*.108f*buckle;
                    if(pad)displacement.y+=f0*.048f*(1-.5f*Mathf.Cos(12.8f*v.z));
                    output[j]=pts[j]+back.MultiplyVector(displacement);
                    field[j]=f0;
                    mask[j]=f0*(.63f+.341f*buckle+.205f*shred);
                    if(mask[j]>peak)peak=mask[j];
                  }
                  DentBuffer.peaks[lane]=peak;
                }
                if(lanes==1)FoldRange(0);else Parallel.For(0,lanes,FoldRange);
                float strongest=-1;
                for(int j=0;j<lanes;j++)strongest=Math.Max(strongest,DentBuffer.peaks[j]);
                // Do not clone, upload or regenerate an entirely untouched skin.
                if(strongest<0)return;
                var old=DentBuffer.before;
                source.GetNormals(old);
                var mesh=original?f.sharedMesh:f.mesh;
                if(!original){
                    fractures.Add(mesh);
                    if(!piece.detached){
                        if(piece.undamaged==null)piece.undamaged=new Mesh[piece.skins.Length+1];
                        piece.undamaged[slot]=source;
                    }
                }
                mesh.SetVertices(output,0,count);
                // No extra material passes or changing topology on live parts.
                // Only separated wreckage exposes fresh alloy or holes.
                bool tear=piece.detached&&(window||cover||pad||tube||bow||id=="Cowl");
                var metal=DentBuffer.alloy;
                metal.Clear();
                int slots=mesh.subMeshCount;
                // Fuzz is in [0,1). No triangle below these conservative bounds
                // can exceed .7 - .239 (alloy) or .15 (torn glass).
                float floor=window?.149f:.460f;
                if(piece.detached&&strongest>=floor&&(!window||tear))for(int m=0;m<slots;m++){
                    var faces=DentBuffer.indices;
                    mesh.GetTriangles(faces,m);
                    int retained=0;
                    for(int j=0;j<faces.Count;j+=3){
                        int a=faces[j],b=faces[j+1],c=faces[j+2];
                        float stress=(mask[a]+mask[b]+mask[c])/3;
                        if(stress>=floor){
                            float local=(field[a]+field[b]+field[c])/3;
                            float fuzz=Hash(j+33.17f*bias);
                            if(tear&&((window&&local>.16f&&stress>.15f+fuzz*.085f)||
                                (!window&&local>.5f&&stress>.635f+.079f*fuzz)))continue;
                            if(!window&&stress>.364f&&stress+.239f*fuzz>.7f&&fuzz>.577f&&Alloy()){
                                metal.Add(a);metal.Add(b);metal.Add(c);continue;
                            }
                        }
                        if(retained!=j){faces[retained]=a;faces[retained+1]=b;faces[retained+2]=c;}
                        retained+=3;
                    }
                    if(retained!=faces.Count)mesh.SetTriangles(faces,0,retained,m,false);
                }
                if(metal.Count>0){
                    var materials=skin.sharedMaterials;
                    Array.Resize(ref materials,slots+1);
                    materials[slots]=tornAlloy;
                    mesh.subMeshCount=slots+1;
                    mesh.SetTriangles(metal,slots,false);
                    skin.sharedMaterials=materials;
                }
                mesh.RecalculateBounds();mesh.RecalculateNormals();
                var now=DentBuffer.after;
                mesh.GetNormals(now);
                if(now.Count==old.Count&&now.Count==count){
                    void BlendRange(int lane){
                        int start=count*lane/lanes,end=count*(lane+1)/lanes;
                        for(int i=start;i<end;i++){
                            output[i]=field[i]==0?old[i].normalized:V.Lerp(old[i],now[i],Mathf.Min(1,field[i]*2)).normalized;
                        }
                    }
                    if(lanes==1)BlendRange(0);else Parallel.For(0,lanes,BlendRange);
                    mesh.SetNormals(output,0,count);
                }
                if(!relight.Contains(mesh))QueueRelight(skin,mesh);
            }
        }
    }
}
