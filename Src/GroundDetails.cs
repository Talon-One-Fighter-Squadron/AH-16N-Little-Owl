using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Sentry {
        MeshRenderer footMark;Mesh footMesh;
        readonly V[] corners=new V[16];
        readonly Color32[] tints=new Color32[16];
        bool fixedMark;
        void MakeFooting(){
            var anchor=transform.Find("LB_Footing");if(!anchor)return;
            footMark=anchor.GetComponent<MeshRenderer>();
            var uv=new Vector2[16];var idx=new int[24];
            for(int j=0;j<4;j++){
                int k=j*4,t=j*6;
                uv[k]=Vector2.zero;uv[k+1]=Vector2.right;uv[k+2]=Vector2.one;uv[k+3]=Vector2.up;
                idx[t]=idx[t+3]=k;idx[t+1]=idx[t+5]=k+2;idx[t+2]=k+1;idx[t+4]=k+3;
            }
            footMesh=new Mesh{name="Foot contact"};footMesh.MarkDynamic();
            footMesh.vertices=corners;footMesh.colors32=tints;footMesh.uv=uv;footMesh.triangles=idx;
            anchor.gameObject.AddComponent<MeshFilter>().sharedMesh=footMesh;
            footMark.enabled=true;
        }
        void Footing(V p,Q angle,float kneel,float walk,int index){
            if(!footMesh)MakeFooting();
            if(!footMesh||!footMark)return;
            if(fixedMark&&!moving&&kneel>.999f)return;
            fixedMark=!moving&&kneel>.999f;
            float k=(index&1)==1?-1:1;
            float scale=Rider.Size(index);
            void Patch(int part,V at,float width,float depth,float alpha){
                byte opacity=(byte)(255*Clamp01(alpha));
                // The body patch is built first. Collapse invisible contacts
                // inside its bounds so a previous step cannot leave a mark.
                if(part!=0&&opacity==0){
                    for(int i=0;i<4;i++){
                        corners[part*4+i]=corners[0];
                        tints[part*4+i]=default;
                    }
                    return;
                }
                V g=p+angle*at*scale;
                if(!Transport.Support(g+V.up*.69f,1.38f,out var pt,out V n)){opacity=0;pt=g;n=V.up;}
                V f=V.ProjectOnPlane(angle*V.forward,n).normalized;
                V r=V.Cross(n,f);
                for(int i=0;i<4;i++){
                    var pos=pt+n*.016f+r*((i==0||i==3?-1:1)*width*scale)+f*((i<2?-1:1)*depth*scale);
                    corners[part*4+i]=transform.InverseTransformPoint(pos);
                    tints[part*4+i]=new Color32(0,0,0,opacity);
                }
            }
            Patch(0,new V(0,0,.046f),.69f,.813f,.197f-.063f*walk);
            Patch(1,new V(k*.184f,0,.099f),.218f,.288f,.521f*kneel);
            // The pressure point follows each boot, including while pivoting.
            for(int i=0;i<2;i++){
                V foot=Q.Inverse(angle)*(person.Sole(i==0?9:15)-p)/scale;
                float contact=1-SmoothStep(0,1,(foot.y-.058f)/.155f);
                if(kneel>.5f&&((i==0)==(k<0)))foot=V.Lerp(foot,new V(k*.219f,0,-.202f),kneel);
                Patch(i+2,foot,.199f,.315f,.605f*contact);
            }
            footMesh.vertices=corners;footMesh.colors32=tints;footMesh.RecalculateBounds();
        }
        void OnDestroy(){if(footMesh)Destroy(footMesh);}
    }
    internal sealed class Sling : MonoBehaviour {
        Mesh mesh;
        const int steps=16;
        readonly V[] pos=new V[4*(steps+1)];
        internal void Create(Transform parent,Material fabric){
            transform.SetParent(parent,false);
            gameObject.layer=parent.gameObject.layer;
            mesh=new Mesh{name="Flex webbing"};
            mesh.MarkDynamic();
            var uv=new Vector2[pos.Length];
            var faces=new int[steps*24];
            for(int i=0;i<=steps;i++){
                for(int side=0;side<4;side++){
                    int j=i*4+side,t=j*6;
                    uv[j]=new Vector2((side==0||side==3)?.12f:.22f,i*.093f);
                    if(i==steps)continue;
                    int k=i*4+((side+1)%4);
                    faces[t]=faces[t+3]=j;faces[t+1]=k;faces[t+2]=faces[t+4]=k+4;faces[t+5]=j+4;
                }
            }
            mesh.vertices=pos;mesh.uv=uv;mesh.triangles=faces;
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=fabric;
        }
        internal void Hang(V first,V shoulder,V vest, V last,int side){
            if(!mesh)return;
            V right=V.forward;
            for(int i=0;i<=steps;i++){
                float a=(float)i/steps,b=1-a;
                V c=first*(b*b*b)+shoulder*(3*b*b*a)+vest*(3*b*a*a)+last*(a*a*a);
                V forward=((shoulder-first)*b*b+(vest-shoulder)*(2*b*a)+(last-vest)*a*a).normalized;
                right=V.ProjectOnPlane(right,forward).normalized;
                if(right.sqrMagnitude<.55f)right=V.Cross(forward,V.up).normalized;
                V up=V.Cross(forward,right)*.0022f;
                V span=right*.018f;
                int j=i*4;
                pos[j]=c+span+up;pos[j+1]=c-span+up;
                pos[j+2]=c-span-up;pos[j+3]=c+span-up;
            }
            mesh.vertices=pos;mesh.RecalculateBounds();mesh.RecalculateNormals();
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
    internal sealed partial class Rider {
        Sling web;
        internal void Strap(){
            if(!HasTube||!seal)return;
            if(!web){
                web=new GameObject("Tube sling").AddComponent<Sling>();
                web.Create(Root,seal.GetComponent<MeshRenderer>().sharedMaterial);
            }
            int s=Side(lastPose.idx);
            V shoulder=poseP[s>0?10:4];
            bool aa=AntiAir(lastPose.idx);
            V upper=tube.localPosition+tube.localRotation*(aa?new V(-.033f*s,-.048f,.190f):new V(0,-.092f,.372f));
            V lower=tube.localPosition+tube.localRotation*(aa?new V(0,-.049f,-.546f):new V(0,-.092f,-.289f));
            V top=shoulder+poseR[1]*new V(s*.018f,.025f,-.062f);
            V bottom=poseP[1]+poseR[1]*new V(.119f*s,-.029f,-.137f);
            web.Hang(upper,top+(top-upper)*.56f,bottom+(bottom-lower)*.51f,lower,s);
        }
    }
}
