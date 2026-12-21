using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // Both passes belong to the game's existing cockpit overlay camera.
        // The image under that camera contains the registered six-sector view.
        // Keep that exact image through the cockpit's normal opaque, glass and
        // depth passes. The HUD and final colour grading still run afterwards.
        sealed class OutsideImage : ScriptableRenderPass {
            internal static readonly int source=Shader.PropertyToID("_LBHelmetWorld");
            internal TextureHandle picture;
            internal int frame;
            internal OutsideImage(){
                renderPassEvent=RenderPassEvent.BeforeRenderingOpaques-1;
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData){
                frame=-1;
                var data=frameData.Get<UniversalResourceData>();
                var target=data.activeColorTexture;
                if(data.isActiveTargetBackBuffer||!target.IsValid())return;
                var desc=target.GetDescriptor(graph);
                desc.msaaSamples=MSAASamples.None;
                desc.bindTextureMS=false;
                desc.clearBuffer=false;
                desc.name="AH16N • outside";
                picture=graph.CreateTexture(desc);
                using(var b=graph.AddBlitPass(target,picture,Vector2.one,Vector2.zero,returnBuilder:true,passName:"AH16N outside image")){
                    b.SetGlobalTextureAfterPass(picture,source);
                }
                frame=Time.frameCount;
            }
        }
        // Project the actual two Blender runners. The tubes, bends and
        // supports follow the skid physics. No free-standing guide mesh.
        struct TraceRail {
            internal MeshRenderer renderer;
            internal Mesh mesh;
            internal Matrix4x4 pose;
            internal TraceRail(MeshRenderer source){
                renderer=source;
                mesh=source?source.GetComponent<MeshFilter>()?.sharedMesh:null;
                pose=Matrix4x4.identity;
            }
            internal TraceRail Sample(AeroPart part){
                if(!renderer||!mesh||!Attached(part)||!renderer.gameObject.activeInHierarchy)return default;
                pose=renderer.localToWorldMatrix;
                return this;
            }
            internal void Draw(RasterCommandBuffer cmd,Material m){
                if(!mesh)return;
                for(int k=0;k<mesh.subMeshCount;k++)cmd.DrawMesh(mesh,pose,m,k,2);
            }
        }
        sealed class ProjectOutside : ScriptableRenderPass {
            readonly OutsideImage capture;
            readonly Material screen;
            internal TraceRail port,starboard;
            internal int rendered=-1;
            internal ProjectOutside(OutsideImage before,Material glass){
                capture=before;screen=glass;
                renderPassEvent=RenderPassEvent.AfterRenderingTransparents+1;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }
            sealed class LayerData {
                public TextureHandle flightDeck;
                public Material material;
                internal TraceRail port,starboard;
            }
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData){
                if(!screen||capture.frame!=Time.frameCount||!capture.picture.IsValid())return;
                var data=frameData.Get<UniversalResourceData>();
                var target=data.activeColorTexture;
                if(!target.IsValid()||data.isActiveTargetBackBuffer||!data.cameraDepthTexture.IsValid())return;
                var desc=target.GetDescriptor(graph);
                desc.msaaSamples=MSAASamples.None;
                desc.bindTextureMS=false;
                desc.clearBuffer=false;
                desc.name="AH16N • flight deck";
                var deck=graph.CreateTexture(desc);
                graph.AddBlitPass(target,deck,Vector2.one,Vector2.zero,passName:"AH16N flight deck image");
                using(var b=graph.AddRasterRenderPass<LayerData>("AH16N project helmet image",out var p)){
                    p.flightDeck=deck;p.material=screen;
                    p.port=port;p.starboard=starboard;
                    b.UseTexture(deck,AccessFlags.Read);
                    b.UseTexture(capture.picture,AccessFlags.Read);
                    b.UseTexture(data.cameraDepthTexture,AccessFlags.Read);
                    b.SetRenderAttachment(target,0,AccessFlags.WriteAll);
                    b.SetRenderFunc((LayerData pass,RasterGraphContext ctx)=>{
                        Blitter.BlitTexture(ctx.cmd,pass.flightDeck,new Vector4(1,1,0,0),pass.material,1);
                        pass.port.Draw(ctx.cmd,pass.material);
                        pass.starboard.Draw(ctx.cmd,pass.material);
                    });
                }
                rendered=Time.frameCount;
            }
        }
        TraceRail portShoe,starboardShoe;
        float tint=.102f,phosphor=.90f,glow=.38f;
        OutsideImage beforeCabin;
        ProjectOutside afterCabin;
        float seeThrough=.625f,outline=.24f,scopeTransfer=.735f;
        void Project(Camera cam){
            if(beforeCabin==null){
                beforeCabin=new OutsideImage();
                afterCabin=new ProjectOutside(beforeCabin,visorPass);
            }
            float fade=OpticalMix;
            visorPass.SetVector("_Phosphor",new Vector4(goggles ? .06f : phosphor,goggles ? .075f : glow,0,0));
            // Reading a display at high zoom should retain more of its video.
            // Normal field of view remains clear through all the panels.
            float detail=Mathf.SmoothStep(0,1,Mathf.InverseLerp(48,29,eye.fieldOfView));
            float display=Mathf.Lerp(goggles ? .675f : scopeTransfer,.408f,detail);
            visorPass.SetVector("_Transmission",new Vector4(fade,seeThrough,goggles?outline*.65f:outline,display));
            visorPass.SetMatrix("_ViewToBird",a.transform.worldToLocalMatrix*cam.cameraToWorldMatrix);
            float day=LevelInfo.i?Mathf.InverseLerp(.085f,.48f,LevelInfo.i.GetAmbientLight()):1;
            float level=goggles ? .095f : Mathf.Lerp(.17f,1,day);
            visorPass.SetVector("_ShoeColour",new Vector4(.018f*level,.294f*level,.78f*level,fade*tint));
            afterCabin.port=portShoe.Sample(leftShoe);
            afterCabin.starboard=starboardShoe.Sample(rightShoe);
            var renderer=cam.GetUniversalAdditionalCameraData().scriptableRenderer;
            renderer.EnqueuePass(beforeCabin);
            renderer.EnqueuePass(afterCabin);
        }
    }
}
