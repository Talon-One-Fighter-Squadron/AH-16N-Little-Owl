using UnityEngine;
using System;
using System.Collections.Generic;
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
                if(!this||!p.part||p.crumpled||p.detached||speed<4.8f)return;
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
            piece.crumpled=true;
            string id=piece.key;
            bool bow=id=="BowL"||id=="BowR";
            bool post=id=="PostL"||id=="PostR";
            bool cover=id=="CoverL"||id=="CoverR";
            bool pad=id=="Keel";
            bool sheet=pad||cover||bow||post||id=="Cowl"||id=="Heel"||id.StartsWith("Tailplane",StringComparison.Ordinal);
            bool tube=id=="Boom"||id=="Saddle"||id=="Fin";
            // The instrument support and seats survive attached to a relatively stiff cage.
            if(!sheet&&!tube&&id!="Nose"&&id!="Cabin"&&id!="Engine")return;
            V point=piece.hit,axis=piece.direction;
            float speed=piece.energy;
            if(speed<4.8f||axis.sqrMagnitude<.6f){
                if(!piece.detached&&!sheet)return;
                float s=piece.side;
                if(bow) {point=new V(.348f*s,.362f,1.836f);axis=new V(-.325f*s,-.066f,-1);}
                else if(cover){point=new V(.602f*s,-.148f,-.856f);axis=new V(-s,.15f,.18f);}
                else if(post){point=new V(.678f*s,-.14f,.834f);axis=new V(-s,.216f,.18f);}
                else if(tube){point=new V(0,.568f,id=="Fin"?-4.727f:-2.568f);axis=new V(.411f,-.972f,0);}
                else if(pad){point=new V(0,-.733f,.12f);axis=V.up;}
                else {point=piece.reference.MultiplyPoint3x4(V.zero);axis=new V(.34f*s,-.7f,-.21f);}
                axis.Normalize();speed=piece.detached?14:9;
            }
            float t=Mathf.Clamp01((speed-4.4f)/20f);
            float amount=(piece.detached?.14f:.035f)+.85f*t;
            float radius=pad?.83f:post?.484f:sheet?.572f:tube?.645f:.736f;
            float depth=pad?.169f:post?.127f:bow?.187f:cover?.186f:tube?.138f:sheet?.139f:id=="Nose"?.093f:.069f;
            float bias=piece.side*(.32f+point.y*.9f)+point.z;
            var r=V.Cross(axis,new V(.47f,.78f,.697f)).normalized;
            if(r.sqrMagnitude<.1f)r=V.forward;
            var q=V.Cross(axis,r).normalized;
            foreach(var skin in piece.skins)if(skin&&skin.name.StartsWith("LB_",StringComparison.Ordinal))
                Dent(skin,false);
            if(piece.pane)Dent(piece.pane,true);

            void Dent(MeshRenderer skin,bool window){
                var f=skin.GetComponent<MeshFilter>();
                if(!f||!f.sharedMesh||!f.sharedMesh.isReadable)return;
                var matrix=piece.reference*piece.part.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                V o=matrix.MultiplyPoint3x4(V.zero);
                var back=matrix.inverse;
                // Only deform after damage. Never edit the shared asset of a second aircraft.
                var mesh=f.mesh;fractures.Add(mesh);
                var pts=mesh.vertices;
                var field=new float[pts.Length];
                var mask=new float[pts.Length];
                var old=mesh.normals;
                float inv=1f/(radius*radius);
                for(int j=0;j<pts.Length;j++){
                    V v=matrix.MultiplyPoint3x4(pts[j]);
                    V d=v-point;
                    float u=V.Dot(d,r),w=V.Dot(d,q),a=V.Dot(d,axis);
                    float d2=(u*u+w*w+.62f*a*a)*inv;
                    if(d2>=1f)continue;
                    float m=1f-d2;
                    m=m*m*(3-2*m);
                    float sharp=u+.277f*w+.021f*Mathf.Sin(11.8f*w+bias);
                    float buckle=Mathf.Sin(24.7f*sharp+bias+.72f*Mathf.Sin(13*w));
                    float shred=Mathf.Sin(73.6f*sharp+1.3f*Mathf.Sin(35.5f*w)+2f*bias);
                    float f0=amount*m;
                    V displacement=axis*(f0*depth*(.76f+.275f*buckle+.105f*shred));
                    displacement+=q*(f0*depth*.168f*Mathf.Sin(8.6f*w+2.3f*bias));
                    displacement+=r*(f0*depth*(.064f*shred-.219f*u/radius));
                    if(post)displacement.x+=piece.side*f0*.108f*buckle;
                    if(pad)displacement.y+=f0*.048f*(1-.5f*Mathf.Cos(12.8f*v.z));
                    pts[j]=back.MultiplyPoint3x4(v+displacement);
                    field[j]=f0;
                    mask[j]=f0*(.63f+.341f*buckle+.205f*shred);
                }
                mesh.vertices=pts;
                bool tear=piece.detached&&(window||cover||pad||tube||bow||id=="Cowl");
                var metal=new List<int>();
                int slots=mesh.subMeshCount;
                for(int m=0;m<slots;m++){
                    var faces=mesh.GetTriangles(m);
                    int retained=0;
                    for(int j=0;j<faces.Length;j+=3){
                        int a=faces[j],b=faces[j+1],c=faces[j+2];
                        float local=(field[a]+field[b]+field[c])/3;
                        float stress=(mask[a]+mask[b]+mask[c])/3;
                        float fuzz=Hash(j+33.17f*bias);
                        // A cracked pane retains scalloped edges along the seal. Folded sheet
                        // tears only at a hard crease. A few scraped faces reveal base alloy.
                        if(tear&&((window&&local>.16f&&stress>.15f+fuzz*.085f)||
                            (!window&&local>.5f&&stress>.635f+.079f*fuzz)))continue;
                        if(!window&&stress>.364f&&stress+.239f*fuzz>.7f&&fuzz>.577f&&Alloy()){
                            metal.Add(a);metal.Add(b);metal.Add(c);continue;
                        }
                        faces[retained++]=a;faces[retained++]=b;faces[retained++]=c;
                    }
                    if(retained!=faces.Length)mesh.SetTriangles(faces,0,retained,m,false);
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
                var now=mesh.normals;
                if(now.Length==old.Length){
                    for(int i=0;i<now.Length;i++)now[i]=V.Lerp(old[i],now[i],Mathf.Min(1,field[i]*2)).normalized;
                    mesh.normals=now;
                }
                mesh.RecalculateTangents();
            }
        }
    }
}
