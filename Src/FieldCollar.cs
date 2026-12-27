using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Rider {
        static Mesh fieldCollar;
        static void FitCollar(MeshRenderer cloth){
            if(cloth.name!="LB_NeckSeal_distant"||!cloth.TryGetComponent<MeshFilter>(out var part)
                ||!part.sharedMesh||part.sharedMesh.name!="LB_NeckSeal_far"||part.sharedMesh.vertexCount!=518)return;
            if(!fieldCollar){
                // Same tucked ends and raised rim as Model/gaiter.py. A thin
                // rolled edge is below a pixel by the time this LOD is used.
                const int sides=12;
                var rim=new[]{
                    new V(.071f,-.135f,.069f),new V(.094f,-.070f,.090f),
                    new V(.100f,-.034f,.096f),new V(.094f,-.010f,.091f),
                    new V(.087f,.052f,.084f),new V(.073f,.102f,.074f),new V(.062f,.134f,.053f)};
                var p=new V[sides*rim.Length];var uv=new Vector2[p.Length];
                var tri=new int[(rim.Length-1)*sides*6+6*(sides-2)];int cursor=0;
                for(int j=0;j<rim.Length;j++)for(int k=0;k<sides;k++){
                    int i=j*sides+k;float a=k*(2*PI/sides);var r=rim[j];
                    float fold=j==2||j==3?1f:0f;
                    p[i]=new V(r.x*Cos(a),r.y+(.002f+.004f*fold)*Sin(2*a+.51f+r.y*7),r.z*Sin(a)-.008f-.005f*fold);
                    uv[i]=new Vector2(p[i].x*4+.5f,p[i].y*4+.5f);
                    if(j+1==rim.Length)continue;
                    int n=j*sides+(k+1)%sides;
                    tri[cursor++]=i;tri[cursor++]=i+sides;tri[cursor++]=n+sides;
                    tri[cursor++]=n+sides;tri[cursor++]=n;tri[cursor++]=i;
                }
                int h=p.Length-sides;
                for(int i=1;i<sides-1;i++){
                    tri[cursor++]=0;tri[cursor++]=i;tri[cursor++]=i+1;
                    tri[cursor++]=h;tri[cursor++]=h+i+1;tri[cursor++]=h+i;
                }
                fieldCollar=new Mesh{name="Owl field collar",hideFlags=HideFlags.HideAndDontSave};
                fieldCollar.vertices=p;fieldCollar.uv=uv;fieldCollar.triangles=tri;
                fieldCollar.RecalculateNormals();fieldCollar.RecalculateTangents();fieldCollar.UploadMeshData(true);
            }
            part.sharedMesh=fieldCollar;
        }
    }
}
