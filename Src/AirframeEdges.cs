using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // Use the existing camera stack. No per-user quality or camera settings.
        // The filter is spatial only, before the cockpit text and helmet overlays.
        struct ShellFilter {
            internal MeshRenderer render;
            internal MeshFilter filter;
            internal int sub;
        }
        struct BodySection {
            public Matrix4x4 matrix;
            public Mesh mesh;
            public int sub;
        }
        sealed class EdgePass : ScriptableRenderPass {
            internal readonly List<BodySection> surface=new List<BodySection>(240);
            internal Material shader;
            internal int frames;
            static readonly int coverage=Shader.PropertyToID("_LBBodyMask");
            internal EdgePass(Material material) {
                shader=material;
                renderPassEvent=RenderPassEvent.BeforeRenderingTransparents-2;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            sealed class PassData {
                internal List<BodySection> pieces;
                internal TextureHandle picture;
                internal Material material;
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer context) {
                if(!shader||surface.Count==0)return;
                var data=context.Get<UniversalResourceData>();
                var target=data.activeColorTexture;
                if(data.isActiveTargetBackBuffer||!target.IsValid()||!data.cameraDepthTexture.IsValid())return;
                var desc=target.GetDescriptor(graph);
                desc.msaaSamples=MSAASamples.None;
                desc.bindTextureMS=false;
                desc.clearBuffer=false;
                desc.name="Airframe • colour";
                var scene=graph.CreateTexture(desc);
                desc.name="Airframe • coverage";
                desc.colorFormat=GraphicsFormat.R8_UNorm;
                desc.filterMode=FilterMode.Point;
                desc.clearBuffer=true;desc.clearColor=Color.clear;
                var mask=graph.CreateTexture(desc);
                using(var b=graph.AddRasterRenderPass<PassData>("Airframe • isolate visible panels",out var p)){
                    p.pieces=surface;p.material=shader;
                    b.UseTexture(data.cameraDepthTexture,AccessFlags.Read);
                    b.SetRenderAttachment(mask,0,AccessFlags.Write);
                    b.SetGlobalTextureAfterPass(mask,coverage);
                    b.SetRenderFunc((PassData part,RasterGraphContext ctx)=>{
                        for(int j=0;j<part.pieces.Count;j++){
                            var item=part.pieces[j];
                            if(item.mesh)ctx.cmd.DrawMesh(item.mesh,item.matrix,part.material,item.sub,3);
                        }
                    });
                }
                graph.AddBlitPass(target,scene,Vector2.one,Vector2.zero,passName:"Airframe • preserve scene");
                using(var b=graph.AddRasterRenderPass<PassData>("Airframe • resolve edges",out var p)){
                    p.picture=scene;p.material=shader;
                    b.UseTexture(scene,AccessFlags.Read);
                    b.UseTexture(mask,AccessFlags.Read);
                    b.SetRenderAttachment(target,0,AccessFlags.WriteAll);
                    b.SetRenderFunc((PassData part,RasterGraphContext ctx)=>{
                        Blitter.BlitTexture(ctx.cmd,part.picture,new Vector4(1,1,0,0),part.material,4);
                    });
                }
                frames++;
            }
        }
        readonly List<ShellFilter> hullSurfaces=new List<ShellFilter>(256);
        readonly List<MeshRenderer> scanSurfaces=new List<MeshRenderer>(128);
        readonly List<Material> edgeMaterials=new List<Material>(32);
        readonly HashSet<MeshRenderer> edgeSeen=new HashSet<MeshRenderer>();
        EdgePass edgePass;
        Material finish;
        float refreshEdges;
        float edgeStrength=1f;
        int previewCheck=-1;
        bool linkedEdges;
        readonly Plane[] edgePlanes=new Plane[6];
        static readonly int edgeControls=Shader.PropertyToID("_EdgeOptions");
        static readonly System.Reflection.FieldInfo selectedPreview=HarmonyLib.AccessTools.Field(typeof(AircraftSelectionMenu),"previewAircraft");
        AircraftSelectionMenu previewMenu;
        // Mesh and material names are authored once. Cache the name tests, not the
        // current shader assignment, render queue, visibility or damaged mesh.
        readonly Dictionary<Mesh,bool> edgeModels=new Dictionary<Mesh,bool>();
        readonly Dictionary<Shader,bool> edgeShaders=new Dictionary<Shader,bool>();
        readonly Dictionary<Material,bool> edgePaint=new Dictionary<Material,bool>();
        bool EdgeMaterial(Material mat){
            if(!mat||mat.renderQueue>=2700)return false;
            var shader=mat.shader;
            if(!shader)return false;
            if(!edgeShaders.TryGetValue(shader,out bool lit))
                edgeShaders[shader]=lit=shader.name.EndsWith("/Lit",StringComparison.Ordinal);
            if(!lit)return false;
            if(!edgePaint.TryGetValue(mat,out bool solid))
                edgePaint[mat]=solid=!mat.name.StartsWith("AH16N_DialPrint",StringComparison.Ordinal);
            return solid;
        }
        void AddSurfaces(Transform root){
            root.GetComponentsInChildren(true,scanSurfaces);
            foreach(var mr in scanSurfaces){
                if(!mr||!edgeSeen.Add(mr)||!mr.TryGetComponent<MeshFilter>(out var mf)||!mf.sharedMesh)continue;
                var mesh=mf.sharedMesh;
                if(!edgeModels.TryGetValue(mesh,out bool ours))
                    edgeModels[mesh]=ours=mesh.name.StartsWith("LB_",StringComparison.Ordinal);
                if(!ours)continue;
                mr.GetSharedMaterials(edgeMaterials);
                int slots=mesh.subMeshCount;
                for(int i=0;i<edgeMaterials.Count&&i<slots;i++){
                    Material mat=edgeMaterials[i];
                    if(!EdgeMaterial(mat))continue;
                    hullSurfaces.Add(new ShellFilter{render=mr,filter=mf,sub=i});
                }
            }
        }
        void CollectParts(){
            if(edgeModels.Count>512)edgeModels.Clear();
            if(edgePaint.Count>512)edgePaint.Clear();
            if(edgeShaders.Count>128)edgeShaders.Clear();
            hullSurfaces.Clear();edgeSeen.Clear();
            AddSurfaces(a.transform);
            if(a.partLookup!=null)foreach(var part in a.partLookup){
                if(part&&!part.IsDetached()&&!part.transform.IsChildOf(a.transform))AddSurfaces(part.transform);
            }
            refreshEdges=Time.unscaledTime+1.7f;
        }
        void LinkEdges(){
            if(linkedEdges||!mountGlass||!mountGlass.sharedMaterial||mountGlass.sharedMaterial.passCount<5
                ||!SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm,GraphicsFormatUsage.Render))return;
            RenderPipelineManager.beginCameraRendering+=PrepareEdges;linkedEdges=true;
        }
        void ReleaseEdges(){
            if(linkedEdges)RenderPipelineManager.beginCameraRendering-=PrepareEdges;
            linkedEdges=false;
            if(finish)Destroy(finish);
            finish=null;edgePass=null;
        }
        void PrepareEdges(ScriptableRenderContext context,Camera cam){
            if(!cam||!a||!isActiveAndEnabled||edgeStrength<=0||!mountGlass||a.disabled||cam.stereoEnabled)return;
            var manager=CameraStateManager.i;
            if(!manager)return;
            var view=CameraStateManager.cameraMode;
            if(view==CameraMode.cockpit){
                if(cam!=manager.cockpitCamRender||manager.followingUnit!=a)return;
            }else if(view==CameraMode.selection){
                if(cam!=manager.mainCamera&&cam!=manager.selectionCam)return;
                if(!previewMenu&&Time.frameCount>=previewCheck){
                    previewMenu=UnityEngine.Object.FindFirstObjectByType<AircraftSelectionMenu>();previewCheck=Time.frameCount+30;
                }
                if(!previewMenu||selectedPreview?.GetValue(previewMenu) as Aircraft!=a)return;
            }else if(cam!=manager.mainCamera||manager.followingUnit!=a)return;
            if((cam.transform.position-a.transform.position).sqrMagnitude>2500)return;
            try{
                if(!finish){
                    finish=new Material(mountGlass.sharedMaterial){name="Aircraft paint edges",hideFlags=HideFlags.DontSave};
                    edgePass=new EdgePass(finish);
                }
                if(Time.unscaledTime>=refreshEdges)CollectParts();
                var calls=edgePass.surface;calls.Clear();
                // AddSurfaces emits all the sections of one renderer contiguously.
                // Resolve its live state once, including any crash mesh substitution.
                GeometryUtility.CalculateFrustumPlanes(cam,edgePlanes);
                int layers=cam.cullingMask,slots=0;
                MeshRenderer last=null;
                Mesh m=null;
                Matrix4x4 matrix=default;
                foreach(var s in hullSurfaces){
                    var r=s.render;
                    if(!ReferenceEquals(r,last)){
                        last=r;slots=0;
                        if(!r||!r.enabled||r.forceRenderingOff||!r.gameObject.activeInHierarchy||!s.filter||
                            (layers&(1<<r.gameObject.layer))==0||r.shadowCastingMode==ShadowCastingMode.ShadowsOnly||
                            !GeometryUtility.TestPlanesAABB(edgePlanes,r.bounds))continue;
                        m=s.filter.sharedMesh;
                        if(!m)continue;
                        slots=m.subMeshCount;
                        matrix=r.localToWorldMatrix;
                    }
                    if(s.sub<slots)calls.Add(new BodySection {mesh=m,matrix=matrix,sub=s.sub});
                }
                if(calls.Count==0)return;
                finish.SetVector(edgeControls,new Vector4(edgeStrength,0,0,0));
                cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(edgePass);
            }catch(Exception error){
                ReleaseEdges();
                LittleOwl.Log.LogWarning("Airframe contours skipped. "+error.Message);
            }
        }
    }
}
