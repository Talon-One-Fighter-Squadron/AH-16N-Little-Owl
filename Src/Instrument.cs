using System;
using UnityEngine;
namespace AH16N {
    internal sealed partial class Instrument:IDisposable {
        public readonly int width,height;
        public Texture2D Texture=>tex;
        public static readonly Color32 black=RGB(4,12,15), dim=RGB(63,115,117), ice=RGB(132,220,235),
            green=RGB(105,249,159), white=RGB(230,248,240), amber=RGB(255,194,57), red=RGB(255,72,48),
            steel=RGB(18,47,55), sky=RGB(21,85,141), earth=RGB(117,68,38);
        public static Color32 RGB(byte r,byte g,byte b)=>new Color32(r,g,b,255);
        readonly MeshRenderer screen;
        readonly Texture2D tex;
        readonly Color32[] pixels;
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        static readonly int map=Shader.PropertyToID("_BaseMap"), tint=Shader.PropertyToID("_BaseColor"),
             feed=Shader.PropertyToID("_Feed"), window=Shader.PropertyToID("_Window"), region=Shader.PropertyToID("_Region");
        Texture video;
        Vector4 frame,uv;
        public Instrument(MeshRenderer display,int w,int h){
            screen=display;width=w;height=h;
            pixels=new Color32[w*h];
            tex=new Texture2D(w,h,TextureFormat.RGBA32,true,false){
                name=display?"AH16N "+display.name:"AH16N helmet legends",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
            Clear();Flush();
        }
        // Rectangle coordinates are given from top left in physical display pixels.
        // The game owns the video texture. Never allocate a second scene camera.
        internal void Video(Texture image,int x,int y,int w,int h,Vector4 source){
            video=image;frame=new Vector4((float)x/width,(float)(height-h-y)/height,(float)w/width,(float)h/height);
            uv=source;
            Rect(x,y,w,h,new Color32(0,0,0,0));
        }
        public void Dispose(){
            if(screen)screen.SetPropertyBlock(null);
            if(tex)UnityEngine.Object.Destroy(tex);
        }
        internal static float brightness=1;
        public void Flush(){
            if(!tex)return;
            tex.SetPixels32(pixels);tex.Apply(true,false);
            if(!screen)return;
            props.Clear();
            props.SetTexture(map,tex);props.SetColor(tint,new Color(brightness,brightness,brightness,1));
            if(video){props.SetTexture(feed,video);props.SetVector(window,frame);props.SetVector(region,uv);}
            else props.SetVector(window,Vector4.zero);
            screen.SetPropertyBlock(props);
        }
        public void Clear(){
            video=null;
            for(int i=0;i<pixels.Length;i++)pixels[i]=black;
        }
        public void Rect(int x,int y,int w,int h,Color32 c){
            int right=Math.Min(x+w,width),top=Math.Max(y,0),bottom=Math.Min(y+h,height);
            x=Math.Max(0,x);int len=right-x;
            if(len<=0)return;
            for(int j=top;j<bottom;j++){
                int p=(height-1-j)*width+x;
                for(int i=p;i<p+len;i++)pixels[i]=c;
            }
        }
        public void Box(int x,int y,int w,int h,Color32 c,int r=2){
            Rect(x,y,w,r,c);Rect(x,y+h-r,w,r,c);Rect(x,y,r,h,c);Rect(x+w-r,y,r,h,c);
        }
        public void Line(float ax,float ay,float bx,float by,Color32 c,int t=2){
            int x=Mathf.RoundToInt(ax),y=Mathf.RoundToInt(ay),endX=Mathf.RoundToInt(bx),endY=Mathf.RoundToInt(by);
            int dx=Math.Abs(endX-x),dy=-Math.Abs(endY-y),sx=x<endX?1:-1,sy=y<endY?1:-1,err=dx+dy;
            for(;;){
                Rect(x-t/2,y-t/2,t,t,c);
                if(x==endX&&y==endY)return;
                int q=2*err;
                if(q>=dy){err+=dy;x+=sx;}
                if(q<=dx){err+=dx;y+=sy;}
            }
        }
        public void Horizon(float pitch,float bank){
            // The symbol remains fixed. Roll and pitch rotate the earth interface.
            float d=Mathf.Clamp(pitch*4.6f,-300f,300f),angle=-bank*Mathf.Deg2Rad;
            float co=Mathf.Cos(angle),si=Mathf.Sin(angle);
            const int mid=208;
            for(int y=84;y<332;y++){
                float h=(y-mid)*co-d-240*si;
                int q=(height-y-1)*width;
                for(int x=0;x<width;x++,h+=si)pixels[q+x]=h<-1.65f?sky:h>1.65f?earth:white;
            }
            for(int n=-17;n<=17;n++){
                if(n==0)continue;
                float v=d+n*23f;
                if(Math.Abs(v)>103)continue;
                float x=240+v*si,y=mid+v*co;
                int half=n%2==0?38:18;
                if(y-half*Math.Abs(si)<86||y+half*Math.Abs(si)>330)continue;
                for(int j=-1;j<=1;j+=2){
                    float u=j*half,inner=j*(half==38?10:0);
                    Line(x+co*u,y-si*u,x+co*inner,y-si*inner,white,3);
                    if(half==38){
                        int yp=Mathf.RoundToInt(y-53*j*si)-8;
                        if(yp>=86&&yp<312)Mid(Mathf.RoundToInt(x+j*53*co),yp,Math.Abs(n*5).ToString(),white,15);
                    }
                }
            }
            for(int j=-1;j<=1;j+=2){
                int a=240+j*29,b=240+j*76;
                Line(b,mid,a,mid,black,10);Line(a,mid,a,mid+14,black,10);
                Line(b,mid,a,mid,amber,5);Line(a,mid,a,mid+14,amber,5);
            }
            Rect(232,mid-8,17,17,black);Rect(235,mid-5,11,11,amber);
            Rect(0,83,480,3,dim);Rect(0,330,480,3,dim);
        }
    }
}
