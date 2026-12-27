using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Sentry {
        MeshRenderer footMark;Mesh footMesh;
        // Mesh setters copy these buffers synchronously on Unity's main thread.
        // Each contact retains its own mesh for independent foot articulation.
        static readonly V[] corners=new V[16];
        static readonly Color32[] tints=new Color32[16];
        static readonly Vector2[] stampUV=new Vector2[16];
        static readonly int[] stampIndices=new int[24];
        static bool stampReady;
        bool fixedMark;
        void MakeFooting(){
            var anchor=transform.Find("LB_Footing");if(!anchor)return;
            footMark=anchor.GetComponent<MeshRenderer>();
            if(!stampReady)for(int j=0;j<4;j++){
                int k=j*4,t=j*6;
                stampUV[k]=Vector2.zero;stampUV[k+1]=Vector2.right;stampUV[k+2]=Vector2.one;stampUV[k+3]=Vector2.up;
                stampIndices[t]=stampIndices[t+3]=k;stampIndices[t+1]=stampIndices[t+5]=k+2;stampIndices[t+2]=k+1;stampIndices[t+4]=k+3;
            }
            stampReady=true;
            footMesh=new Mesh{name="Foot contact"};footMesh.MarkDynamic();
            footMesh.vertices=corners;footMesh.uv=stampUV;footMesh.triangles=stampIndices;
            stampFilter=anchor.gameObject.AddComponent<MeshFilter>();stampFilter.sharedMesh=footMesh;
            footMark.enabled=true;
        }
        void Footing(V p,Q angle,float kneel,float walk,int index){
            if(!footMesh)MakeFooting();
            if(!footMesh||!footMark)return;
            if(fixedMark&&!moving&&kneel>.999f)return;
            batch?.Remove(this);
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
            GroupContact();
        }
        void OnDestroy(){batch?.Remove(this);if(footMesh)Destroy(footMesh);}
    }
}
