using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;

namespace AH16N {
    // Original Blender meshes exported by Model/rescue_art.py. The .nobp is
    // unchanged. All baskets reuse the same meshes, paint atlas and material.
    internal static class BasketArt {
        const string Resource="OwlRescue.bytes";
        static readonly string[] Titles={"Rescue basket","Rescue davit"};
        static readonly Mesh[,] geometry=new Mesh[2,2];
        static Material finish;
        static Texture2D colour,finishMap,normalMap;
        static bool unavailable;
        internal static Transform Basket(Transform parent)=>Create(0,parent);
        internal static Transform Hoist(Transform parent)=>Create(1,parent);
        internal static bool Ready(){
            if(finish&&colour&&finishMap&&normalMap&&geometry[0,0]&&geometry[0,1]&&geometry[1,0]&&geometry[1,1])return true;
            if(unavailable)return false;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return false;
            Release();
            try{
                using(var source=typeof(BasketArt).Assembly.GetManifestResourceStream(Resource)){
                    if(source==null)throw new FileNotFoundException(Resource);
                    using(var read=new BinaryReader(source)){
                        if(read.ReadUInt32()!=0x3252574F||read.ReadByte()!=16||read.ReadByte()!=2)
                            throw new InvalidDataException("Unexpected basket geometry revision");
                        Paint(read,shader);
                        for(int i=0;i<2;i++)ReadShape(read,i);
                        if(source.Position!=source.Length)throw new InvalidDataException("Trailing mesh data");
                    }
                }
                return true;
            }catch(Exception e){
                Release();
                unavailable=true;
                LittleOwl.Log.LogWarning("Rescue gear unavailable. "+e.Message);
                return false;
            }
        }
        // The rescue mesh carries its own painted and worn coating set.
        // Both LODs use identical UV islands and independent linear mask data.
        static Texture2D Atlas(BinaryReader reader,string name,bool linear){
            int size=reader.ReadInt32();
            if(size<32||size>6*1024*1024)throw new InvalidDataException("Rescue atlas size");
            byte[] data=reader.ReadBytes(size);
            if(data.Length!=size)throw new EndOfStreamException();
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){
                name=name,hideFlags=HideFlags.HideAndDontSave
            };
            try{
                if(!ImageConversion.LoadImage(texture,data,true)||texture.width!=1024||texture.height!=1024)
                    throw new InvalidDataException("Bad "+name);
                texture.wrapMode=TextureWrapMode.Clamp;
                texture.filterMode=FilterMode.Trilinear;
                texture.anisoLevel=6;
                return texture;
            }catch{
                U.Destroy(texture);
                throw;
            }
        }
        static void Paint(BinaryReader r,Shader shader){
            colour=Atlas(r,"Davit oxide and canvas",false);
            finishMap=Atlas(r,"Davit metal, occlusion and gloss",true);
            normalMap=Atlas(r,"Davit fabric and grain",true);
            finish=new Material(shader){name="AH16N maritime rescue kit",hideFlags=HideFlags.HideAndDontSave};
            finish.SetTexture("_BaseMap",colour);
            finish.SetColor("_BaseColor",Color.white);
            finish.SetTexture("_MetallicGlossMap",finishMap);
            finish.EnableKeyword("_METALLICSPECGLOSSMAP");
            finish.SetFloat("_Metallic",1f);finish.SetFloat("_Smoothness",1f);
            finish.SetTexture("_OcclusionMap",finishMap);
            finish.SetFloat("_OcclusionStrength",.62f);
            finish.EnableKeyword("_OCCLUSIONMAP");
            finish.SetTexture("_BumpMap",normalMap);
            finish.SetFloat("_BumpScale",.78f);
            finish.EnableKeyword("_NORMALMAP");
        }
        static void ReadShape(BinaryReader r,int kind){
            int count=r.ReadInt32();
            if(count<3||count>=65536)throw new InvalidDataException("Rescue vertex count");
            var p=new Vector3[count];var n=new Vector3[count];var uv=new Vector2[count];
            for(int i=0;i<count;i++){
                p[i]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())*.00005f;
                n[i]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16()).normalized;
                uv[i]=new Vector2(r.ReadUInt16()/65535f,r.ReadUInt16()/65535f);
            }
            var remap=new int[count];
            for(int lod=0;lod<2;lod++){
                int size=r.ReadInt32();
                if(size<3||size>300000||size%3!=0)throw new InvalidDataException("Rescue triangle count");
                int unique=0;
                var tri=new int[size];
                Array.Clear(remap,0,count);
                for(int i=0;i<size;i++){
                    int k=r.ReadUInt16();
                    if(k>=count)throw new InvalidDataException("Rescue vertex index");
                    if(remap[k]==0)remap[k]=++unique;
                    tri[i]=remap[k]-1;
                }
                var pos=new Vector3[unique];var norm=new Vector3[unique];var tex=new Vector2[unique];
                for(int i=0;i<count;i++){
                    int j=remap[i]-1;if(j<0)continue;
                    pos[j]=p[i];norm[j]=n[i];tex[j]=uv[i];
                }
                var m=geometry[kind,lod]=new Mesh{name=Titles[kind]+(lod==0?" detail":" outline"),hideFlags=HideFlags.HideAndDontSave};
                m.vertices=pos;m.normals=norm;m.uv=tex;
                m.SetTriangles(tri,0,true);m.RecalculateTangents();m.UploadMeshData(true);
            }
        }
        static Transform Create(int kind,Transform parent){
            if(!Ready())return null;
            var root=new GameObject(Titles[kind]){layer=14};
            root.transform.SetParent(parent,false);
            var group=root.AddComponent<LODGroup>();
            var levels=new LOD[2];
            for(int i=0;i<2;i++){
                var mesh=geometry[kind,i];
                var part=new GameObject(mesh.name){layer=root.layer};
                part.transform.SetParent(root.transform,false);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=finish;
                renderer.shadowCastingMode=ShadowCastingMode.On;
                renderer.receiveShadows=true;
                renderer.allowOcclusionWhenDynamic=false;
                levels[i]=new LOD(i==0?.235f:.0025f,new Renderer[]{renderer});
            }
            group.SetLODs(levels);
            group.RecalculateBounds();
            levels[1].screenRelativeTransitionHeight=.04f*group.size/16.55114f;
            group.SetLODs(levels);
            return root.transform;
        }
        // Called only on plugin shutdown. Changing or unloading a kit must
        // leave shared artwork alive for other aircraft in the mission.
        internal static void Release(){
            for(int i=0;i<2;i++)for(int j=0;j<2;j++){
                if(geometry[i,j])U.Destroy(geometry[i,j]);
                geometry[i,j]=null;
            }
            if(finish)U.Destroy(finish);
            if(colour)U.Destroy(colour);
            if(finishMap)U.Destroy(finishMap);
            if(normalMap)U.Destroy(normalMap);
            finish=null;colour=finishMap=normalMap=null;unavailable=false;
        }
    }
}
