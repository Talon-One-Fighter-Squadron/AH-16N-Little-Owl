using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N {
    internal static class BenchCradle {
        const string Label="LB_BenchCradle";
        static Mesh bridge;

        static Hardpoint Station(Aircraft a,int slot){
            if(!a)return null;
            var wm=a.weaponManager?a.weaponManager:a.GetComponentInChildren<WeaponManager>(true);
            if(!wm||wm.hardpointSets==null||slot>=wm.hardpointSets.Length)return null;
            var list=wm.hardpointSets[slot]?.hardpoints;
            return list!=null&&list.Count>0?list[0]:null;
        }
        internal static void Fit(Aircraft a,int slot){
            if(slot!=2&&slot!=3)return;
            var hp=Station(a,slot);
            var cabin=Station(a,6);
            if(hp==null||cabin==null||!cabin.mount.WeaponMount||cabin.mount.WeaponMount.jsonKey!=Transport.Id)return;
            string side=slot==2?"L":"R";
            if(!hp.mount.WeaponMount||hp.mount.WeaponMount.jsonKey!="LB_GAU19_"+side)return;
            var root=hp.GetSpawnedPrefab();
            if(!root||root.transform.Find(Label))return;
            var gun=root.GetComponentInChildren<Gun>(true);
            var skin=gun?gun.transform.Find("recoil/LB_Gau19"+side):null;
            var source=skin?skin.GetComponent<MeshRenderer>():null;
            if(!source||!source.sharedMaterial)return;
            if(!bridge)bridge=Build();
            // Keep the rails on the fixed side of the recoil slide. The gun
            // owns the instance, including when its carrier breaks away.
            var go=new GameObject(Label){layer=skin.gameObject.layer};
            go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=bridge;
            var draw=go.AddComponent<MeshRenderer>();
            draw.sharedMaterial=source.sharedMaterial; // Parker finish on both housings
            draw.allowOcclusionWhenDynamic=false;
        }
        internal static void Remove(Aircraft a,int slot){
            if(slot!=2&&slot!=3)return;
            var root=Station(a,slot)?.GetSpawnedPrefab();
            var part=root?root.transform.Find(Label):null;
            if(!part)return;
            part.gameObject.SetActive(false);
            part.name=Label+"_retired";
            Object.Destroy(part.gameObject);
        }

        // Millimetres relative to the inboard socket. The bench crossbars
        // are at z=-470 and +388. The gun's top plate begins at y=-3.
        static Mesh Build(){
            var pos=new List<V>();
            var uv=new List<Vector2>();
            var tris=new List<int>();
            // Split the faces for crisp edges and continuous material scale.
            void Face(params V[] face){
                int first=pos.Count;
                V u=(face[1]-face[0]).normalized;
                V v=V.Cross(V.Cross(u,face[2]-face[0]),u).normalized;
                for(int i=0;i<face.Length;i++){
                    V p=face[i]*.001f;
                    pos.Add(p);
                    uv.Add(new Vector2(V.Dot(p,u),V.Dot(p,v))*2f);
                    if(i<2)continue;
                    tris.Add(first);tris.Add(first+i-1);tris.Add(first+i);
                }
            }
            void Extrude(V[] rim,V span){
                int count=rim.Length;
                var back=new V[count];
                var front=new V[count];
                for(int i=0;i<count;i++){
                    int j=(i+1)%count;
                    back[count-1-i]=rim[i];
                    front[i]=rim[i]+span;
                    Face(rim[i],rim[j],rim[j]+span,rim[i]+span);
                }
                Face(back);Face(front);
            }
            // Chamfer the corners of the two rails and their clamping plates.
            void Bar(V center,float width,float height,float length,float bevel){
                float x=width*.5f,y=height*.5f;
                V P(float a,float b)=>center+new V(a,b,-length*.5f);
                Extrude(new[]{P(-x+bevel,-y),P(x-bevel,-y),P(x,-y+bevel),P(x,y-bevel),
                    P(x-bevel,y),P(-x+bevel,y),P(-x,y-bevel),P(-x,-y+bevel)},V.forward*length);
            }
            void Bolt(float x,float y,float z){
                var rim=new V[6];
                for(int i=0;i<6;i++){
                    float t=i*Mathf.PI/3;
                    rim[i]=new V(x+7*Mathf.Cos(t),y,z-7*Mathf.Sin(t));
                }
                Extrude(rim,V.up*6);
            }
            Bar(new V(0,1,2),154,13,288,3);
            foreach(float z in new[]{-470f,388f})Bar(new V(0,42,z),158,11,65,3);
            foreach(float x in new[]{-52f,52f}){
                Bar(new V(x,22,-41),32,34,834,4);
                foreach(float z in new[]{-470f,388f})Bolt(x,47,z);
                foreach(float z in new[]{-119f,123f})Bolt(x,38,z);
            }
            var mesh=new Mesh{name="Owl bench bridge",hideFlags=HideFlags.HideAndDontSave};
            mesh.SetVertices(pos);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
