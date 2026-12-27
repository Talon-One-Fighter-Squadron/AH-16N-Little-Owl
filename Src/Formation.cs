using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;

namespace AH16N {
    // The same rider may stay visible as a casualty after its Sentry is gone.
    // Keep its slot for exactly the lifetime of the model.
    internal sealed class FormationLease : MonoBehaviour {
        internal Rider owner;
        void OnDestroy(){owner?.LeaveFormation();owner=null;}
    }
    internal sealed partial class Rider {
        static AssetBundle clothBundle;
        static Shader clothShader;
        static bool clothDisabled;
        static readonly int slotKey=Shader.PropertyToID("_OwlSlot");
        static readonly int poseKey=Shader.PropertyToID("_OwlPose");
        static readonly int tintKey=Shader.PropertyToID("_BaseColor");
        static readonly List<FormationPage> pages=new List<FormationPage>();
        FormationPage formation;
        int poseSlot;
        bool onGround;

        internal void EnableFormation(){
            onGround=true;
            if(formation!=null||clothDisabled||!native||pendingUniform!=null||!nearPalette||!middle||!coarse)return;
            try{
                if(!clothShader){
                    if(!SystemInfo.supportsInstancing||!SystemInfo.supportsComputeShaders||SystemInfo.graphicsShaderLevel<45){
                        clothDisabled=true;return;
                    }
                    using(var stream=typeof(Rider).Assembly.GetManifestResourceStream("OwlFormation.bundle"))
                    using(var reader=new System.IO.BinaryReader(stream))
                        clothBundle=AssetBundle.LoadFromMemory(reader.ReadBytes(checked((int)stream.Length)));
                    var asset=clothBundle?clothBundle.LoadAsset<Shader>("Assets/Formation.shader"):null;
                    if(!asset||!asset.isSupported)throw new InvalidOperationException("Formation shader unavailable");
                    clothShader=asset;
                    RenderPipelineManager.beginCameraRendering+=UploadPoses;
                }
                FormationPage page=null;
                foreach(var p in pages)if(p.Fits(this)){page=p;break;}
                if(page==null){
                    page=new FormationPage(this);
                    pages.Add(page);
                    LittleOwl.Log.LogInfo("Formation uniform buffer ready, page "+pages.Count);
                }
                var lease=Root.gameObject.AddComponent<FormationLease>();
                poseSlot=page.Allocate();
                formation=page;lease.owner=this;
                page.Put(poseSlot,joints);
                var block=new MaterialPropertyBlock();
                block.SetFloat(slotKey,poseSlot);
                page.Bind(uniform,0,block);
                page.Bind(middle,1,block);
                page.Bind(coarse,2,block);
            }catch(Exception ex){
                clothDisabled=true;
                if(formation!=null)RestoreCloth();
                LittleOwl.Log.LogWarning("Keeping individual uniforms: "+ex.Message);
            }
        }
        void RestoreCloth(){
            LeaveFormation();
            if(uniform)uniform.sharedMaterial=shader;
            if(middle)middle.sharedMaterial=shader;
            if(coarse)coarse.sharedMaterial=shader;
            Render();
        }
        internal void LeaveFormation(){
            var p=formation;
            if(p==null)return;
            formation=null;
            if(p.Release(poseSlot)&&pages.Remove(p))p.Dispose();
        }
        static void UploadPoses(ScriptableRenderContext context,UnityEngine.Camera camera){
            for(int i=0;i<pages.Count;i++)pages[i].Upload();
        }
        static void ReleaseFormation(){
            RenderPipelineManager.beginCameraRendering-=UploadPoses;
            foreach(var page in pages)page.Dispose();
            pages.Clear();
            if(clothBundle)clothBundle.Unload(true);
            clothBundle=null;clothShader=null;clothDisabled=false;
        }
        // One buffer for all three distance tiers. Unity retains camera-specific
        // LOD, shadows, occlusion and the original transforms. The only property
        // that varies between instances of a given material is the slot index.
        sealed class FormationPage : IDisposable {
            const int Size=384,Stride=16;
            readonly Matrix4x4[] poses=new Matrix4x4[Size*Stride];
            readonly Material[] materials=new Material[3];
            readonly Stack<int> free=new Stack<int>(Size);
            readonly Material source;
            ComputeBuffer buffer;
            int high;
            int first=Size,last=-1;
            internal FormationPage(Rider r){
                source=r.shader;
                try{
                    buffer=new ComputeBuffer(Size*Stride,64,ComputeBufferType.Structured);
                    for(int i=0;i<3;i++){
                        var m=materials[i]=new Material(clothShader){hideFlags=HideFlags.HideAndDontSave};
                        m.CopyPropertiesFromMaterial(source);
                        m.enableInstancing=true;
                        // Keep the opaque tiers contiguous even when many tiny
                        // accessories sort between the soldiers by distance.
                        m.renderQueue=(int)RenderQueue.Geometry+1+i;
                        foreach(int key in uniforms)m.SetTexture(key,r.props.GetTexture(key));
                        m.SetColor(tintKey,r.props.GetColor(tintKey));
                        m.SetTexture(binding,i==0?r.nearPalette:i==1?r.midPalette:r.farPalette);
                        m.SetBuffer(poseKey,buffer);
                    }
                }catch{Dispose();throw;}
            }
            internal bool Fits(Rider r){
                if(high>=Size&&free.Count==0||source!=r.shader)return false;
                foreach(int id in uniforms)if(materials[0].GetTexture(id)!=r.props.GetTexture(id))return false;
                return true;
            }
            internal int Allocate()=>free.Count==0?high++:free.Pop();
            internal bool Release(int slot){free.Push(slot);return free.Count==high;}
            internal void Bind(MeshRenderer r,int level,MaterialPropertyBlock block){
                r.sharedMaterial=materials[level];r.SetPropertyBlock(block);
            }
            internal void Put(int slot,Matrix4x4[] joints){
                Array.Copy(joints,0,poses,slot*Stride,Stride);
                if(slot<first)first=slot;
                if(slot>last)last=slot;
            }
            internal void Upload(){
                if(last<first)return;
                buffer.SetData(poses,first*Stride,first*Stride,(last-first+1)*Stride);
                first=Size;last=-1;
            }
            public void Dispose(){
                foreach(var m in materials)if(m)U.Destroy(m);
                buffer?.Release();buffer=null;
            }
        }
    }
}
