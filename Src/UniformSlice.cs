using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;

namespace AH16N {
    internal sealed partial class Rider {
        static UniformSlice sharedUniform;
        static readonly int binding=Shader.PropertyToID("_Bind");
        static readonly Bounds poseBounds=new Bounds(Vector3.zero,new Vector3(2.3f,2.6f,2.3f));
        MeshFilter pendingUniform;
        MeshRenderer coarse,middle;
        internal float IdleInterval(int seat){
            // Any detailed camera, including optics, gets full-rate poses.
            if(!native||pendingUniform!=null||!uniform||uniform.isVisible)return 0;
            if(middle&&middle.isVisible)return 1f/60;
            if(coarse&&coarse.isVisible)return 1f/30;
            return .13f+.012f*seat;
        }
        internal static void ReleaseUniform(){
            ReleaseFormation();
            if(fieldCollar)U.Destroy(fieldCollar);fieldCollar=null;
            Array.Clear(idleSamples,0,idleSamples.Length);
            sharedUniform?.Dispose();
            sharedUniform=null;
            utilityPrefab=null;uniformFilter=null;uniformSource=null;
        }
        void FitUniform(){
            var filter=uniform.gameObject.AddComponent<MeshFilter>();
            var map=shader.GetTexture(binding) as Texture2D;
            if(sharedUniform==null&&map){
                sharedUniform=new UniformSlice(native,map);
                sharedUniform.Begin();
            }
            if(sharedUniform!=null&&sharedUniform.source==native&&sharedUniform.map==map){
                pendingUniform=filter;
                if(RefreshUniform())return;
            }
            filter.sharedMesh=native;
            uniform.sharedMaterials=new[]{shader,shader,shader};
        }
        bool RefreshUniform(){
            var slice=sharedUniform;
            if(slice==null||slice.failed){pendingUniform=null;return false;}
            if(!slice.ready)return false;
            // MeshRenderer would draw a single submesh three times if the
            // original array of three materials were left in place.
            pendingUniform.sharedMesh=slice.mesh;
            uniform.sharedMaterials=new[]{shader};
            uniform.localBounds=poseBounds;
            props.SetTexture(binding,slice.weights);
            nearPalette=slice.weights;farPalette=slice.distantWeights;midPalette=slice.midWeights;
            if(slice.outline){
                // A camera-specific LOD also works with optics and the external camera.
                MeshRenderer Level(Mesh m,string name){
                    var obj=new GameObject(name){layer=uniform.gameObject.layer};
                    obj.transform.SetParent(uniform.transform,false);
                    obj.AddComponent<MeshFilter>().sharedMesh=m;
                    var draw=obj.AddComponent<MeshRenderer>();
                    draw.sharedMaterial=shader;draw.localBounds=poseBounds;
                    draw.allowOcclusionWhenDynamic=false;
                    draw.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                    draw.shadowCastingMode=ShadowCastingMode.On;draw.receiveShadows=true;
                    return draw;
                }
                coarse=Level(slice.outline,"Uniform at distance");
                var group=uniform.gameObject.AddComponent<LODGroup>();
                if(slice.mid){
                    middle=Level(slice.mid,"Uniform in formation");
                    group.SetLODs(new[]{new LOD(.112f,new Renderer[]{uniform}),new LOD(.048f,new Renderer[]{middle}),new LOD(0f,new Renderer[]{coarse})});
                }else group.SetLODs(new[]{new LOD(.048f,new Renderer[]{uniform}),new LOD(0f,new Renderer[]{coarse})});
                group.size=1.8f;group.localReferencePoint=Vector3.zero;
            }
            pendingUniform=null;
            if(onGround)EnableFormation();
            return true;
        }

        // The installed mesh isn't CPU-readable. Read its two buffers once,
        // asynchronously, without modifying the asset or saving any of it.
        // Until both requests complete, every rider uses the original renderer.
        sealed class UniformSlice {
            const int Vertices=6354,Indices=7086*3;
            internal readonly Mesh source;
            internal readonly Texture2D map;
            internal Mesh mesh,outline,mid;
            internal Texture2D weights,distantWeights,midWeights;
            internal bool ready,failed;
            GraphicsBuffer vertices,indices;
            Mesh.MeshDataArray data;
            bool allocated;
            int completed;

            internal UniformSlice(Mesh source,Texture2D map){this.source=source;this.map=map;}
            internal void Begin(){
                try{
                    if(!SystemInfo.supportsAsyncGPUReadback||source.vertexBufferCount!=1||
                       source.indexFormat!=IndexFormat.UInt16||!map.isReadable||map.width!=256||
                       map.height!=256||map.format!=TextureFormat.RGBA32){failed=true;return;}
                    vertices=source.GetVertexBuffer(0);
                    indices=source.GetIndexBuffer();
                    data=Mesh.AllocateWritableMeshData(1);
                    allocated=true;
                    var dst=data[0];
                    dst.SetVertexBufferParams(Vertices,source.GetVertexAttributes());
                    dst.SetIndexBufferParams(Indices,IndexFormat.UInt16);
                    if(dst.GetVertexBufferStride(0)!=source.GetVertexBufferStride(0)){Dispose();return;}
                    AsyncGPUReadback.Request(vertices,ReadVertices);
                    AsyncGPUReadback.Request(indices,ReadIndices);
                }catch(Exception ex){Fallback(ex.Message);}
            }
            void ReadVertices(AsyncGPUReadbackRequest request){
                if(failed)return;
                try{
                    if(request.hasError||!source||!map){Fallback("vertex buffer unavailable");return;}
                    var src=request.GetData<byte>();
                    var dst=data[0].GetVertexData<byte>();
                    int n=source.vertexCount,stride=source.GetVertexBufferStride(0);
                    if(src.Length<n*stride){Fallback("vertex count");return;}
                    var rig=map.GetPixelData<Color32>(0);
                    weights=new Texture2D(256,(Vertices+255)/256,TextureFormat.RGBA32,false,true){
                        name="Owl passenger weights",filterMode=FilterMode.Point,
                        wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                    var compact=weights.GetPixelData<Color32>(0);
                    // Match Infantry.shader's validity test. Each contiguous run
                    // retains the exact vertex bytes and the matching bind texels.
                    int count=0;
                    for(int i=0;i<n;){
                        if(rig[i].g<16){i++;continue;}
                        int start=i;
                        while(i<n&&rig[i].g>=16)i++;
                        int length=i-start;
                        if(count+length>Vertices){Fallback("binding overflow");return;}
                        NativeArray<byte>.Copy(src,start*stride,dst,count*stride,length*stride);
                        NativeArray<Color32>.Copy(rig,start,compact,count,length);
                        count+=length;
                    }
                    if(count!=Vertices){Fallback("binding count");return;}
                    Finish();
                }catch(Exception ex){Fallback(ex.Message);}
            }
            void ReadIndices(AsyncGPUReadbackRequest request){
                if(failed)return;
                try{
                    if(request.hasError||!source||!map){Fallback("index buffer unavailable");return;}
                    var src=request.GetData<ushort>();
                    var dst=data[0].GetIndexData<ushort>();
                    var rig=map.GetPixelData<Color32>(0);
                    // Preserve triangle order, winding and UV seams. Never
                    // drop a triangle that straddles the selection boundary.
                    int count=0,index=0;
                    var ids=new NativeArray<int>(source.vertexCount,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                    try{
                        for(int i=0;i<ids.Length;i++)ids[i]=rig[i].g>=16?index++:-1;
                        for(int k=0;k<source.subMeshCount;k++){
                            var sub=source.GetSubMesh(k);
                            int end=sub.indexStart+sub.indexCount;
                            if(index!=Vertices||end>src.Length||sub.baseVertex!=0||
                               sub.topology!=MeshTopology.Triangles||sub.indexCount%3!=0){
                                Fallback("incompatible buffers");return;
                            }
                            for(int i=sub.indexStart;i<end;i+=3){
                                int a=src[i],b=src[i+1],c=src[i+2];
                                if(a>=ids.Length||b>=ids.Length||c>=ids.Length){Fallback("invalid index");return;}
                                a=ids[a];b=ids[b];c=ids[c];
                                if(a<0&&b<0&&c<0)continue;
                                if((a|b|c)<0||count+3>Indices){Fallback("mixed triangle");return;}
                                dst[count++]=(ushort)a;dst[count++]=(ushort)b;dst[count++]=(ushort)c;
                            }
                        }
                    }finally{ids.Dispose();}
                    if(count!=Indices){Fallback("index count");return;}
                    Finish();
                }catch(Exception ex){Fallback(ex.Message);}
            }
            void Finish(){
                if(++completed<2)return;
                var dst=data[0];
                dst.subMeshCount=1;
                dst.SetSubMesh(0,new SubMeshDescriptor(0,Indices){bounds=poseBounds,vertexCount=Vertices},
                    MeshUpdateFlags.DontRecalculateBounds);
                mesh=new Mesh{name="Owl uniform",hideFlags=HideFlags.HideAndDontSave};
                Mesh.ApplyAndDisposeWritableMeshData(data,mesh,MeshUpdateFlags.DontRecalculateBounds);
                allocated=false;
                mesh.bounds=poseBounds;
                try{DistantCloth.Soften(mesh,weights);}
                catch(Exception ex){LittleOwl.Log.LogWarning("Keeping stock normals: "+ex.Message);}
                try{
                    mid=DistantCloth.Build(mesh,weights,poseBounds,25,out midWeights);
                    if(mid)outline=DistantCloth.Build(mesh,weights,poseBounds,14,out distantWeights);
                    if(!outline){outline=mid;mid=null;distantWeights=midWeights;midWeights=null;}
                }
                catch(Exception ex){LittleOwl.Log.LogWarning("Keeping full uniforms at distance: "+ex.Message);}
                weights.Apply(false,true);
                mesh.UploadMeshData(true);
                CloseBuffers();
                ready=true;
                LittleOwl.Log.LogInfo("Squad uniform: 7086 triangles per rider, all 6354 bound vertices retained.");
            }
            void CloseBuffers(){
                vertices?.Dispose();vertices=null;
                indices?.Dispose();indices=null;
            }
            void Fallback(string cause){
                Dispose();
                LittleOwl.Log.LogWarning("Keeping full squad renderer: "+cause);
            }
            internal void Dispose(){
                failed=true;ready=false;
                CloseBuffers();
                if(allocated){data.Dispose();allocated=false;}
                if(mesh)U.Destroy(mesh);
                if(outline)U.Destroy(outline);if(mid)U.Destroy(mid);if(midWeights)U.Destroy(midWeights);
                if(weights)U.Destroy(weights);if(distantWeights)U.Destroy(distantWeights);
            }
        }
    }
}
