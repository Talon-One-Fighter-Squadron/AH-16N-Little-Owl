using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Blueprinter;
using Obj=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    const string mod="KestrelLittleOwl", key="AH16N_LittleOwl", title="AH-16N Little Owl", version="1.0.6";
    const string folder="Assets/Blueprinter/Mods/"+mod+"/", stock="Assets/Blueprinter/_donotship/";
    static string files;
    static T Put<T>(T item,string subfolder,string name,string ext="asset") where T:Obj {
        string p=folder+subfolder+"/"+name+"."+ext;
        item.name=name;
        var old=AssetDatabase.LoadAssetAtPath<T>(p);
        if(old){ EditorUtility.CopySerialized(item,old); EditorUtility.SetDirty(old);Obj.DestroyImmediate(item);return old; }
        AssetDatabase.CreateAsset(item,p);return item;
    }
    static T Ref<T>(string name,string type="MonoBehaviour",string ext="asset") where T:Obj {
        var path=stock+type+"/"+name+"_PLACEHOLDER."+ext;
        var item=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!item)throw new FileNotFoundException(path);
        return item;
    }
    static void Assert(bool ok,string why){if(!ok)throw new InvalidOperationException("Little Owl check failed • "+why);}
    static GameObject New(Transform parent,string name,int layer=14){
        var go=new GameObject(name);go.layer=layer;
        if(parent)go.transform.SetParent(parent,false);
        return go;
    }
    static Transform At(Transform parent,string name,V position,int layer=14){
        var tr=New(parent,name,layer).transform;tr.position=position;return tr;
    }
    static void Local(Transform tr,Transform parent,V v,Q rot=default){
        tr.SetParent(parent,false);tr.localPosition=v;tr.localRotation=rot==default?Q.identity:rot;tr.localScale=V.one;
    }
    static void SetWorld(Transform tr,Transform parent,V v,Q rot=default){
        tr.SetParent(parent,false);tr.SetPositionAndRotation(v,rot==default?Q.identity:rot);tr.localScale=V.one;
    }
    static void StartProject() {
        var args=Environment.GetCommandLineArgs();
        files=args[Array.IndexOf(args,"-lbRoot")+1];
        foreach(var sub in new[]{"Structure","Display","Finish","Geometry","Cargo","Aircraft","Fleet","Operations","Rotor"})
            Directory.CreateDirectory(folder+sub);
        Directory.CreateDirectory(files+"/Mods");
        foreach(var file in Directory.GetFiles(files+"/Src","*.shader")){
            string path=folder+"Finish/"+Path.GetFileName(file);
            if(!File.Exists(path)||File.GetLastWriteTimeUtc(file)>File.GetLastWriteTimeUtc(path))File.Copy(file,path,true);
        }
        AssetDatabase.Refresh();
    }
    class Art { public V pivot;public Mesh mesh,far; public Material[] mats,farMats; }
    static Dictionary<string,Art> parts=new Dictionary<string,Art>();
    static Dictionary<string,Material> mats=new Dictionary<string,Material>();
    static Dictionary<string,Texture2D> images=new Dictionary<string,Texture2D>();
    static Dictionary<string,Color> palette=new Dictionary<string,Color>();
    static string Str(BinaryReader r)=>System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
    static V Point(BinaryReader r)=>new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    static Shader lit,flat;
    static Texture2D Tex(string name){
        if(images.TryGetValue(name,out var old))return old;
        var path=folder+"Finish/"+name+".png";var source=files+"/Model/Maps/"+name+".png";
        if(!File.Exists(path)||File.GetLastWriteTimeUtc(source)>File.GetLastWriteTimeUtc(path)){
            File.Copy(source,path,true);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        }
        var im=(TextureImporter)AssetImporter.GetAtPath(path);
        bool paint=name=="Skin"||name=="Wear"||name=="Etch"||name=="OwlTemperate"||name=="OwlMesa";
        im.sRGBTexture=name!="Surface"&&name!="Microfinish"&&name!="Wear"&&name!="Etch"&&name!="Crazing";
        im.isReadable=false;
        im.textureType=(name=="Surface"||name=="Etch")?TextureImporterType.NormalMap:TextureImporterType.Default;
        im.npotScale=TextureImporterNPOTScale.None;
        im.textureCompression=name=="Dials"?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
        im.alphaIsTransparency=name=="Legend";
        im.maxTextureSize=paint&&name!="Wear"&&name!="Etch"?4096:2048;im.mipmapEnabled=true;
        im.anisoLevel=(paint||name=="Legend"||name=="Dials")?12:8;im.filterMode=FilterMode.Trilinear;
        im.mipmapFilter=TextureImporterMipFilter.BoxFilter;
        im.mipMapBias=name=="Dials"?-.38f:paint?.10f:0f;
        if(name=="Legend"||name=="Dials")im.ignoreMipmapLimit=true;
        im.wrapMode=(name=="Legend"||name=="Dials"||name=="Crazing"||paint)?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        if(AssetDatabase.WriteImportSettingsIfDirty(path))AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        return images[name]=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static void Transparent(Material m,int q=3000,bool premul=false) {
        m.SetFloat("_Surface",1);m.SetFloat("_Blend",premul?1:0);
        m.SetFloat("_SrcBlend",(float)(premul?BlendMode.One:BlendMode.SrcAlpha));
        m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha",1);m.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_Cull",0);m.SetFloat("_ZWrite",0);m.SetOverrideTag("RenderType","Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if(premul)m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue=q;m.SetShaderPassEnabled("ShadowCaster",false);m.SetShaderPassEnabled("DepthOnly",false);
    }
    static Material Paint(string id,Color rgb,float metal,float rough,float glow,float glass,int coating){
        var screen=new[]{"PFD","PowerPage","RadioLED","Tactical","HoverPage"}.Contains(id);
        bool scale=id=="DialPrint"||id=="DialHand";
        bool print=id=="Ink"||id=="DeckInk"||id=="Insignia"||scale;
        var paint=print?AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/Markings.shader"):glass>0?AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/Windscreen.shader"):screen?AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/Scope.shader"):lit;
        Assert(paint,"Missing material basis "+id);
        var m=new Material(paint);
        palette[id]=rgb;
        if(coating==3){
            m.SetTexture("_BaseMap",Tex("Skin"));rgb=Color.white;
            m.SetTexture("_MetallicGlossMap",Tex("Wear"));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");metal=1;rough=0;
            m.SetTexture("_BumpMap",Tex("Etch"));m.SetFloat("_BumpScale",.695f);
            m.EnableKeyword("_NORMALMAP");
        }else if(coating>0){
            m.SetTexture("_BaseMap",Tex(coating==2?"Webbing":"Coating"));
            m.SetTexture("_MetallicGlossMap",Tex("Microfinish"));
            // Metal factor is uniform per material. Use the detail map for the satin finish.
            m.SetTexture("_BumpMap",Tex("Surface"));m.SetFloat("_BumpScale",.43f);m.EnableKeyword("_NORMALMAP");
            rgb*=1.22f;rgb.a=1;
        }
        if(!print&&!screen&&glass<=0){
            m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",1-rough);
        }
        if(id=="FieldKit"){m.SetTexture("_BaseMap",Tex("FieldKit"));rgb=Color.white;}
        if(print){
            Assert(!ShaderUtil.ShaderHasError(paint),"Marking shader failed to compile");
            if(scale){
                if(id=="DialPrint"){m.SetTexture("_BaseMap",Tex("Dials"));rgb=Color.white;}
                m.SetFloat("_Plate",1);m.SetOverrideTag("RenderType","Opaque");m.renderQueue=2020;
            }else{
                m.SetTexture("_BaseMap",Tex("Legend"));rgb=Color.white;m.renderQueue=2976;
            }
            m.SetFloat("_Cabin",id=="Ink"||id=="Insignia"?0:1);
            if(id=="Insignia"){
                // Filled by the installed faction's sprite at selection time.
                m.SetTexture("_BaseMap",null);m.SetFloat("_Badge",1);rgb=Color.clear;
            }
        }
        if(glass>0){
            m.SetTexture("_Crazing",Tex("Crazing"));
            rgb=new Color(.24f,.342f,.36f,.104f);m.renderQueue=3004;
        }
        if(glow>0) {
            m.SetColor("_EmissionColor",rgb.linear*glow);
            m.EnableKeyword("_EMISSION");m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if(screen){rgb=new Color(.027f,.047f,.057f,1);}
        m.SetColor("_BaseColor",rgb);if(m.HasProperty("_Color"))m.SetColor("_Color",rgb);
        return Put(m,"Finish","AH16N_"+id,"mat");
    }
    static void Blur(){
        var stripe=new Texture2D(256,8,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
        for(int j=0;j<8;j++)for(int i=0;i<256;i++){
            float u=i/255f;float q=Mathf.Abs(u-.5f)*2;
            float a=(.14f+.64f*Mathf.Exp(-Mathf.Pow((q)/.086f,2)))*(1-Mathf.SmoothStep(0,1,q));
            stripe.SetPixel(i,j,new Color(.145f,.155f,.17f,a));
        }
        stripe.Apply();var m=new Material(flat);m.SetTexture("_BaseMap",Put(stripe,"Rotor","Exposure"));
        m.SetColor("_BaseColor",Color.white);Transparent(m,3010);mats["Sweep"]=Put(m,"Rotor","Blade exposure","mat");
        var strip=new Texture2D(32,4,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
        int cell=0;
        foreach(var e in palette){
            if(cell==32)break;
            for(int i=0;i<4;i++)strip.SetPixel(cell,i,e.Value);
            cell++;
        }
        strip.Apply();var paint=new Material(lit);paint.SetColor("_BaseColor",Color.white);
        paint.SetFloat("_Metallic",.48f);paint.SetFloat("_Smoothness",.52f);
        paint.SetTexture("_BaseMap",Put(strip,"Rotor","Rotor paint"));mats["Blade"]=Put(paint,"Rotor","Rotor lacquer","mat");
    }
    const float shoeExtension=.030f;
    // Only the static airframe shares a reduced set of indices between LODs.
    // Keep rigged, animated and collision meshes in their authored vertex order.
    static readonly HashSet<string> frameLevels=new HashSet<string>(
        "Keel BowL BowR Cabin PostL PostR CoverL CoverR Nose Cowl Mast Engine Boom Saddle Fin TailDrive Gimbal OpticalBall MissionRack Radome".Split(' '));
    // Keep the wear strips, saddles and rail hull rigid. Only the legs
    // between the fixed belly sockets and their saddles change length.
    static void FitRunner(string id,Art art,V[] verts,V[] normals){
        bool hull=id.StartsWith("Hull_Skid",StringComparison.Ordinal);
        bool leg=id=="StrutsL"||id=="StrutsR"||(hull&&!id.EndsWith("_0",StringComparison.Ordinal));
        if(!leg&&!hull&&id!="SkidL"&&id!="SkidR")return;
        if(leg){
            const float socket=-.526f;
            float scale=1+shoeExtension/(hull?.572f:.617f);
            for(int j=0;j<verts.Length;j++){
                float y=verts[j].y+art.pivot.y;
                verts[j].y+=shoeExtension+(y-socket)*(scale-1);
                normals[j].y/=scale;normals[j].Normalize();
            }
        }
        art.pivot-=V.up*shoeExtension;
    }
    static void ReadMeshes(){
        parts.Clear();mats.Clear();images.Clear();palette.Clear();
        lit=AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader");
        flat=AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        Assert(lit&&flat,"URP missing");
        using(var r=new BinaryReader(File.OpenRead(files+"/Baked/Aircraft.bin"))){
            Assert(r.ReadInt32()==6031,"Blender file version");
            int count=r.ReadInt32();
            for(int k=0;k<count;k++){
                var id=Str(r);var c=Point(r);var rgb=new Color(c.x,c.y,c.z,1);
                float metal=r.ReadSingle(),rough=r.ReadSingle(),glow=r.ReadSingle(),glass=r.ReadSingle();int finish=r.ReadInt32();
                if(id=="Studio")continue;
                mats[id]=Paint(id,rgb,metal,rough,glow,glass,finish);
            }
            Blur();
            mats["Insignia"]=Paint("Insignia",Color.white,0,.65f,0,0,0);
            count=r.ReadInt32();
            for(int k=0;k<count;k++){
                string id=Str(r);var art=new Art{pivot=Point(r)};
                int nv=r.ReadInt32();var verts=new V[nv];var normals=new V[nv];var uv=new Vector2[nv];
                for(int j=0;j<nv;j++){verts[j]=Point(r);normals[j]=Point(r);uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());}
                var original=id.StartsWith("Sky_")?id.Substring(4):id;
                FitRunner(original,art,verts,normals);
                bool rotor=original.StartsWith("Segment")||original=="TailRotor";
                bool separate=id.StartsWith("Sweep")||id=="TailSweep"||rotor||id.Contains("Light")||id.StartsWith("Cargo")||id.StartsWith("Hanger")||id=="Tactical"||id=="PFD"||id=="PowerPage"||id=="RadioLED"||id=="HoverPage"||id.StartsWith("Pointer")||id.StartsWith("Pedal")||id.StartsWith("Cyclic")||id.StartsWith("Collective");
                for(int d=0;d<2;d++) {
                    int ns=r.ReadInt32();
                    var triangles=new List<int[]>();var mm=new List<Material>();
                    for(int s=0;s<ns;s++){
                        string mat=Str(r);int nt=r.ReadInt32();int[] ids=new int[nt];
                        var ix=(palette.Keys.ToList().IndexOf(mat)+.5f)/32f;
                        for(int j=0;j<nt;j++){
                            ids[j]=r.ReadInt32();if(rotor)uv[ids[j]]=new Vector2(ix,.5f);
                        }
                        triangles.Add(ids);mm.Add(mats[mat]);
                    }
                    // Keep the cloth but omit subpixel stitches at distance.
                    if(id=="NeckSeal"&&d==1&&mm.Count==2&&mm[1]==mats["Nylon"]&&mm[0]==mats["Duck"]){
                        mm.RemoveAt(1);triangles.RemoveAt(1);
                    }
                    if(d==1&&(ns==0||separate||triangles.Sum(t=>t.Length)>art.mesh.triangles.Length*.84f))continue;
                    if(id=="Boom"){
                        if(d==0)BadgeSheet(art.pivot,ref verts,ref normals,ref uv);
                        triangles.Add(BadgeIndices(verts.Length-2*3*21));mm.Add(mats["Insignia"]);
                    }
                    if(rotor){triangles=new List<int[]>{triangles.SelectMany(t=>t).ToArray()};mm=new List<Material>{mats["Blade"]};}
                    var mesh=new Mesh();
                    if(d==1||frameLevels.Contains(id)){
                        var ids=triangles.SelectMany(t=>t).Distinct().ToArray(); int[] remap=new int[verts.Length];
                        if(d==0)Array.Sort(ids);
                        if(ids.Length>=65535)mesh.indexFormat=IndexFormat.UInt32;
                        for(int j=0;j<ids.Length;j++)remap[ids[j]]=j;
                        mesh.vertices=ids.Select(i=>verts[i]).ToArray();mesh.normals=ids.Select(i=>normals[i]).ToArray();mesh.uv=ids.Select(i=>uv[i]).ToArray();
                        foreach(var ar in triangles)for(int j=0;j<ar.Length;j++)ar[j]=remap[ar[j]];
                    }else{
                        if(verts.Length>=65535)mesh.indexFormat=IndexFormat.UInt32;
                        mesh.vertices=verts;mesh.normals=normals;mesh.uv=uv;
                    }
                    mesh.subMeshCount=mm.Count;
                    for(int s=0;s<mm.Count;s++)mesh.SetTriangles(triangles[s],s,false);
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                    mesh=Put(mesh,"Geometry","LB_"+id+(d==1?"_far":""));
                    if(d==0){art.mesh=mesh;art.mats=mm.ToArray();}else{art.far=mesh;art.farMats=mm.ToArray();}
                }
                parts[id]=art;
            }
            Debug.Log("LB_ART "+parts.Count+" groups from Blender");
        }
    }
    static MeshRenderer Draw(GameObject g,Mesh mesh,Material[] mm,bool clear=false){
        var mf=g.GetComponent<MeshFilter>();if(!mf)mf=g.AddComponent<MeshFilter>();
        var mr=g.GetComponent<MeshRenderer>();if(!mr)mr=g.AddComponent<MeshRenderer>();
        mf.sharedMesh=mesh;mr.sharedMaterials=mm;
        mr.receiveShadows=!clear;mr.shadowCastingMode=clear?ShadowCastingMode.Off:ShadowCastingMode.On;
        mr.allowOcclusionWhenDynamic=false;
        return mr;
    }
    // The standard aircraft screen-size cutoff. This is evaluated by Unity per
    // camera so magnified views still get the normal levels at long distance.
    const float longSpan=16.55114f, longCut=.04f;
    static void DistantView(){
        var regular=new List<Renderer>();
        var distant=new List<Renderer>();
        var individual=new HashSet<Renderer>();
        var tr=New(root,"Distant silhouette").transform;
        foreach(var lod in root.GetComponentsInChildren<LODGroup>(true)){
            if(!lod.name.StartsWith("LB_")||!lod.gameObject.activeInHierarchy)continue;
            var levels=lod.GetLODs();
            if(levels.Length!=2||levels[0].renderers.Length!=1)continue;
            var mr=levels[0].renderers[0];
            if(!mr||!mr.GetComponent<MeshFilter>())continue;
            string id=mr.GetComponent<MeshFilter>().sharedMesh.name.Substring(3);
            if(!parts.ContainsKey("Sky_"+id)&&id!="ShutterL"&&id!="ShutterR")continue;
            foreach(var l in levels)foreach(var r in l.renderers)individual.Add(r);
            levels[1].screenRelativeTransitionHeight=longCut*lod.size/longSpan;
            lod.SetLODs(levels);
        }
        foreach(var mr in root.GetComponentsInChildren<MeshRenderer>(true)){
            if(!mr.gameObject.activeInHierarchy||!mr.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
            string id=filter.sharedMesh.name;
            if(!id.StartsWith("LB_")||id.EndsWith("_far"))continue;
            id=id.Substring(3);
            if(id=="PilotPanel")continue;
            bool hasProxy=parts.TryGetValue("Sky_"+id,out var shape);
            if(!hasProxy&&!id.StartsWith("Pointer")&&!id.StartsWith("Annunciator_")&&
               !id.StartsWith("Pedal")&&!id.StartsWith("Cyclic")&&!id.StartsWith("Collective")&&
               !id.StartsWith("Shoe")&&!id.StartsWith("Shutter")&&
               id!="PFD"&&id!="HoverPage"&&id!="PowerPage"&&id!="Tactical"&&id!="RadioLED")continue;
            if(!individual.Contains(mr))regular.Add(mr);
            if(!hasProxy)continue;
            var proxy=New(mr.transform,"Distant "+id);
            var far=Draw(proxy,shape.mesh,shape.mats,id.StartsWith("Canopy"));
            distant.Add(far);
        }
        Assert(regular.Count>0&&distant.Count>0,"Distant aircraft renderers");
        var group=tr.gameObject.AddComponent<LODGroup>();
        group.SetLODs(new[]{new LOD(longCut,regular.ToArray()),new LOD(.00001f,distant.ToArray())});
        group.localReferencePoint=V.zero;group.size=longSpan;
        foreach(var pilot in ac.pilots){
            using(var so=new SerializedObject(pilot)){
                var skin=(SkinnedMeshRenderer)so.FindProperty("skinnedMeshRenderer").objectReferenceValue;
                var holder=skin.transform.parent.gameObject;
                var pilotLod=holder.AddComponent<LODGroup>();
                pilotLod.SetLODs(new[]{new LOD(longCut/longSpan,new Renderer[]{skin})});
                pilotLod.localReferencePoint=V.zero;pilotLod.size=1f;
            }
        }
        Debug.Log("LB_DISTANT "+regular.Count+" regular, "+distant.Count+" silhouettes");
    }
    static MeshRenderer ArtOn(Transform parent,string name,V? position=null,bool local=false) {
        var a=parts[name];var tr=New(parent,"LB_"+name).transform;
        if(local)tr.localPosition=position??V.zero;else tr.position=position??a.pivot;
        var mr=Draw(tr.gameObject,a.mesh,a.mats,name.StartsWith("Canopy")||name=="Tactical"||name=="PFD"||name=="PowerPage"||name=="RadioLED"||name=="HoverPage");
        if(a.far){
            var l=tr.gameObject.AddComponent<LODGroup>();var f=New(tr,"LB_"+name+"_distant");
            var far=Draw(f,a.far,a.farMats);
            // Use the projected size of the assembly, including the current camera zoom.
            bool gun=name.StartsWith("GauSpin")||name.StartsWith("Gau19")||name.StartsWith("Scout")||name.StartsWith("Cluster");
            float cut=name=="NeckSeal"?.025f:gun?.225f:.11f;
            l.SetLODs(new[]{new LOD(cut,new Renderer[]{mr}),new LOD(.00001f,new Renderer[]{far})});l.RecalculateBounds();
            if(gun||name.StartsWith("Hanger")||name.StartsWith("Tip")){
                var tiers=l.GetLODs();tiers[1].screenRelativeTransitionHeight=longCut*l.size/longSpan;l.SetLODs(tiers);
            }
        }else if(name.StartsWith("Hanger")||name.StartsWith("Tip")){
            var l=tr.gameObject.AddComponent<LODGroup>();
            var tiers=new[]{new LOD(longCut,new Renderer[]{mr})};
            l.SetLODs(tiers);l.RecalculateBounds();
            tiers[0].screenRelativeTransitionHeight=longCut*l.size/longSpan;
            l.SetLODs(tiers);
        }
        return mr;
    }
    public static void ArtTest(){StartProject();ReadMeshes();AssetDatabase.SaveAssets();Debug.Log("LB_ART_TEST_OK");}
}
