using UnityEngine;
using U=UnityEngine.Object;

namespace AH16N {
    // Create once per shared squad. Keep UVs, tangent frames, winding, material and source
    // triangles together. Only the position and binding of each retained corner change.
    internal static class DistantCloth {
        // The model has independent corners along UV islands. Soften small
        // normal jumps on rounded surfaces only. Keep hard corners, the
        // normal map's tangent orientation, and every near-camera position.
        internal static void Soften(Mesh mesh,Texture2D weights){
            var p=mesh.vertices;var n=mesh.normals;var t=mesh.tangents;
            if(n.Length!=p.Length||t.Length!=p.Length)return;
            var index=new System.Collections.Generic.Dictionary<Vector3,int>(p.Length);
            var links=new int[p.Length];var src=(Vector3[])n.Clone();
            var skin=weights.GetPixelData<Color32>(0);
            for(int i=0;i<p.Length;i++){
                links[i]=index.TryGetValue(p[i],out int first)?first:-1;
                index[p[i]]=i;
            }
            int changes=0;
            for(int i=0;i<p.Length;i++){
                var acc=src[i];
                for(int k=index[p[i]];k>=0;k=links[k]){
                    if(k==i||!skin[i].Equals(skin[k]))continue;
                    float cosine=Vector3.Dot(src[i],src[k]);
                    if(cosine<.68f||cosine>.99999f)continue;
                    acc+=src[k]*Mathf.SmoothStep(0,.8f,(cosine-.68f)/.20f);
                }
                if(acc.Equals(src[i]))continue;
                Vector3 smooth=acc.normalized;
                Vector3 tangent=Vector3.ProjectOnPlane((Vector3)t[i],smooth).normalized;
                if(tangent.sqrMagnitude<.99f)continue;
                n[i]=smooth;t[i]=new Vector4(tangent.x,tangent.y,tangent.z,t[i].w);changes++;
            }
            if(changes>0){mesh.normals=n;mesh.tangents=t;}
            LittleOwl.Log.LogInfo("Squad uniform softened corners "+changes);
        }
        internal static Mesh Build(Mesh original,Texture2D weights,Bounds bounds,float density,out Texture2D distantWeights){
            distantWeights=null;
            var v=original.vertices;
            var rig=weights.GetPixelData<Color32>(0);
            var lo=v[0];var hi=v[0];
            for(int i=1;i<v.Length;i++){lo=Vector3.Min(lo,v[i]);hi=Vector3.Max(hi,v[i]);}
            float span=(hi-lo).magnitude;
            if(span<.6f||span>3.5f)return null;
            var cells=new System.Collections.Generic.Dictionary<int,int>(2048);
            var cell=new int[v.Length];
            var sums=new Vector3[v.Length];
            var count=new int[v.Length];
            for(int i=0;i<v.Length;i++){
                Color32 w=rig[i];int a=255-w.b-w.a;
                int bone=a>=w.b&&a>=w.a?w.r&15:w.b>=w.a?w.r>>4:w.g&15;
                var p=(v[i]-lo)*density;
                int key=(int)(p.x+.5f)|((int)(p.y+.5f)<<8)|((int)(p.z+.5f)<<16)|(bone<<24);
                if(!cells.TryGetValue(key,out int bin)){cells.Add(key,i);bin=i;}
                cell[i]=bin;sums[bin]+=v[i];count[bin]++;
            }
            // One centroid and one common joint transform prevent splits during animation.
            var nearest=new int[v.Length];
            for(int i=0;i<v.Length;i++){
                int b=cell[i];
                if(i==b){sums[b]/=count[b];nearest[b]=i;}
                else if((v[i]-sums[b]).sqrMagnitude<(v[nearest[b]]-sums[b]).sqrMagnitude)nearest[b]=i;
            }
            var t=original.triangles;int n=0;
            for(int i=0;i<t.Length;i+=3){
                int a=t[i],b=t[i+1],c=t[i+2];
                if(cell[a]==cell[b]||cell[a]==cell[c]||cell[b]==cell[c])continue;
                t[n++]=a;t[n++]=b;t[n++]=c;
            }
            if(n<1200||n>t.Length*.8f)return null;
            var result=U.Instantiate(original);
            try{
                distantWeights=new Texture2D(weights.width,weights.height,TextureFormat.RGBA32,false,true){
                    name="Owl passenger distant weights",filterMode=FilterMode.Point,
                    wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                var dst=distantWeights.GetPixelData<Color32>(0);
                for(int i=0;i<v.Length;i++){
                    int b=cell[i];v[i]=sums[b];dst[i]=rig[nearest[b]];
                }
                distantWeights.Apply(false,true);
                result.name=density>20?"Owl uniform field":"Owl uniform distance";
                result.vertices=v;
                result.SetTriangles(t,0,n,0,false);
                result.bounds=bounds;result.UploadMeshData(true);
                LittleOwl.Log.LogInfo("Squad distant uniform triangles "+n/3);
                return result;
            }catch{
                if(distantWeights)U.Destroy(distantWeights);
                distantWeights=null;U.Destroy(result);throw;
            }
        }
    }
}
