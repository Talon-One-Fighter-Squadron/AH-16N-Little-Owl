using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using UV=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N {
    // An original shoulder launcher. All positions are local to the carry
    // rig. +Z points out of the tube, +X toward the firing hand.
    internal static class JavelinArt {
        internal const float Muzzle=.595f, Rear=-.595f;
        internal static readonly V FiringHand=new V(.022f,-.251f,.225f);
        internal static readonly V SupportHand=new V(-.268f,-.247f,.225f);
        internal static readonly V Eyepiece=new V(-.183f,-.055f,.125f);
        static Mesh full,reflected,mid,far,lid;
        internal static void SetCover(Transform root,float draw){
            // The first child pivots at the low hinge. Leave both end poses
            // untouched once settled, even as the squad scans and reloads.
            float t=Clamp01((draw-.24f)/.43f);
            float angle=119*t*t*(3-2*t);
            var pivot=root.GetChild(0);
            var turn=Q.AngleAxis(angle,V.right);
            if(pivot.localRotation!=turn)pivot.localRotation=turn;
        }
        static Texture2D albedo,mask;
        static Material finish;
        static bool failed;
        internal static Transform Create(Transform parent,bool left){
            if(!parent||!Ready())return null;
            var root=new GameObject("Javelin"){layer=parent.gameObject.layer};
            root.transform.SetParent(parent,false);
            var group=root.AddComponent<LODGroup>();
            var cap=new GameObject("Objective cover"){layer=root.layer};
            cap.transform.SetParent(root.transform,false);
            cap.transform.localPosition=new V(Shape.Cx,Shape.Cy-Shape.Cr,Shape.Cz+.006f);
            cap.AddComponent<MeshFilter>().sharedMesh=lid;
            var cover=cap.AddComponent<MeshRenderer>();
            cover.sharedMaterial=finish;
            cover.allowOcclusionWhenDynamic=false;
            LOD Level(Mesh mesh,float height){
                var go=new GameObject(mesh.name){layer=root.layer};
                go.transform.SetParent(root.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();
                r.sharedMaterial=finish;
                r.shadowCastingMode=ShadowCastingMode.On;
                r.receiveShadows=true;
                r.allowOcclusionWhenDynamic=false;
                return new LOD(height,mesh==far?new Renderer[]{r}:new Renderer[]{r,cover});
            }
            // Keep the live objective cover in both usable sight tiers.
            // LODGroup accounts for camera zoom as well as quality bias.
            group.SetLODs(new[]{Level(left?reflected:full,.145f),Level(mid,.042f),Level(far,.0025f)});
            group.RecalculateBounds();
            return root.transform;
        }
        static bool Ready(){
            if(finish&&full&&reflected&&mid&&far&&lid)return true;
            if(failed)return false;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return false;
            Release();
            try{
                Paint();
                finish=new Material(shader){name="Owl AT laminate and optics",hideFlags=HideFlags.HideAndDontSave};
                finish.SetTexture("_BaseMap",albedo);
                finish.SetColor("_BaseColor",Color.white);
                finish.SetTexture("_MetallicGlossMap",mask);
                finish.SetTexture("_OcclusionMap",mask);
                finish.EnableKeyword("_METALLICSPECGLOSSMAP");
                finish.EnableKeyword("_OCCLUSIONMAP");
                finish.SetFloat("_Metallic",1);
                finish.SetFloat("_Smoothness",1);
                finish.SetFloat("_OcclusionStrength",.74f);
                var high=new Shape(2);
                full=high.MeshFor(false);
                reflected=high.MeshFor(true);
                mid=new Shape(1).MeshFor(false);
                far=new Shape(0).MeshFor(false);
                lid=new Shape(3).MeshFor(false);
                return true;
            }catch(Exception ex){
                Release();failed=true;
                LittleOwl.Log.LogWarning("AT launcher artwork unavailable: "+ex.Message);
                return false;
            }
        }
        internal static void Release(){
            if(full)U.Destroy(full);
            if(reflected)U.Destroy(reflected);
            if(mid)U.Destroy(mid);
            if(far)U.Destroy(far);
            if(lid)U.Destroy(lid);
            if(albedo)U.Destroy(albedo);
            if(mask)U.Destroy(mask);
            if(finish)U.Destroy(finish);
            full=reflected=mid=far=lid=null;
            albedo=mask=null;finish=null;failed=false;
        }
        const int W=1024,H=512;
        enum P { Shell,Green,Channel,Edge,Rubber,Grip,Graphite,Black,Steel,Alloy,Tape,Ochre,Glass,Coating,Cavity,Slate }
        static Texture2D Sheet(bool linear){
            return new Texture2D(W,H,TextureFormat.RGBA32,true,linear){
                name=linear?"Owl AT finish":"Owl AT paint",
                hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,anisoLevel=4
            };
        }
        static void Paint(){
            // Borrow the texture's mip-zero storage only until Apply.
            albedo=Sheet(false);mask=Sheet(true);
            var col=albedo.GetPixelData<Color32>(0);var pbr=mask.GetPixelData<Color32>(0);
            int[] rgb={0x364639,0x374435,0x25342b,0x556354,0x252424,0x323132,0x303233,0x1b1d1e,
                       0x474c56,0x818588,0x686969,0xcca839,0x162935,0x51112e,0x090c10,0x50504d};
            byte[] alloy={8,12,17,27,0,0,44,21,92,118,8,3,217,157,3,0};
            byte[] spec={113,93,72,93,42,71,78,60,98,127,43,86,241,215,26,39};
            uint rng=0x48eca3u;
            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                int i=y*W+x;
                int k=y<256?0:x/128+8*((y-256)/128);
                if(y>=256){
                    if(k==0)k=(int)P.Cavity;
                    else if(k==14)k=(int)P.Slate;
                }
                rng=unchecked(rng*1664525u+1013904223u);
                uint hash=unchecked((rng^(rng>>16))*0x21f0aaadu);
                hash=unchecked((hash^(hash>>15))*0x735a2d97u);
                int grain=(int)(hash>>28)-8,occlusion=255;
                if(y<256){
                    // Subtle crossed filament grain, pressure marks at the
                    // retaining cuffs, and edge abrasion beneath the overwrap.
                    grain+=((x+y*2)&3)+((x-y*2)&3)-3;
                    int edge=Min(Min(Abs(x-88),Abs(x-438)),Min(Abs(x-619),Abs(x-958)));
                    if(edge<14){occlusion=161+edge*6;grain+=edge==3?14:-5;}
                    if((hash&511)<4)grain+=25;
                    if((hash&127)<3&&x>786)grain+=28;
                    grain+=((y+2)%39==0&&x>344&&x<602)?-3:0;
                }else if(k==15){
                    // Pressed open-cell foam. Tiny dark pores, broader chunks
                    // and lit rims vary the specular response at close range.
                    uint cells=unchecked((uint)((x/3)*1537237+(y/3)*7583221)*0x9e3779b9u);
                    cells=unchecked((cells^(cells>>15))*0x967a889bu);
                    grain=grain*2+(int)(cells>>29)-4;
                    if((hash&63)<7){grain-=14;occlusion=203;}
                    if((hash&63)==8)grain+=8;
                }else if(k==4||k==5){
                    grain+=((x+2*y)&3)-2;
                }else if(k==12||k==13){
                    grain=grain/4+((x&127)+(y&127)-128)/10;
                }else if(k==14)grain/=2;
                int c=rgb[k];
                col[i]=new Color32((byte)((c>>16)+grain),(byte)(((c>>8)&255)+grain),(byte)((c&255)+grain),255);
                pbr[i]=new Color32(alloy[k],(byte)occlusion,0,(byte)Max(0,Min(255,spec[k]+grain)));
            }
            // Small monochrome inventory plates. Keep type crisp and only
            // resolve it at close range. The two sides read the same way.
            string keys="JA VELINOHW-16T";
            int[] glyph={
                0x1f020202,0x0e11111f,0,0x11111111,0x1f10101e,0x10101010,0x1f040404,0x11191915,
                0x0e111111,0x1111111f,0x11111115,0x0000001f,0x040c0404,0x0e10101e,0x1f040404};
            int[] lower={
                0x12120c,0x111111,0,0x110a04,0x10101f,0x10101f,0x04041f,0x131311,
                0x11110e,0x111111,0x15150a,0,0x04041f,0x11110e,0x040404};
            for(int id=0;id<2;id++){
                int left=8+id*192;
                for(int y=0;y<32;y++)for(int x=0;x<168;x++){
                    int i=(260+y)*W+left+x;
                    int grey=id==0?177:107;
                    if(x<2||x>=166||y<2||y>=30)grey-=38;
                    if(x>104&&x<160&&y>4&&y<27&&x%6!=0&&x%7!=0)grey=44;
                    if(y>4&&y<11&&x>7&&x<98&&x%11!=0&&y%3==0)grey=59;
                    col[i]=new Color32((byte)grey,(byte)grey,(byte)(grey-7),255);
                    pbr[i]=new Color32(5,255,0,62);
                }
                string line=id==0?"JAVELIN":"AH-16N";
                for(int j=0;j<line.Length;j++){
                    int g=keys.IndexOf(line[j]);
                    for(int y=0;y<7;y++){
                        int bits=y<4?glyph[g]>>(24-8*y):lower[g]>>(48-8*y);
                        for(int x=0;x<5;x++)if((bits&(16>>x))!=0){
                            int i=(285-2*y)*W+left+9+12*j+2*x;
                            col[i]=col[i+1]=col[i-W]=col[i-W+1]=new Color32(38,39,34,255);
                        }
                    }
                }
            }
            albedo.Apply(true,true);mask.Apply(true,true);
        }
        sealed class Shape {
            readonly List<V> points,normals;
            readonly List<int> faces;
            readonly List<UV> uv;
            readonly List<int> labels=new List<int>(4);
            readonly int level,sides;
            bool near=>level==2;
            bool simple=>level==0;
            internal Shape(int lod){
                level=lod;sides=near?32:simple?8:16;
                // Capacity counts vertices, including UV/normal splits.
                int size=near?14400:simple?576:lod==3?464:3456;
                points=new List<V>(size);normals=new List<V>(size);uv=new List<UV>(size);
                faces=new List<int>(size*9/4);
                if(lod==3)Cover();else { Tube();Optics();Controls(); }
            }
            void Point(V p,V n,P k,float u,float v){
                points.Add(p);normals.Add(n);
                int tile=k==P.Cavity?0:(int)k;
                uv.Add(k==P.Shell?new UV(.5f+p.z*.86f,(8+240*v)/H):
                    new UV(((tile%8)*128+23+82*u)/W,(302+(tile/8)*128+69*v)/H));
            }
            void Tri(int a,int b,int c){
                faces.Add(a);faces.Add(b);faces.Add(c);
            }
            // An open lathed strip. Reverse the profile along Z to recess
            // the bore, the rubber eyeguard or the front optical windows.
            void Strip(P p,float a,float ra,float b,float rb,float x=0,float y=0,int segments=0){
                int n=segments>0?segments:sides;
                float dz=b-a,dr=rb-ra,inv=1f/Sqrt(dz*dz+dr*dr);
                V c=new V(x,y,a),end=new V(x,y,b);
                for(int j=0;j<=n;j++){
                    float v=(float)j/n,t=j==n?0:v*PI*2;
                    V radial=new V(Sin(t),-Cos(t),0);
                    V normal=(dz*radial-dr*V.forward)*inv;
                    int i=points.Count;
                    Point(c+radial*ra,normal,p,0,v);
                    Point(end+radial*rb,normal,p,1,v);
                    if(j==0)continue;
                    if(ra>0)Tri(i-2,i,i+1);
                    if(rb>0)Tri(i-2,i+1,i-1);
                }
            }
            void Band(float z,float radius,float width,P p,float under=.083f){
                float a=z-width*.5f,b=z+width*.5f;
                Strip(p,a,under,a,radius);
                Strip(p,a,radius,b,radius);
                Strip(p,b,radius,b,under);
            }
            void Block(P p,float cx,float cy,float cz,float width,float height,float length,float bevel=0,float tilt=0){
                int first=points.Count;
                V c=new V(cx,cy,cz);
                float w=.5f*width,h=.5f*height,l=.5f*length;
                var rot=tilt==0?Q.identity:Q.AngleAxis(tilt,V.right);
                float r=simple||(level==1&&bevel<.006f)?0:Min(bevel,.86f*Min(w,h));
                int corners=r>0?8:4;
                V Rim(int j){
                    if(corners==4)return new V((j==0||j==3)?-w:w,j<2?-h:h,0);
                    switch(j){
                        case 0:return new V(-w+r,-h,0);
                        case 1:return new V(w-r,-h,0);
                        case 2:return new V(w,-h+r,0);
                        case 3:return new V(w,h-r,0);
                        case 4:return new V(w-r,h,0);
                        case 5:return new V(-w+r,h,0);
                        case 6:return new V(-w,h-r,0);
                        default:return new V(-w,-h+r,0);
                    }
                }
                V f=rot*V.forward;
                for(int j=0;j<corners;j++){
                    V a=rot*Rim(j),b=rot*Rim((j+1)%corners);
                    V normal=V.Cross(b-a,f).normalized;
                    int at=points.Count;
                    Point(c+a-f*l,normal,p,0,0);Point(c+b-f*l,normal,p,0,1);
                    Point(c+b+f*l,normal,p,1,1);Point(c+a+f*l,normal,p,1,0);
                    Tri(at,at+1,at+2);Tri(at,at+2,at+3);
                }
                for(int sign=-1;sign<=1;sign+=2){
                    int at=points.Count;
                    for(int j=0;j<corners;j++){
                        V d=Rim(sign>0?j:corners-1-j);
                        Point(c+sign*l*f+rot*d,sign*f,p,.5f+.5f*d.x/w,.5f+.5f*d.y/h);
                        if(j>=2)Tri(at,at+j-1,at+j);
                    }
                }
                if(p==P.Slate){
                    // Uniform pore size across faces and rim bevels.
                    for(int i=first;i<points.Count;i++){
                        V n=normals[i],d=points[i]-c;
                        bool end=Abs(n.z)>.9f;
                        float u=end?d.x:d.z;
                        float v=end?d.y:d.y*n.x-d.x*n.y;
                        float wide=end?w:l;
                        float tall=end?h:Abs(n.x)*h+Abs(n.y)*w;
                        if(tall>wide){(u,v)=(v,u);(wide,tall)=(tall,wide);}
                        uv[i]=new UV((896+u*Min(1180,119/wide))/W,(448+v*Min(1180,58/Max(tall,.001f)))/H);
                    }
                }
            }
            void Bolt(float x,float y,float z,int sign,float radius=.003f){
                V c=new V(x,y,z),n=V.right*sign;
                int at=points.Count;
                Point(c+n*.0009f,n,P.Steel,.5f,.5f);
                for(int j=0;j<6;j++){
                    var t=j*PI/3;
                    V d=new V(0,Cos(t),sign*Sin(t));
                    Point(c+d*radius,n,P.Alloy,.5f+.48f*d.z,.5f+.48f*d.y);
                    Tri(at,at+1+j,at+1+(j+1)%6);
                }
            }
            void Plate(int id,float x,float y,float z,float width,float height,int sign){
                int i=points.Count;
                labels.Add(i);
                for(int j=0;j<4;j++){
                    float u=(j==1||j==2)?1f:0f,v=j>=2?1:0;
                    points.Add(new V(x,y+(v-.5f)*height,z+sign*(u-.5f)*width));
                    normals.Add(V.right*sign);
                    uv.Add(new UV((9+192*id+166*u)/W,(261+30*v)/H));
                }
                Tri(i,i+2,i+1);Tri(i,i+3,i+2);
            }
            internal Mesh MeshFor(bool flip){
                // Only the texture plates need correction on the port copy.
                if(flip)foreach(int i in labels){
                    var a=uv[i];var b=uv[i+2];
                    uv[i]=new UV(b.x,a.y);uv[i+1]=a;
                    uv[i+2]=new UV(a.x,b.y);uv[i+3]=b;
                }
                var m=new Mesh{name=level==3?"Javelin cover":near?"Javelin detail":simple?"Javelin outline":"Javelin field",hideFlags=HideFlags.HideAndDontSave};
                m.SetVertices(points);m.SetNormals(normals);m.SetUVs(0,uv);
                m.SetTriangles(faces,0,true);m.UploadMeshData(true);
                return m;
            }
            void Tube(){
                // The fore ring loses its removable cover for firing. The
                // opposite end retains the much deeper rounded rubber boot.
                if(simple){
                    Strip(P.Rubber,Rear,.072f,Rear,.128f);
                    Strip(P.Rubber,Rear,.128f,-.469f,.118f);
                    Strip(P.Rubber,-.469f,.118f,-.460f,.084f);
                }else{
                    Strip(P.Graphite,Rear,.072f,Rear,.085f);
                    Strip(P.Black,Rear,.085f,-.588f,.091f);
                    Strip(P.Rubber,-.588f,.091f,-.591f,.119f);
                    Strip(P.Grip,-.591f,.119f,-.581f,.132f);
                    Strip(P.Rubber,-.581f,.132f,-.566f,.137f);
                    Strip(P.Rubber,-.566f,.137f,-.521f,.137f);
                    Strip(P.Rubber,-.521f,.137f,-.493f,.130f);
                    Strip(P.Grip,-.493f,.130f,-.474f,.115f);
                    Strip(P.Rubber,-.474f,.115f,-.462f,.095f);
                    Strip(P.Black,-.462f,.095f,-.46f,.084f);
                }
                Strip(P.Shell,-.46f,.084f,-.351f,.084f);
                Strip(P.Ochre,-.351f,.084f,-.307f,.084f);
                if(simple){
                    // Preserve the coloured band, open bore and bright lip.
                    Strip(P.Shell,-.307f,.084f,.58f,.081f);
                    Strip(P.Alloy,.58f,.081f,Muzzle,.0795f);
                    Strip(P.Alloy,Muzzle,.0795f,Muzzle,.072f);
                    Strip(P.Cavity,Muzzle,.072f,Rear,.072f);
                    Block(P.Graphite,0,-.091f,.003f,.103f,.038f,.289f);
                    return;
                }
                Strip(P.Shell,-.307f,.084f,.493f,.081f);
                Strip(P.Shell,.493f,.081f,.577f,.080f);
                Strip(P.Channel,.577f,.080f,.580f,.081f);
                Strip(P.Alloy,.580f,.081f,.592f,.081f);
                Strip(P.Alloy,.592f,.081f,Muzzle,.0795f);
                Strip(P.Alloy,Muzzle,.0795f,Muzzle,.073f);
                Strip(P.Steel,Muzzle,.073f,Muzzle-.005f,.072f);
                for(int j=0;j<3;j++){
                    int start=points.Count;
                    Block(P.Alloy,0,.083f,.586f,.049f,.015f,.016f,.003f);
                    if(near){
                        Block(P.Steel,0,.0905f,.586f,.037f,.002f,.011f);
                        Strip(P.Black,.5935f,.0028f,.5944f,0,0,.085f,8);
                    }
                    Rotate(start,Q.AngleAxis(18+j*120,V.forward),V.zero);
                }
                // Both ends are open. Inner faces have their own winding
                // and sit below the machined lip in every level of detail.
                Strip(P.Cavity,Muzzle-.005f,.072f,Rear,.072f);
                Block(P.Graphite,0,-.087f,.003f,.103f,.028f,.289f,.014f);
                Block(P.Rubber,0,-.101f,.003f,.099f,.019f,.277f,.008f);
                Band(-.448f,.088f,.016f,P.Channel);
                Band(-.071f,.087f,.015f,P.Green);
                Band(.105f,.088f,.016f,P.Channel);

                // Moulded longitudinal channels on the outside of the shell.
                Block(P.Green,.081f,.012f,-.048f,.010f,.035f,.518f,.003f);
                Block(P.Ochre,.081f,.012f,-.329f,.010f,.035f,.044f,.003f);
                Block(P.Green,.080f,.012f,-.400f,.012f,.035f,.098f,.003f);
                Block(P.Green,-.080f,.010f,-.169f,.010f,.025f,.487f,.002f);
                if(!near)return;
                Band(-.555f,.1379f,.004f,P.Grip,.136f);
                Band(-.467f,.110f,.004f,P.Rubber,.099f);
                Band(-.412f,.085f,.004f,P.Edge);
                Band(-.351f,.0845f,.002f,P.Channel);
                Band(-.307f,.0845f,.002f,P.Channel);
                Band(-.064f,.0876f,.004f,P.Channel);
                Band(.098f,.087f,.003f,P.Steel);
                Band(.109f,.0885f,.004f,P.Green);
                Strip(P.Steel,.575f,.0713f,.564f,.0713f);
                Strip(P.Graphite,.564f,.0713f,.563f,.072f);
                Strip(P.Steel,.576f,.072f,.575f,.0713f);
                foreach(float z in new[]{-.293f,-.202f,-.104f,.061f,.129f})Bolt(.088f,.012f,z,1,.0028f);
                foreach(float z in new[]{-.248f,-.032f,.186f}){
                    Block(P.Green,.071f,-.043f,z,.010f,.028f,.054f,.004f);
                    Block(P.Channel,.077f,-.045f,z,.004f,.022f,.029f,.002f);
                    Bolt(.0792f,-.044f,z,1);
                }
                Block(P.Green,.078f,-.024f,.318f,.008f,.036f,.137f,.004f);
                Plate(0,.0822f,-.024f,.318f,.100f,.019f,1);
                foreach(float z in new[]{.258f,.378f})Bolt(.0823f,-.024f,z,1);
                foreach(float z in new[]{-.128f,-.040f,.042f,.128f})
                    Block(P.Grip,0,-.111f,z,.081f,.004f,.009f,.001f);
                for(int j=0;j<4;j++){
                    int start=points.Count;
                    Strip(P.Steel,.535f,.005f,.536f,0,0,.081f,8);
                    Block(P.Steel,0,.080f,.537f,.007f,.005f,.007f,.002f);
                    Rotate(start,Q.AngleAxis(46+j*90,V.forward),V.zero);
                }
            }
            internal const float Cx=-.102f,Cy=-.156f,Cr=.068f,Cz=.486f;
            void Rotate(int first,Q rotation,V center){
                for(int i=first;i<points.Count;i++){
                    points[i]=center+rotation*points[i];
                    normals[i]=rotation*normals[i];
                }
            }
            void Cover(){
                const int n=24;
                void Lip(P p,float a,float r,float b,float s)=>Strip(p,a,r,b,s,0,Cr,n);
                Lip(P.Black,.003f,0,.003f,.059f);
                Lip(P.Black,.003f,.059f,-.004f,.061f);
                Lip(P.Graphite,-.004f,.061f,-.004f,.065f);
                int rim=points.Count;
                Lip(P.Slate,-.004f,.065f,-.002f,.071f);
                Lip(P.Slate,-.002f,.071f,.026f,.071f);
                Lip(P.Slate,.026f,.071f,.031f,.066f);
                Lip(P.Slate,.031f,.066f,.031f,0);
                for(int i=rim;i<points.Count;i++){
                    V p=points[i];int k=(i-rim)%(2*(n+1));
                    uv[i]=i-rim<6*(n+1)
                        ?new UV((774+244f*(k/2)/n)/W,(415+1130*p.z)/H)
                        :new UV((896+810*p.x)/W,(448+810*(p.y-Cr))/H);
                }
                Block(P.Black,0,.003f,.007f,.031f,.014f,.022f,.003f);
                Block(P.Rubber,0,.136f,.007f,.020f,.015f,.016f,.004f);
            }
            void Window(float x,float y,float z,float radius,bool primary,bool red=false){
                int n=near?(primary?32:16):12;
                void Lip(P p,float a,float r,float b,float s)=>Strip(p,z+a*radius,r*radius,z+b*radius,s*radius,x,y,n);
                Lip(P.Black,-.67f,.89f,-.26f,1);
                Lip(P.Graphite,-.26f,1,-.05f,1);
                Lip(P.Steel,-.05f,1,0,.97f);
                Lip(P.Graphite,0,.97f,0,.88f);
                Lip(P.Black,0,.88f,-.1f,.86f);
                if(near){
                    Lip(P.Steel,-.1f,.86f,-.1f,.82f);
                    Lip(P.Cavity,-.1f,.82f,-.17f,.79f);
                    Lip(P.Black,-.17f,.79f,-.17f,.77f);
                }
                float depth=near?-.17f:-.10f;
                float r=near?.77f:.86f;
                int rings=near?(primary?6:3):1;
                for(int j=0;j<rings;j++){
                    float a=1f-(float)j/rings,b=1f-(float)(j+1)/rings;
                    int first=points.Count;
                    Lip(red?P.Coating:P.Glass,depth+.135f*(1-a*a),r*a,depth+.135f*(1-b*b),r*b);
                    for(int i=first;i<points.Count;i++){
                        V d=points[i]-new V(x,y,z);
                        normals[i]=new V(d.x,d.y,2.14f*radius).normalized;
                        // Continuous planar layup keeps the coating uniform across lens rings.
                        uv[i]=new UV(((red?704:576)+48*d.x/radius)/W,(448+48*d.y/radius)/H);
                    }
                }
                if(!near||!primary)return;
                for(int j=0;j<32;j++){
                    int start=points.Count;
                    Block(P.Graphite,0,radius,-.16f*radius,.003f,.002f,.012f);
                    Rotate(start,Q.AngleAxis(j*11.25f,V.forward),new V(x,y,z));
                }
                Block(P.Black,x+.063f,y-.008f,z-.002f,.010f,.023f,.014f,.003f);
            }
            void Optics(){
                // The asymmetric casting wraps below the tube, with the
                // large objective midway between the tube and the operator.
                if(simple){
                    // At ~22 px (1080p), keep the outline and lens glint.
                    Block(P.Black,-.110f,-.133f,.317f,.323f,.102f,.175f);
                    Block(P.Graphite,-.166f,-.092f,.326f,.169f,.161f,.168f);
                    Block(P.Slate,-.261f,-.075f,.316f,.118f,.172f,.199f);
                    Block(P.Slate,.021f,-.141f,.343f,.091f,.105f,.146f);
                    Block(P.Graphite,-.113f,-.225f,.315f,.156f,.101f,.161f);
                    Strip(P.Black,.386f,.068f,Cz,.062f,Cx,Cy);
                    Strip(P.Glass,Cz,.062f,Cz+.003f,0,Cx,Cy);
                    Strip(P.Black,Eyepiece.z,.041f,.246f,.044f,Eyepiece.x,Eyepiece.y,6);
                    Strip(P.Glass,Eyepiece.z,0,Eyepiece.z,.041f,Eyepiece.x,Eyepiece.y,6);
                    return;
                }
                Block(P.Black,-.110f,-.133f,.317f,.323f,.102f,.175f,.012f);
                Block(P.Graphite,-.166f,-.092f,.326f,.169f,.161f,.168f,.013f);
                Block(P.Rubber,-.240f,-.106f,.312f,.139f,.132f,.151f,.015f);
                Block(P.Slate,-.277f,-.074f,.257f,.086f,.172f,.080f,.013f);
                Block(P.Slate,-.198f,.004f,.320f,.242f,.021f,.190f,.010f);
                Block(P.Slate,-.261f,-.116f,.350f,.116f,.055f,.133f,.010f);
                Block(P.Slate,-.282f,-.150f,.322f,.077f,.057f,.058f,.007f);
                Block(P.Slate,.021f,-.141f,.343f,.091f,.105f,.146f,.019f);
                Block(P.Graphite,-.113f,-.216f,.315f,.151f,.072f,.151f,.013f);
                Block(P.Slate,-.110f,-.259f,.345f,.156f,.034f,.106f,.014f);
                Strip(P.Black,.386f,.068f,.454f,.060f,Cx,Cy,near?28:12);
                Window(Cx,Cy,Cz,Cr,true);
                Block(P.Black,-.134f,-.068f,.404f,.103f,.064f,.035f,.008f);
                Window(-.168f,-.058f,.438f,.024f,false,true);
                Block(P.Black,-.211f,-.050f,.369f,.075f,.088f,.097f,.016f);
                Block(P.Graphite,-.211f,-.050f,.416f,.045f,.059f,.006f,.004f);
                Block(P.Steel,-.196f,-.140f,.422f,.043f,.085f,.030f,.007f);
                Block(P.Black,Cx,Cy-Cr,.467f,.031f,.024f,.055f,.005f);
                float x=Eyepiece.x,y=Eyepiece.y;
                int n=near?20:12;
                void Eye(P p,float a,float ra,float b,float rb)=>Strip(p,a,ra,b,rb,x,y,n);
                Eye(P.Rubber,Eyepiece.z,.028f,Eyepiece.z,.041f);
                Eye(P.Grip,.125f,.041f,.132f,.043f);
                Eye(P.Black,.132f,.043f,.161f,.029f);
                Eye(P.Graphite,.161f,.029f,.188f,.037f);
                Eye(P.Steel,.188f,.037f,.194f,.039f);
                Eye(P.Graphite,.194f,.039f,.246f,.044f);
                Eye(P.Cavity,.154f,.023f,Eyepiece.z,.028f);
                Eye(P.Glass,.151f,0,.154f,.023f);
                if(!near){
                    // Keep the two hanging sockets and upper latch in profile.
                    foreach(float xx in new[]{-.256f,-.281f}){
                        float yy=xx<-.27f?-.224f:-.194f;
                        Block(P.Grip,xx,yy+.038f,.400f,.006f,.070f,.005f);
                        Block(P.Graphite,xx,yy,.400f,.018f,.032f,.007f);
                    }
                    Block(P.Graphite,-.179f,.010f,.386f,.091f,.022f,.043f);
                    Block(P.Black,-.178f,.028f,.384f,.064f,.017f,.032f);
                    Block(P.Steel,-.268f,-.055f,.406f,.063f,.068f,.028f);
                    Strip(P.Glass,.420f,.018f,.429f,0,-.267f,-.055f,8);
                    Block(P.Steel,-.239f,-.177f,.393f,.020f,.038f,.015f);
                    return;
                }
                Eye(P.Rubber,.146f,.034f,.149f,.038f);
                Eye(P.Grip,.149f,.038f,.152f,.034f);
                Eye(P.Black,.165f,.029f,.167f,.034f);
                Eye(P.Graphite,.167f,.034f,.179f,.034f);
                Eye(P.Steel,.179f,.034f,.181f,.031f);
                // Protective cheek, recessed cylindrical sight and lower rails.
                Block(P.Black,-.264f,-.050f,.364f,.061f,.069f,.092f,.013f);
                Strip(P.Graphite,.274f,.034f,.361f,.034f,-.273f,-.048f,16);
                Strip(P.Black,.361f,.034f,.370f,.028f,-.273f,-.048f,16);
                Strip(P.Grip,.370f,.028f,.411f,.028f,-.273f,-.048f,16);
                Strip(P.Black,.411f,.028f,.411f,0,-.273f,-.048f,16);
                Block(P.Steel,-.268f,-.055f,.414f,.063f,.068f,.012f,.012f);
                Window(-.267f,-.055f,.429f,.019f,false);
                Block(P.Black,-.310f,-.056f,.320f,.016f,.030f,.039f,.006f);
                Bolt(-.318f,-.054f,.322f,-1,.004f);
                Block(P.Graphite,-.293f,-.075f,.343f,.041f,.010f,.086f,.004f);
                Block(P.Tape,-.203f,-.007f,.397f,.236f,.005f,.043f,.002f);
                // Raised rolled hem around the side of the protective pad.
                Block(P.Slate,-.309f,-.077f,.268f,.030f,.161f,.067f,.013f);
                Block(P.Slate,-.299f,-.113f,.350f,.042f,.063f,.130f,.012f);
                Block(P.Graphite,-.196f,-.009f,.407f,.025f,.035f,.018f,.006f);
                Block(P.Alloy,-.197f,.013f,.417f,.023f,.004f,.005f,.002f);
                for(int j=0;j<=10;j++){
                    int link=points.Count;
                    Block(P.Alloy,0,-.011f,0,.0037f,.0025f,.0025f,.0007f);
                    Rotate(link,Q.AngleAxis(j*18-90,V.forward),new V(-.197f,.013f,.419f));
                }
                Block(P.Tape,-.320f,-.066f,.256f,.003f,.109f,.004f,.001f);
                Block(P.Tape,-.315f,-.084f,.354f,.014f,.007f,.117f,.003f);
                Block(P.Graphite,-.312f,-.021f,.337f,.017f,.029f,.073f,.006f);
                Block(P.Graphite,-.237f,-.174f,.384f,.032f,.064f,.017f,.007f);
                for(int i=0;i<7;i++)
                    Block(P.Steel,-.239f,-.195f+i*.006f,.396f,.020f,.002f,.012f,.001f);
                for(int i=0;i<8;i++)
                    Block(P.Steel,-.216f+i*.0055f,-.140f,.440f,.0022f,.080f,.012f,.001f);
                Block(P.Alloy,-.201f,-.184f,.420f,.024f,.006f,.020f,.002f);
                // Two lanyard-free rubber connector covers and hinge pin.
                foreach(float xx in new[]{-.256f,-.281f}){
                    float yy=xx<-.27f?-.224f:-.194f;
                    Block(P.Grip,xx,yy+.038f,.400f,.006f,.070f,.005f,.002f);
                    Block(P.Graphite,xx,yy,.400f,.018f,.032f,.007f,.005f);
                    for(int i=0;i<4;i++)Block(P.Steel,xx,yy-.009f+i*.006f,.404f,.014f,.0018f,.002f);
                }
                foreach(float xx in new[]{-.245f,-.288f,-.138f,-.195f}){
                    foreach(float yy in new[]{-.076f,-.033f}){
                        float zz=xx<-.21f?.420f:.422f;
                        Strip(P.Alloy,zz,.0025f,zz+.002f,.0025f,xx,yy,6);
                        Strip(P.Steel,zz+.002f,.0025f,zz+.002f,0,xx,yy,6);
                    }
                }
                Block(P.Tape,-.191f,-.056f,.420f,.008f,.046f,.010f,.003f);
                Block(P.Steel,-.165f,-.086f,.437f,.019f,.018f,.023f,.002f);
                int at=points.Count;
                Strip(P.Tape,0,.022f,.004f,.022f,0,0,14);
                Strip(P.Graphite,.004f,.022f,.004f,0,0,0,14);
                Strip(P.Rubber,0,0,0,.022f,0,0,14);
                Rotate(at,Q.AngleAxis(-60,V.right),new V(-.165f,-.092f,.454f));
                // The CLU battery and its retaining latch are below the sight.
                Block(P.Steel,-.130f,-.214f,.396f,.037f,.050f,.012f,.004f);
                Block(P.Black,-.130f,-.216f,.402f,.023f,.032f,.004f,.002f);
                Block(P.Steel,-.069f,-.214f,.396f,.037f,.050f,.012f,.004f);
                Block(P.Black,-.069f,-.216f,.402f,.023f,.032f,.004f,.002f);
                Block(P.Black,-.033f,-.209f,.311f,.009f,.057f,.096f,.003f);
                Plate(1,-.0284f,-.209f,.311f,.075f,.014f,1);
                Block(P.Graphite,-.179f,.010f,.386f,.091f,.022f,.043f,.005f);
                Block(P.Steel,-.178f,.023f,.384f,.067f,.008f,.032f,.003f);
                Block(P.Black,-.178f,.029f,.384f,.044f,.007f,.027f,.002f);
                for(int j=0;j<3;j++)Block(P.Grip,-.164f-j*.014f,.034f,.384f,.005f,.005f,.021f,.002f);
            }
            void Controls(){
                // The load-bearing bridge ties both handles to the sight
                // body. Their axes pass through the exact IK contact points.
                Block(P.Black,-.123f,-.167f,.242f,.339f,.043f,.083f,.009f);
                Block(P.Graphite,.012f,-.142f,.268f,.083f,.079f,.113f,.016f);
                foreach(var mount in new[]{FiringHand,SupportHand}){
                    float x=mount.x,y=mount.y,z=mount.z;
                    int s=x>0?1:-1;
                    Block(P.Graphite,x,y+.058f,z-.004f,.057f,.063f,.069f,.012f,-6);
                    Block(P.Rubber,x,y,z,.041f,.137f,.044f,.010f,-6);
                    Block(P.Black,x,y-.069f,z+.007f,.050f,.016f,.054f,.005f,-6);
                    if(simple)continue;
                    Block(P.Graphite,x,y+.038f,z+.006f,.046f,.031f,.057f,.008f,-6);
                    Block(P.Steel,x,y-.058f,z+.006f,.045f,.006f,.048f,.002f,-6);
                    Block(P.Black,x,y+.027f,z+.028f,.020f,.028f,.012f,.003f,-12);
                    if(!near){
                        Block(P.Rubber,x,y+.075f,z-.047f,.046f,.029f,.026f);
                        continue;
                    }
                    Block(P.Rubber,x,y+.075f,z-.042f,.046f,.029f,.017f,.006f);
                    Block(P.Graphite,x,y+.076f,z-.051f,.030f,.022f,.005f,.005f);
                    Block(P.Grip,x,y+.066f,z-.015f,.037f,.011f,.025f,.003f);
                    Block(P.Grip,x+.008f*s,y+.071f,z-.057f,.010f,.010f,.007f,.003f);
                    Block(P.Grip,x-.007f*s,y+.078f,z-.057f,.010f,.010f,.007f,.003f);
                    Block(P.Black,x,y+.053f,z-.030f,.018f,.023f,.012f,.003f);
                    Block(P.Steel,x,y+.093f,z-.008f,.012f,.014f,.020f,.004f);
                    for(int i=0;i<6;i++){
                        float rel=-.044f+.010f*i;
                        Block(P.Grip,x,y+rel,z-.1f*rel,.043f,.004f,.046f,.0015f,-6);
                    }
                    foreach(float dz in new[]{-.018f,.012f})
                        Bolt(x+.0287f*s,y+.053f,z+dz,s);
                    Bolt(x+.0252f*s,y-.069f,z+.007f,s,.0025f);
                }
            }
        }
    }
}
