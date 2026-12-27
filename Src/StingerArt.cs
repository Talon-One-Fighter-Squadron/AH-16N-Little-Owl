using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using UV=UnityEngine.Vector2;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace AH16N {
    // Both gunners share the moving pieces and the finish atlas. Distant
    // launchers collapse to one draw with the small moving parts omitted.
    internal static class StingerArt {
        internal const float Muzzle=.725f, Rear=-.715f;
        internal static readonly V FiringHand=new V(0,-.133f,.226f);
        internal static readonly V SupportHand=new V(-.041f,-.150f,.370f);
        internal static readonly V Eyepiece=new V(-.109f,.092f,.139f);

        static Mesh detail,port,field,outline,wing,bridge,shade,folded;
        static Material finish;
        static Texture2D colour,metal;
        static bool failed;

        internal sealed class Fold {
            internal Transform inner,outer,frame,cover;
            internal MeshFilter batched;
            internal MeshRenderer b,c,d;
            internal void Pack(){previous=-1;Set(0);}
            float previous=-1;
            // Swing the slotted screens clear of one another before lifting
            // the inboard leaf. The rear sight hood tilts to the eye side.
            internal void Set(float draw){
                float f=Clamp01((draw-.23f)/.60f);
                if(f==previous)return;
                if(batched&&folded&&(f==0||previous==0)){
                    // The four small parts only need separate transforms when
                    // the sight unfolds. Keep the original hinges while moving.
                    batched.sharedMesh=f==0?folded:wing;
                    b.enabled=c.enabled=d.enabled=f!=0;
                    if(f==0){
                        inner.SetLocalPositionAndRotation(V.zero,Quaternion.identity);
                        previous=0;return;
                    }
                }
                previous=f;
                var swing=Quaternion.AngleAxis(-82*(1-SmoothStep(0,1,f*1.95f)),V.forward);
                frame.SetLocalPositionAndRotation(Hinge,swing);
                outer.localPosition=Hinge+swing*Span;
                inner.SetLocalPositionAndRotation(Hinge,Quaternion.AngleAxis(-180*(1-SmoothStep(0,1,(f-.50f)*2)),V.forward));
                cover.SetLocalPositionAndRotation(Hood,Quaternion.AngleAxis(136*SmoothStep(0,1,f),V.forward));
            }
        }
        internal static Transform Create(Transform parent,bool left,out Fold rig){
            rig=null;
            if(!parent||!Ready())return null;
            var root=new GameObject("FIM-92"){layer=parent.gameObject.layer};
            root.transform.SetParent(parent,false);
            var group=root.AddComponent<LODGroup>();
            MeshRenderer PartMesh(Mesh mesh){
                var piece=new GameObject(mesh.name){layer=root.layer};
                piece.transform.SetParent(root.transform,false);
                piece.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=finish;
                renderer.shadowCastingMode=ShadowCastingMode.On;
                renderer.receiveShadows=true;
                renderer.allowOcclusionWhenDynamic=false;
                return renderer;
            }
            var a=PartMesh(wing);var b=PartMesh(wing);var c=PartMesh(bridge);var d=PartMesh(shade);
            rig=new Fold{inner=a.transform,outer=b.transform,frame=c.transform,cover=d.transform};
            rig.Set(0);
            group.SetLODs(new[]{
                // Keep the moving sight parts on the same live hinges.
                new LOD(.145f,new Renderer[]{PartMesh(left?port:detail),a,b,c,d}),
                new LOD(.052f,new Renderer[]{PartMesh(field),a,b,c,d}),
                new LOD(.0025f,new Renderer[]{PartMesh(outline)})});
            group.RecalculateBounds();
            if(folded){
                rig.batched=a.GetComponent<MeshFilter>();rig.b=b;rig.c=c;rig.d=d;
                rig.Pack();
            }
            return root.transform;
        }
        static bool Ready(){
            if(finish&&detail&&port&&field&&outline&&wing&&bridge&&shade)return true;
            if(failed)return false;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return false;
            Release();
            try{
                Paint();
                finish=new Material(shader){name="Owl air guard",hideFlags=HideFlags.HideAndDontSave};
                finish.SetTexture("_BaseMap",colour);finish.SetColor("_BaseColor",Color.white);
                finish.SetTexture("_MetallicGlossMap",metal);finish.EnableKeyword("_METALLICSPECGLOSSMAP");
                finish.SetTexture("_OcclusionMap",metal);finish.EnableKeyword("_OCCLUSIONMAP");
                finish.SetFloat("_OcclusionStrength",.75f);finish.SetFloat("_Metallic",1);
                finish.SetFloat("_Smoothness",1);
                var hi=new Shape(true);
                detail=hi.Build();
                port=hi.MirrorPlates();
                field=new Shape(false,true).Build();
                outline=new Shape(false).Build();
                // The mesh uploads make independent copies. Reuse the same
                // work buffers instead of allocating a whole launcher per hinge.
                wing=hi.Fitting(0);
                bridge=hi.Fitting(1);
                shade=hi.Fitting(2);
                // Combine exactly the four transforms from the closed sight,
                // once per shared asset. UVs, normals and topology are preserved.
                try{
                    var swing=Quaternion.AngleAxis(-82,V.forward);
                    CombineInstance At(Mesh m,V p,Quaternion q)=>new CombineInstance{
                        mesh=m,transform=Matrix4x4.TRS(p,q,V.one)};
                    folded=new Mesh{name="Air guard folded sight",hideFlags=HideFlags.HideAndDontSave};
                    folded.CombineMeshes(new[]{At(wing,Hinge,Quaternion.AngleAxis(-180,V.forward)),
                        At(wing,Hinge+swing*Span,Quaternion.identity),At(bridge,Hinge,swing),
                        At(shade,Hood,Quaternion.identity)},true,true,false);
                    if(folded.vertexCount!=wing.vertexCount*2+bridge.vertexCount+shade.vertexCount)
                        throw new InvalidOperationException("Incomplete sight");
                    folded.UploadMeshData(true);
                }catch(Exception ex){
                    if(folded)U.Destroy(folded);folded=null;
                    LittleOwl.Log.LogWarning("Using individual sight parts: "+ex.Message);
                }
                wing.UploadMeshData(true);bridge.UploadMeshData(true);shade.UploadMeshData(true);
                return true;
            }catch(Exception ex){
                Release();failed=true;
                LittleOwl.Log.LogWarning("Air guard launcher art unavailable: "+ex.Message);
                return false;
            }
        }
        internal static void Release(){
            if(detail)U.Destroy(detail);if(port)U.Destroy(port);if(field)U.Destroy(field);if(outline)U.Destroy(outline);
            if(wing)U.Destroy(wing);if(bridge)U.Destroy(bridge);if(shade)U.Destroy(shade);
            if(folded)U.Destroy(folded);folded=null;
            if(colour)U.Destroy(colour);if(metal)U.Destroy(metal);
            if(finish)U.Destroy(finish);
            detail=port=field=outline=null;colour=metal=null;finish=null;failed=false;
            wing=bridge=shade=null;
        }

        const int W=1024,H=512;
        static readonly V Hinge=new V(.054f,.018f,.474f),Span=new V(.139f,0,0),Hood=new V(-.036f,.122f,.334f);
        enum Part { Wrap,Olive,Edge,Fibre,Rubber,Ridge,Black,Steel,Alloy,Ink,Glass,Tape,Stock,Gold,Hood,Lens }
        static Texture2D Page(bool linear){
            return new Texture2D(W,H,TextureFormat.RGBA32,true,linear){
                name=linear?"Owl grip and tube finish":"Owl grip and tube paint",
                hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Trilinear,anisoLevel=4
            };
        }
        // Woven graphite on the barrel. Small yellow patches sit on the front
        // cuff alone. Panels share the upper palette and printed data plates.
        static void Paint(){
            colour=Page(false);metal=Page(true);
            var paint=colour.GetPixelData<Color32>(0);var mask=metal.GetPixelData<Color32>(0);
            int[] rgb={0x2c2b2a,0x444437,0x555551,0x32342b,0x202022,0x2a292b,0x17191b,0x444748,
                       0x999b95,0xb4b29c,0x344047,0x28292a,0x383935,0xefb22e,0x252627,0x44545e};
            byte[] shine={114,82,98,68,45,75,39,114,143,54,201,61,88,85,72,192};
            byte[] alloy={8,18,41,8,0,0,0,138,181,0,121,0,36,5,49,158};
            uint state=0x7134e1u;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int k=y<256?0:8*((y-256)/128)+x/128;
                int i=y*W+x;
                state=unchecked(1664525u*state+1013904223u);
                int dust=(int)(state>>28)-8;
                int level=255;
                if(y<256){
                    if(x>954){
                        k=x>=962&&x<=986&&((y+16)%60)<21?(int)Part.Gold:(int)Part.Ridge;
                    }else{
                        // Fine diagonal weave and old scuffs at the clamp edges.
                        dust+=((x+(y>>1))&3)-1+((x-y)&3)-1;
                        int edge=Min(Min(Abs(x-134),Abs(x-630)),Min(Abs(x-919),Abs(x-86)));
                        if(edge<9){level=166+edge*9;dust+=edge==2?11:-5;}
                        if((state&1023)<9)dust+=18;
                        if(x>631&&x<948)dust-=5;
                    }
                }
                int c=rgb[k];
                paint[i]=new Color32((byte)((c>>16)+dust),(byte)(((c>>8)&255)+dust),(byte)((c&255)+dust),255);
                mask[i]=new Color32(alloy[k],(byte)level,0,(byte)(shine[k]+dust));
            }
            Plate(paint,mask,0,"FIM-92","STINGER");
            Plate(paint,mask,1,"WARNING"," ");
            Plate(paint,mask,2,"STINGER"," ");
            colour.Apply(true,true);metal.Apply(true,true);
        }
        static void Plate(Unity.Collections.NativeArray<Color32> tex,Unity.Collections.NativeArray<Color32> pbr,int panel,string first,string second){
            const string keys="FIM-92STNGERWAH16 ";
            string[] face={"1f101e10101010","1f04040404041f","111b1515111111","0000001f000000","0e11110f01020c","0e11010204081f",
                "0f10100e01011e","1f040404040404","11191513111111","0e11101711110f","1f10101e10101f","1e11111e141211",
                "11111115151b11","0e11111f111111","1111111f111111","040c040404040e","0608101e11110e","00000000000000"};
            int x0=8+panel*128;
            for(int y=0;y<24;y++)for(int x=0;x<112;x++){
                int i=(260+y)*W+x0+x;
                int tone=panel==0?100:112;
                if(x==0||x==111||y==0||y==23)tone-=23;
                if(x>58&&x<103&&y>4&&y<19&&y%3==0&&((x*3+y)%19)>2)tone-=38;
                tex[i]=new Color32((byte)tone,(byte)(tone+1),(byte)(tone-7),255);
                pbr[i]=new Color32(3,255,0,48);
            }
            for(int line=0;line<2;line++){
                string text=line==0?first:second;
                for(int i=0;i<text.Length;i++){
                    string glyph=face[keys.IndexOf(text[i])];
                    for(int j=0;j<7;j++){
                        int row=Convert.ToInt32(glyph.Substring(j*2,2),16);
                        for(int col=0;col<5;col++)if((row&(16>>col))!=0)
                            tex[(279-j-line*10)*W+x0+6+i*6+col]=new Color32(37,38,33,255);
                    }
                }
            }
        }

        sealed class Shape {
            readonly List<V> vertices,normals;
            readonly List<UV> uv;
            readonly List<int> triangles;
            readonly bool near,medium;
            readonly int sides;
            internal Shape(bool near,bool medium=false){
                this.near=near;this.medium=medium;sides=near?24:medium?16:10;
                int capacity=near?7552:medium?2200:768;
                vertices=new List<V>(capacity);normals=new List<V>(capacity);
                uv=new List<UV>(capacity);triangles=new List<int>(near?17760:medium?5000:1500);
            }
            void Point(V p,V n,Part k,float u,float v){
                vertices.Add(p);normals.Add(n);
                uv.Add(k==Part.Wrap?new UV(.5f+p.z*.676f,(8+240*v)/H):
                    new UV((((int)k%8)*128+32+64*u)/W,(288+((int)k/8)*128+64*v)/H));
            }
            void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
            // A radial section can run in either direction, including a
            // recessed end. Duplicate only hard edges and the wrap seam.
            void Strip(Part k,float z0,float r0,float z1,float r1,float x=0,float y=0,int count=0){
                int n=count==0?sides:count;
                float dz=z1-z0,dr=r1-r0,inv=1/Sqrt(dz*dz+dr*dr);
                for(int i=0;i<=n;i++){
                    float t=(float)i/n,a=i==n?0:2*PI*t;
                    V d=new V(Sin(a),-Cos(a),0);
                    V normal=(d*dz-V.forward*dr)*inv;
                    int at=vertices.Count;
                    Point(new V(x,y,z0)+d*r0,normal,k,0,t);
                    Point(new V(x,y,z1)+d*r1,normal,k,1,t);
                    if(i==0)continue;
                    if(r0>0)Tri(at-2,at,at+1);
                    if(r1>0)Tri(at-2,at+1,at-1);
                }
            }
            void Box(Part k,float x,float y,float z,float width,float height,float length,float bevel=0,float pitch=0){
                float w=width*.5f,h=height*.5f,l=length*.5f,b=near?Min(bevel,Min(h,l)*.85f):0;
                float angle=pitch*Deg2Rad;
                V c=new V(x,y,z),up=new V(0,Cos(angle),Sin(angle)),forward=new V(0,-Sin(angle),Cos(angle));
                V edge=V.right*w;
                V Offset(float u,float v)=>up*u+forward*v;
                var rim=b>0?new[]{Offset(h,-l+b),Offset(h,l-b),Offset(h-b,l),Offset(-h+b,l),
                    Offset(-h,l-b),Offset(-h,-l+b),Offset(-h+b,-l),Offset(h-b,-l)}:
                    new[]{Offset(h,-l),Offset(h,l),Offset(-h,l),Offset(-h,-l)};
                for(int i=0;i<rim.Length;i++){
                    V a=c+rim[i],d=c+rim[(i+1)%rim.Length];
                    V normal=V.Cross(d-a,V.right).normalized;
                    int at=vertices.Count;
                    Point(a-edge,normal,k,0,0);Point(d-edge,normal,k,1,0);
                    Point(d+edge,normal,k,1,1);Point(a+edge,normal,k,0,1);
                    Tri(at,at+1,at+2);Tri(at,at+2,at+3);
                }
                for(int sign=-1;sign<=1;sign+=2){
                    int at=vertices.Count;
                    for(int i=0;i<rim.Length;i++){
                        V d=rim[sign>0?i:rim.Length-1-i];
                        Point(c+edge*sign+d,V.right*sign,k,.5f+.5f*V.Dot(d,up)/h,.5f+.5f*V.Dot(d,forward)/l);
                        if(i>=2)Tri(at,at+i-1,at+i);
                    }
                }
            }
            void Collar(float z,float width,float r,Part k){
                float a=z-width*.5f,b=z+width*.5f;
                float inner=z>.18f?.037f:.033f;
                Strip(k,a,inner,a,r);Strip(k,a,r,b,r);Strip(k,b,r,b,inner);
            }
            void PanelFastener(float x,float y,float z){
                V c=new V(x,y,z),normal=V.right*Sign(x);
                int centre=vertices.Count;
                Point(c+normal*.0007f,normal,Part.Steel,.5f,.5f);
                for(int i=0;i<8;i++){
                    float a=PI*.25f*i;
                    V edge=new V(0,Cos(a),Sign(x)*Sin(a));
                    Point(c+edge*.0027f,normal,Part.Alloy,.5f+.4f*edge.y,.5f+.4f*edge.z);
                    Tri(centre,centre+1+i,centre+1+(i+1)%8);
                }
            }
            // A radial section around the vertical axis, used for the round
            // canister and its pressed rim. Transform the normals with it.
            void Ring(Part k,float y0,float r0,float y1,float r1,float z){
                int first=vertices.Count;
                Strip(k,y0,r0,y1,r1,0,0,near?20:8);
                for(int i=first;i<vertices.Count;i++){
                    V p=vertices[i],n=normals[i];
                    vertices[i]=new V(p.x,p.z,z-p.y);
                    normals[i]=new V(n.x,n.z,-n.y);
                }
            }
            void Rib(Part p,float x,float y1,float z1,float y2,float z2,float width,float depth){
                float dy=y2-y1,dz=z2-z1;
                Box(p,x,(y1+y2)*.5f,(z1+z2)*.5f,width,depth,Sqrt(dy*dy+dz*dz),0,Atan2(-dy,dz)*Rad2Deg);
            }
            readonly List<int> plates=new List<int>(3);
            void Data(int panel,float x,float y,float z,float length,float height){
                int i=vertices.Count;
                plates.Add(i);
                float a=(9+panel*128f)/W,b=a+110f/W;
                float h=height*.5f,l=length*.5f;
                V n=V.left;
                // The camera on the left side sees +Z to its left.
                vertices.Add(new V(x,y-h,z+l));vertices.Add(new V(x,y+h,z+l));
                vertices.Add(new V(x,y+h,z-l));vertices.Add(new V(x,y-h,z-l));
                normals.Add(n);normals.Add(n);normals.Add(n);normals.Add(n);
                uv.Add(new UV(a,261f/H));uv.Add(new UV(a,283f/H));
                uv.Add(new UV(b,283f/H));uv.Add(new UV(b,261f/H));
                Tri(i,i+1,i+2);Tri(i,i+2,i+3);
            }
            void Body(){
                // Narrow rear tube. Only the very end flares into a thin flange.
                if(!near&&!medium){
                    // Preserve both flared ends and the yellow cuff wrap.
                    Strip(Part.Black,Rear,0,Rear,.058f);
                    Strip(Part.Rubber,Rear,.058f,-.669f,.034f);
                    Strip(Part.Wrap,-.669f,.034f,.171f,.034f);
                    Strip(Part.Tape,.171f,.034f,.18f,.038f);
                    Strip(Part.Wrap,.18f,.038f,.635f,.038f);
                    Strip(Part.Steel,.635f,.038f,.645f,.046f);
                    Strip(Part.Wrap,.645f,.046f,.707f,.046f);
                    Strip(Part.Rubber,.707f,.046f,Muzzle,.044f);
                    Strip(Part.Black,Muzzle,.044f,Muzzle,0);
                    return;
                }
                Strip(Part.Black,-.688f,0,-.688f,.032f);
                Strip(Part.Hood,-.688f,.032f,Rear,.036f);
                Strip(Part.Steel,Rear,.036f,Rear,.058f);
                Strip(Part.Ridge,Rear,.058f,-.711f,.061f);
                Strip(Part.Rubber,-.711f,.061f,-.705f,.061f);
                Strip(Part.Ridge,-.705f,.061f,-.703f,.055f);
                Strip(Part.Hood,-.703f,.055f,-.695f,.043f);
                Strip(Part.Steel,-.695f,.043f,-.675f,.039f);
                Strip(Part.Fibre,-.675f,.039f,-.669f,.034f);
                Strip(Part.Wrap,-.669f,.034f,.171f,.034f);
                Strip(Part.Tape,.171f,.034f,.18f,.038f);
                Strip(Part.Wrap,.18f,.038f,.635f,.038f);
                Strip(Part.Steel,.635f,.038f,.642f,.041f);
                Strip(Part.Black,.642f,.041f,.645f,.046f);
                Strip(Part.Wrap,.645f,.046f,.707f,.046f);
                Strip(Part.Rubber,.707f,.046f,.723f,.046f);
                Strip(Part.Ridge,.723f,.046f,Muzzle,.044f);
                Strip(Part.Rubber,Muzzle,.044f,Muzzle,.037f);
                Strip(Part.Steel,Muzzle,.037f,.718f,.036f);
                Strip(Part.Black,.718f,.036f,.662f,.034f);
                Strip(Part.Black,.662f,.034f,.662f,0);
                // Fixed sling lugs on the tube.
                Box(Part.Hood,0,-.04f,-.546f,.026f,.021f,.020f);
                Box(Part.Steel,-.033f,-.039f,.190f,.015f,.027f,.022f);
                if(medium){
                    Collar(-.546f,.018f,.038f,Part.Steel);
                    Collar(.192f,.024f,.042f,Part.Tape);
                    Collar(.616f,.019f,.043f,Part.Steel);
                    Box(Part.Rubber,0,-.033f,-.276f,.047f,.013f,.256f);
                }
                if(!near)return;
                Collar(-.681f,.007f,.043f,Part.Ridge);
                Collar(-.655f,.009f,.0365f,Part.Fibre);
                Collar(-.546f,.018f,.038f,Part.Steel);
                Collar(-.427f,.007f,.035f,Part.Fibre);
                Collar(.173f,.016f,.041f,Part.Steel);
                Collar(.192f,.024f,.042f,Part.Tape);
                Collar(.263f,.009f,.0395f,Part.Ridge);
                Collar(.458f,.013f,.040f,Part.Hood);
                Collar(.585f,.009f,.040f,Part.Ridge);
                Collar(.616f,.019f,.043f,Part.Steel);
                Collar(.643f,.006f,.0465f,Part.Black);
                Collar(.699f,.003f,.0468f,Part.Tape);
                Collar(.712f,.003f,.0466f,Part.Ridge);
                Box(Part.Steel,0,.034f,-.548f,.019f,.008f,.019f,.003f);
                Box(Part.Ridge,0,-.049f,-.546f,.038f,.006f,.013f);
                Box(Part.Rubber,0,-.033f,-.276f,.047f,.013f,.256f,.006f);
                Box(Part.Fibre,0,-.039f,-.240f,.042f,.009f,.184f,.004f,-1);
                // Longitudinal fairing and the short retaining bands.
                Strip(Part.Hood,.182f,0,.183f,.013f,-.035f,-.011f,10);
                Strip(Part.Fibre,.183f,.013f,.576f,.013f,-.035f,-.011f,10);
                Strip(Part.Hood,.576f,.013f,.586f,0,-.035f,-.011f,10);
                foreach(float station in new[]{.197f,.258f,.445f,.570f})
                    Box(Part.Tape,-.042f,-.012f,station,.017f,.031f,.012f,.003f);
                Box(Part.Hood,0,.038f,.542f,.024f,.007f,.111f,.003f);
            }
            void Stock(){
                // Stepped, front-heavy enclosure with a separate lower cover.
                Box(Part.Fibre,0,-.042f,.402f,.071f,.034f,.428f,.009f);
                Box(Part.Stock,0,-.094f,.492f,.083f,.128f,.249f,.010f);
                Box(Part.Olive,0,-.056f,.310f,.079f,.047f,.208f,.011f);
                Box(Part.Fibre,0,-.078f,.234f,.063f,.042f,.071f,.010f,18);
                Box(Part.Olive,0,-.126f,.225f,.042f,.102f,.042f,.006f,-10);
                Box(Part.Hood,0,-.178f,.234f,.045f,.012f,.046f,.005f,-10);
                Box(Part.Hood,0,-.051f,.613f,.093f,.051f,.017f,.006f);
                Box(Part.Rubber,0,-.134f,.579f,.096f,.041f,.085f,.006f);
                const float can=.359f;
                Ring(Part.Rubber,-.184f,0,-.184f,.042f,can);
                Ring(Part.Hood,-.184f,.042f,-.169f,.048f,can);
                Ring(Part.Stock,-.169f,.048f,-.078f,.048f,can);
                Ring(Part.Steel,-.078f,.048f,-.071f,.038f,can);
                Ring(Part.Hood,-.071f,.038f,-.071f,0,can);
                Box(Part.Fibre,.042f,.009f,.474f,.032f,.026f,.247f,.004f);
                if(medium){
                    Rib(Part.Black,0,-.077f,.270f,-.118f,.300f,.016f,.006f);
                    Rib(Part.Hood,0,-.118f,.300f,-.123f,.249f,.016f,.005f);
                }
                if(!near&&!medium)Box(Part.Tape,.053f,-.090f,.476f,.016f,.118f,.243f);
                if(!near)return;
                Ring(Part.Ridge,-.183f,.040f,-.182f,.049f,can);
                Ring(Part.Black,-.182f,.049f,-.172f,.049f,can);
                Ring(Part.Steel,-.172f,.049f,-.170f,.046f,can);
                Ring(Part.Fibre,-.164f,.047f,-.164f,.050f,can);
                Ring(Part.Hood,-.164f,.05f,-.153f,.05f,can);
                Ring(Part.Steel,-.153f,.05f,-.152f,.047f,can);
                Ring(Part.Steel,-.149f,.0482f,-.146f,.0482f,can);
                Box(Part.Hood,0,-.054f,.614f,.089f,.119f,.009f,.003f);
                Box(Part.Black,-.0435f,-.109f,.466f,.005f,.094f,.121f,.009f);
                Box(Part.Olive,-.0465f,-.109f,.466f,.005f,.090f,.117f,.008f);
                Box(Part.Ridge,-.048f,-.133f,.578f,.004f,.032f,.077f,.008f);
                Box(Part.Hood,-.0505f,-.134f,.578f,.003f,.025f,.062f,.005f);
                Box(Part.Rubber,.002f,-.156f,.515f,.085f,.006f,.192f,.002f);
                Box(Part.Rubber,.002f,-.061f,.287f,.081f,.04f,.014f,.003f);
                // Angled hand grip, latch and its small recessed face.
                Box(Part.Fibre,0,-.122f,.207f,.039f,.064f,.012f,.005f,-11);
                Box(Part.Hood,0,-.126f,.245f,.034f,.086f,.009f,.004f,-9);
                Box(Part.Ridge,0,-.096f,.254f,.026f,.036f,.014f,.004f,19);
                Rib(Part.Black,0,-.077f,.270f,-.118f,.300f,.016f,.006f);
                Rib(Part.Hood,0,-.118f,.300f,-.123f,.249f,.016f,.005f);
                for(int s=-1;s<=1;s+=2){
                    Box(Part.Hood,.039f*s,-.065f,.234f,.007f,.039f,.055f,.009f,6);
                    Box(Part.Steel,.044f*s,-.069f,.226f,.005f,.010f,.044f,.004f,28);
                    PanelFastener(s*.047f,-.062f,.244f);
                    PanelFastener(s*.042f,-.057f,.267f);
                    PanelFastener(s*.039f,-.042f,.204f);
                }
                foreach(float y in new[]{-.068f,-.111f,-.149f})foreach(float z in new[]{.414f,.517f})
                    PanelFastener(-.0491f,y,z);
                foreach(float z in new[]{.543f,.609f})foreach(float y in new[]{-.118f,-.151f})
                    PanelFastener(-.0501f,y,z);
                foreach(float z in new[]{.295f,.39f,.429f,.513f,.603f})
                    PanelFastener(z>.4f?-.0416f:-.0396f,-.050f,z);
                Box(Part.Fibre,.042f,-.089f,.509f,.005f,.123f,.191f,.009f);
                foreach(float z in new[]{.363f,.585f}){
                    Box(Part.Hood,.047f,-.029f,z,.013f,.106f,.018f,.004f);
                    PanelFastener(.054f,-.068f,z);
                }
                Data(0,-.0419f,-.081f,.568f,.064f,.023f);
                Data(1,-.0401f,-.051f,.329f,.061f,.017f);
                Data(2,-.0496f,-.085f,.469f,.060f,.017f);
            }
            void Flap(){
                // The openings are real geometry and read through both sides.
                Box(Part.Hood,0,.002f,0,.010f,.014f,.25f);
                Box(Part.Olive,0,.018f,0,.005f,.019f,.244f);
                Box(Part.Olive,0,.116f,0,.005f,.021f,.244f);
                for(int i=0;i<7;i++)Box(Part.Olive,0,.0665f,-.105f+.035f*i,.005f,.079f,.023f);
                Box(Part.Olive,0,.0665f,-.119f,.005f,.079f,.006f);
                Box(Part.Olive,0,.0665f,.119f,.005f,.079f,.006f);
                Box(Part.Edge,0,.126f,0,.006f,.002f,.243f);
                foreach(float z in new[]{-.115f,.115f}){
                    Box(Part.Ridge,0,.008f,z,.013f,.02f,.022f,.003f);
                    PanelFastener(.0066f,.009f,z);PanelFastener(-.0066f,.009f,z);
                }
            }
            void Frame(){
                foreach(float z in new[]{-.108f,.108f})Box(Part.Hood,.0695f,0,z,.146f,.014f,.018f);
                foreach(float x in new[]{0f,.139f})Box(Part.Ridge,x,0,0,.011f,.011f,.244f);
                Box(Part.Hood,.0695f,0,0,.138f,.011f,.014f);
                for(int sign=-1;sign<=1;sign+=2){
                    int first=vertices.Count;
                    Rib(Part.Fibre,0,-.003f,0,-.136f,sign*.106f,.008f,.009f);
                    for(int i=first;i<vertices.Count;i++){
                        V p=vertices[i],n=normals[i];
                        vertices[i]=new V(-p.y,p.x,p.z);normals[i]=new V(-n.y,n.x,n.z);
                    }
                }
            }
            void Cover(){
                Box(Part.Ridge,.035f,0,0,.077f,.005f,.304f);
                Box(Part.Steel,.071f,0,0,.006f,.009f,.308f);
                Box(Part.Hood,.003f,0,0,.010f,.011f,.288f);
                foreach(float z in new[]{-.134f,.134f}){
                    Box(Part.Rubber,.033f,0,z,.065f,.008f,.007f);
                    Box(Part.Steel,0,0,z,.014f,.013f,.014f,.002f);
                }
            }
            void Aperture(float z,float radius,float thickness){
                float x=Eyepiece.x,y=Eyepiece.y;
                float inside=radius-thickness;
                int n=near?24:8;
                Strip(Part.Ridge,z-.003f,inside,z-.003f,radius,x,y,n);
                Strip(Part.Steel,z-.003f,radius,z+.003f,radius,x,y,n);
                Strip(Part.Ridge,z+.003f,radius,z+.003f,inside,x,y,n);
                Strip(Part.Black,z+.003f,inside,z-.003f,inside,x,y,n);
                Box(Part.Hood,(x+radius-.030f)*.5f,y,z,-.027f-x-radius,.008f,.012f,.002f);
            }
            void Optic(){
                // Low overhanging sight bridge with an open space underneath.
                // The projecting eyeguard is an edge, not a telescopic lens.
                Box(Part.Hood,-.003f,.044f,.206f,.063f,.056f,.079f,.01f);
                Box(Part.Steel,-.005f,.057f,.483f,.024f,.047f,.018f,.003f);
                Box(Part.Hood,-.005f,.083f,.331f,.061f,.015f,.288f,.004f);
                Box(Part.Fibre,-.007f,.112f,.347f,.059f,.015f,.314f,.005f);
                Box(Part.Hood,-.005f,.098f,.327f,.051f,.036f,.269f,.003f);
                Box(Part.Steel,-.019f,.090f,.175f,.066f,.033f,.059f,.006f,17);
                Box(Part.Black,-.025f,.116f,.175f,.064f,.039f,.049f,.008f);
                Box(Part.Hood,-.053f,.114f,.157f,.031f,.023f,.042f,.005f);
                if(medium){
                    Aperture(.159f,.0175f,.004f);
                    Aperture(.48f,.027f,.003f);
                    Shield(8);
                    Box(Part.Ridge,Eyepiece.x,.078f,.48f,.0023f,.031f,.004f);
                    Box(Part.Steel,.002f,.05f,.254f,.032f,.032f,.077f);
                }
                if(!near)return;
                Strip(Part.Black,.216f,0,.216f,.016f,.002f,.05f,12);
                Strip(Part.Steel,.216f,.016f,.292f,.016f,.002f,.05f,12);
                Strip(Part.Rubber,.292f,.016f,.293f,0,.002f,.05f,12);
                Strip(Part.Steel,.259f,.016f,.259f,.017f,.002f,.05f,12);
                Strip(Part.Ridge,.259f,.017f,.264f,.017f,.002f,.05f,12);
                Strip(Part.Steel,.264f,.017f,.264f,.016f,.002f,.05f,12);
                Box(Part.Rubber,-.005f,.038f,.481f,.057f,.016f,.034f,.006f);
                for(int s=-1;s<=1;s+=2){
                    float x=-.005f+.026f*s;
                    Box(Part.Hood,x,.081f,.333f,.007f,.012f,.278f);
                    Box(Part.Edge,x,.114f,.346f,.009f,.014f,.302f);
                    Rib(Part.Fibre,x,.083f,.190f,.106f,.252f,.004f,.003f);
                    Rib(Part.Fibre,x,.106f,.252f,.084f,.446f,.004f,.003f);
                    Rib(Part.Fibre,x,.083f,.252f,.106f,.446f,.004f,.003f);
                    Rib(Part.Fibre,x,.106f,.446f,.081f,.472f,.004f,.003f);
                    Box(Part.Fibre,x,.096f,.252f,.005f,.032f,.004f);
                    Rib(Part.Hood,x,.049f,.153f,.095f,.241f,.011f,.013f);
                    PanelFastener(-.005f+.036f*s,.069f,.188f);
                    PanelFastener(-.005f+.036f*s,.057f,.164f);
                    Box(Part.Hood,s*.026f,.089f,.481f,.008f,.040f,.008f);
                }
                Box(Part.Steel,-.008f,.122f,.338f,.048f,.005f,.264f,.002f);
                Box(Part.Steel,-.058f,.109f,.149f,.013f,.02f,.013f,.003f);
                PanelFastener(-.065f,.109f,.149f);
                Aperture(.159f,.0175f,.004f);
                Aperture(.48f,.027f,.003f);
                Box(Part.Ridge,Eyepiece.x,.078f,.48f,.0023f,.031f,.004f);
                Box(Part.Ink,Eyepiece.x,.092f,.48f,.003f,.003f,.0043f);
                Shield(16);
                Box(Part.Hood,-.019f,.032f,.272f,.044f,.018f,.027f,.003f);
                Box(Part.Steel,-.034f,.033f,.277f,.008f,.033f,.014f,.003f);
                Rib(Part.Alloy,-.035f,.052f,.268f,.006f,.293f,.002f,.002f);
                Rib(Part.Alloy,-.035f,.006f,.293f,.003f,.331f,.002f,.002f);
            }
            void Shield(int segments){
                // Clear shield rim behind the two open apertures.
                // Join each section of the rim to its neighbours so it has
                // thickness even when viewed along its edge.
                for(int j=0;j<=segments;j++){
                    float t=j*(PI/segments);
                    V p=new V(-.095f+.039f*Cos(t),.11f-.041f*Sin(t),.146f);
                    V radial=new V(.041f*Cos(t),-.039f*Sin(t),0).normalized;
                    int start=vertices.Count;
                    for(int i=0;i<4;i++){
                        float a=(i+.5f)*(PI/2);
                        V n=radial*Cos(a)+V.forward*Sin(a);
                        Point(p+.00205f*n,n,Part.Alloy,(float)j/segments,i/3f);
                        if(j==0)continue;
                        int u=start+i,v=start+(i+1)%4;
                        Tri(u-4,v-4,v);Tri(u-4,v,u);
                    }
                }
                Box(Part.Steel,-.095f,.110f,.146f,.080f,.003f,.003f);
            }
            internal Mesh Build(){
                Body();Stock();Optic();
                return Finish();
            }
            internal Mesh Fitting(int part){
                vertices.Clear();normals.Clear();uv.Clear();triangles.Clear();plates.Clear();
                if(part==0)Flap();else if(part==1)Frame();else Cover();
                return Finish(true);
            }
            internal Mesh MirrorPlates(){
                foreach(int i in plates){
                    var a=uv[i];var b=uv[i+2];
                    uv[i]=new UV(b.x,a.y);uv[i+1]=new UV(b.x,b.y);
                    uv[i+2]=new UV(a.x,b.y);uv[i+3]=new UV(a.x,a.y);
                }
                return Finish();
            }
            Mesh Finish(bool readable=false){
                var mesh=new Mesh{name=near?"Air guard detail":medium?"Air guard field":"Air guard outline",hideFlags=HideFlags.HideAndDontSave};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0,true);if(!readable)mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
