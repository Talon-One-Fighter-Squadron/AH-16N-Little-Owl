using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;

namespace AH16N {
    // Exterior artwork from Blender. The loaded rounds occupy successive ranges
    // of a single mesh per LOD, in the same order as the numbered launch tubes.
    internal static class PodArt {
        // The ten openings, their LOD meshes and the game launch points
        // share one physical tube order from the Blender export.
        internal const int Capacity=10;
        internal const uint All=(1u<<Capacity)-1;
        static readonly Vector3[] centers=new Vector3[Capacity];
        static readonly Mesh[] shell=new Mesh[2],vanes=new Mesh[9];
        static readonly Set[] rounds=new Set[2];
        static Texture2D colour,mask;
        static Material paint;
        static bool failed;
        internal sealed class Set {
            readonly ushort[] idx,scratch;
            readonly SubMeshDescriptor whole;
            internal readonly Mesh full;
            public Set(BinaryReader read,string title,int copies=1,bool readable=false){
                int points=read.ReadInt32(),size=read.ReadInt32();
                if(points<3||points>65535/copies||size<3||size>320000/copies||size%3!=0)
                    throw new InvalidDataException("M261 render mesh");
                var pos=new Vector3[points*copies];var norm=new Vector3[points*copies];
                var uv=new Vector2[points*copies];idx=new ushort[size*copies];
                for(int i=0;i<points;i++){
                    pos[i]=new Vector3(read.ReadInt16(),read.ReadInt16(),read.ReadInt16())*.00005f;
                    norm[i]=new Vector3(read.ReadInt16(),read.ReadInt16(),read.ReadInt16()).normalized;
                    uv[i]=new Vector2(read.ReadUInt16()/65535f,read.ReadUInt16()/65535f);
                }
                for(int j=0;j<size;j++){
                    ushort index=read.ReadUInt16();
                    if(index>=points)throw new InvalidDataException("M261 triangle");
                    idx[j]=index;
                }
                if(copies>1)for(int copy=copies-1;copy>=0;copy--){
                    int a=copy*points;
                    for(int i=0;i<points;i++){
                        pos[a+i]=pos[i]+centers[copy];norm[a+i]=norm[i];uv[a+i]=uv[i];
                    }
                    for(int i=0;i<size;i++)idx[copy*size+i]=(ushort)(idx[i]+a);
                }
                full=new Mesh{name=title,hideFlags=HideFlags.HideAndDontSave};
                full.vertices=pos;full.normals=norm;full.uv=uv;
                full.SetTriangles(idx,0,true,0);
                if(copies==1){if(!readable)full.UploadMeshData(true);return;}
                whole=full.GetSubMesh(0);
                // Unity copies this staging array on the main thread. Share one
                // per LOD across all pods for uncommon non-contiguous loads.
                scratch=new ushort[idx.Length];
            }
            const MeshUpdateFlags UpdateFlags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            internal void Select(Mesh target,uint bits,int first,int count,bool wasSparse){
                int stride=idx.Length/Capacity;
                var span=whole;
                if(first>=0){
                    // Normal shots simply move the draw range. The prevalidated
                    // vertex range and bounds still enclose every visible tip.
                    if(wasSparse)target.SetIndexBufferData(idx,0,0,idx.Length,UpdateFlags);
                    span.indexStart=first*stride;
                    span.indexCount=count*stride;
                }else{
                    int n=0;
                    for(int i=0;i<Capacity;i++){
                        if((bits&(1u<<i))==0)continue;
                        Array.Copy(idx,i*stride,scratch,n,stride);
                        n+=stride;
                    }
                    target.SetIndexBufferData(scratch,0,0,n,UpdateFlags);
                    span.indexCount=n;
                }
                target.SetSubMesh(0,span,UpdateFlags);
            }
        }
        static Texture2D Atlas(BinaryReader read,bool linear){
            int n=read.ReadInt32();
            if(n<256||n>6500000)throw new InvalidDataException("M261 atlas length");
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){
                name=linear?"M261 metal, occlusion and gloss":"M261 olive and markings",
                hideFlags=HideFlags.HideAndDontSave
            };
            try{
                var data=read.ReadBytes(n);
                if(data.Length!=n||!ImageConversion.LoadImage(tex,data,true)||tex.width!=1024||tex.height!=1024)
                    throw new InvalidDataException("M261 atlas size");
                tex.wrapMode=TextureWrapMode.Clamp;
                tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=6;
                return tex;
            }catch{U.Destroy(tex);throw;}
        }
        internal static bool Ready(){
            if(paint&&shell[0]&&vanes[8])return true;
            if(failed)return false;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return false;
            Release();
            try{
                using(var src=typeof(PodArt).Assembly.GetManifestResourceStream("OwlHydra.bytes")){
                    if(src==null)throw new FileNotFoundException("OwlHydra.bytes");
                    using(var r=new BinaryReader(src)){
                        if(r.ReadUInt32()!=0x30314D4F)throw new InvalidDataException("Ten-tube pod art revision");
                        colour=Atlas(r,false);mask=Atlas(r,true);
                        paint=new Material(shader){name="AH16N M261",hideFlags=HideFlags.HideAndDontSave};
                        paint.SetTexture("_BaseMap",colour);paint.SetColor("_BaseColor",Color.white);
                        paint.SetTexture("_MetallicGlossMap",mask);paint.EnableKeyword("_METALLICSPECGLOSSMAP");
                        paint.SetFloat("_Metallic",1f);paint.SetFloat("_Smoothness",1f);
                        paint.SetTexture("_OcclusionMap",mask);paint.SetFloat("_OcclusionStrength",.75f);
                        paint.EnableKeyword("_OCCLUSIONMAP");
                        for(int i=0;i<Capacity;i++)centers[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                        for(int i=0;i<2;i++)shell[i]=new Set(r,i==0?"M261 housing":"M261 silhouette").full;
                        for(int i=0;i<2;i++)rounds[i]=new Set(r,"M261 loaded",Capacity);
                        // Both surfaces have the same material. Assemble nine shared
                        // poses once so each launch clones just one mesh renderer.
                        var pieces=new CombineInstance[2];
                        pieces[0].mesh=new Set(r,"Hydra 70 body",readable:true).full;
                        try {
                            for(int i=0;i<vanes.Length;i++){
                                pieces[1].mesh=new Set(r,"Hydra 70 fins",readable:true).full;
                                try {
                                    var mesh=vanes[i]=new Mesh{name="Hydra 70 pose "+i,hideFlags=HideFlags.HideAndDontSave};
                                    mesh.CombineMeshes(pieces,true,false,false);
                                    if(mesh.vertexCount!=pieces[0].mesh.vertexCount+pieces[1].mesh.vertexCount||
                                       mesh.GetIndexCount(0)!=pieces[0].mesh.GetIndexCount(0)+pieces[1].mesh.GetIndexCount(0))
                                        throw new InvalidDataException("Hydra 70 pose mismatch");
                                    mesh.UploadMeshData(true);
                                }finally{U.Destroy(pieces[1].mesh);}
                            }
                        }finally{U.Destroy(pieces[0].mesh);}
                        if(src.Position!=src.Length)throw new InvalidDataException("M261 trailer");
                    }
                }
                return true;
            }catch(Exception e){
                Release();failed=true;
                LittleOwl.Log.LogWarning("M261 art unavailable. "+e.Message);
                return false;
            }
        }
        internal static Vector3 Tube(int index){
            if(!Ready()||(uint)index>=Capacity)return Vector3.zero;
            return centers[index];
        }
        static Transform Part(string label,Transform parent){
            var go=new GameObject(label){layer=parent?parent.gameObject.layer:14};
            go.transform.SetParent(parent,false);
            return go.transform;
        }
        static MeshRenderer Surface(Mesh shape,Transform parent){
            var part=Part(shape.name,parent);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=shape;
            var r=part.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=paint;r.receiveShadows=true;
            r.shadowCastingMode=ShadowCastingMode.On;
            r.allowOcclusionWhenDynamic=false;
            return r;
        }
        internal static Transform Create(Transform parent){
            if(!Ready())return null;
            var root=Part("M261",parent);
            var group=root.gameObject.AddComponent<LODGroup>();
            var load=root.gameObject.AddComponent<PodLoad>();
            var levels=new LOD[2];
            for(int i=0;i<2;i++){
                var skin=Surface(shell[i],root);
                var tips=Surface(load.Prepare(i,rounds[i].full),root);
                load.tips[i]=tips.gameObject;
                levels[i]=new LOD(i==0?.48f:.0025f,new Renderer[]{skin,tips});
            }
            group.SetLODs(levels);group.RecalculateBounds();
            levels[1].screenRelativeTransitionHeight=.04f*group.size/16.55114f;
            group.SetLODs(levels);
            return root;
        }
        internal static void Ammo(Transform root,int amount){
            Ammo(root,All & (All<<(Capacity-Mathf.Clamp(amount,0,Capacity))));
        }
        internal static void Ammo(Transform root,uint bits){
            if(!root||!paint)return;
            var load=root.GetComponent<PodLoad>();
            if(load)load.Change(bits&All,rounds);
        }
        internal static MeshFilter Projectile(Transform parent){
            if(!Ready())return null;
            var skin=Surface(vanes[0],parent);
            skin.gameObject.name="Hydra 70";
            return skin.GetComponent<MeshFilter>();
        }
        internal static void Wings(MeshFilter filter,int pose){
            if(filter&&paint)filter.sharedMesh=vanes[pose];
        }
        internal static void Release(){
            if(paint)U.Destroy(paint);
            if(colour)U.Destroy(colour);
            if(mask)U.Destroy(mask);
            for(int i=0;i<2;i++){
                if(shell[i])U.Destroy(shell[i]);
                if(rounds[i]!=null&&rounds[i].full)U.Destroy(rounds[i].full);
                rounds[i]=null;shell[i]=null;
            }
            for(int i=0;i<9;i++){if(vanes[i])U.Destroy(vanes[i]);vanes[i]=null;}
            paint=null;colour=mask=null;failed=false;
        }
    }
    // Prepare both draw ranges at mount time. Keep the same MeshFilter and
    // renderer throughout launch and rearm, including per-camera transitions.
    internal sealed class PodLoad : MonoBehaviour {
        uint seen=PodArt.All;
        readonly Mesh[] local=new Mesh[2];
        internal readonly GameObject[] tips=new GameObject[2];
        bool sparse;
        internal Mesh Prepare(int level,Mesh prototype){
            var mesh=local[level]=U.Instantiate(prototype);
            mesh.name="M261 loaded";
            return mesh;
        }
        internal void Change(uint bits,PodArt.Set[] source){
            if(bits==seen)return;
            if(bits!=0){
                int first=0,count=0;
                uint remaining=bits;
                while((remaining&1)==0){first++;remaining>>=1;}
                while((remaining&1)!=0){count++;remaining>>=1;}
                if(remaining!=0)first=-1;
                for(int i=0;i<2;i++)source[i].Select(local[i],bits,first,count,sparse);
                sparse=first<0;
            }
            if(bits==0||seen==0)
                for(int i=0;i<2;i++)tips[i].SetActive(bits!=0);
            seen=bits;
        }
        void OnDestroy(){
            for(int i=0;i<2;i++)if(local[i])U.Destroy(local[i]);
        }
    }
}
