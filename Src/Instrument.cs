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
        // Reuse a small tile for large solid fills. Each destination still gets
        // its original RGBA bytes, including alpha on the video aperture.
        static readonly Color32[] blankTile=Tile(black),skyTile=Tile(sky),earthTile=Tile(earth),steelTile=Tile(steel);
        static Color32[] Tile(Color32 c){
            var tile=new Color32[480*16];
            for(int i=0;i<tile.Length;i++)tile[i]=c;
            return tile;
        }
        void Fill(int start,int count,Color32[] tile){
            while(count>0){
                int n=Math.Min(count,tile.Length);
                Array.Copy(tile,0,pixels,start,n);
                start+=n;count-=n;
            }
        }
        readonly MeshRenderer screen;
        readonly Texture2D tex;
        readonly Color32[] pixels;
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        static readonly int map=Shader.PropertyToID("_BaseMap"), tint=Shader.PropertyToID("_BaseColor"),
             feed=Shader.PropertyToID("_Feed"), window=Shader.PropertyToID("_Window"), region=Shader.PropertyToID("_Region");
        Texture video;
        Vector4 frame,uv;
        internal bool ShowsVideo(Texture image)=>ReferenceEquals(video,image);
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
            // RGBA32 and Color32 have the same four-byte layout. Copy mip zero
            // directly, then let Unity generate the identical filtered mip chain.
            tex.SetPixelData(pixels,0);tex.Apply(true,false);
            BindSurface();
        }
        public void BindSurface(){
            if(!screen||!tex)return;
            props.Clear();
            props.SetTexture(map,tex);props.SetColor(tint,new Color(brightness,brightness,brightness,1));
            if(video){props.SetTexture(feed,video);props.SetVector(window,frame);props.SetVector(region,uv);}
            else props.SetVector(window,Vector4.zero);
            screen.SetPropertyBlock(props);
        }
        public void Clear(){
            video=null;
            Fill(0,pixels.Length,blankTile);
        }
        // The next drawing operation replaces every pixel in [top,bottom).
        // Display rows run from the top, texture memory starts at the bottom.
        internal void ClearOutsideRows(int top,int bottom){
            video=null;
            Fill(0,(height-bottom)*width,blankTile);
            Fill((height-top)*width,top*width,blankTile);
        }
        public void Rect(int x,int y,int w,int h,Color32 c){
            int right=Math.Min(x+w,width),top=Math.Max(y,0),bottom=Math.Min(y+h,height);
            x=Math.Max(0,x);int len=right-x;
            if(len<=0||bottom<=top)return;
            if(len==width){
                int start=(height-bottom)*width,count=len*(bottom-top);
                if(c.a==0&&c.r==0&&c.g==0&&c.b==0){
                    Array.Clear(pixels,start,count);
                    return;
                }
                if(c.r==steel.r&&c.g==steel.g&&c.b==steel.b&&c.a==steel.a){
                    Fill(start,count,steelTile);
                    return;
                }
            }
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
            const float pixelsPerDegree=4.4f;
            float d=Mathf.Clamp(pitch*pixelsPerDegree,-300f,300f),angle=-bank*Mathf.Deg2Rad;
            float co=Mathf.Cos(angle),si=Mathf.Sin(angle);
            // Keep the complete compass strip fixed, including during a roll.
            // Centre the attitude indicator in the remaining glass.
            const int top=126,bottom=330,mid=(top+bottom)/2;
            Rect(0,84,480,top-84,steel);
            for(int y=top;y<bottom;y++){
                float h=(y-mid)*co-d-240*si;
                int q=(height-y-1)*width;
                // Uniform rows need no per-pixel horizon test. Keep the
                // original stepping near the boundary (480 float additions
                // below magnitude 1200 accumulate under 0.03 of error).
                if(width==480){
                    float last=h+479*si;
                    if(h<-1.75f&&last<-1.75f){Array.Copy(skyTile,0,pixels,q,width);continue;}
                    if(h>1.75f&&last>1.75f){Array.Copy(earthTile,0,pixels,q,width);continue;}
                }
                for(int x=0;x<width;x++,h+=si)pixels[q+x]=h<-1.65f?sky:h>1.65f?earth:white;
            }
            for(int n=-17;n<=17;n++){
                if(n==0)continue;
                float v=d+n*(5*pixelsPerDegree);
                if(Math.Abs(v)>95)continue;
                float x=240+v*si,y=mid+v*co;
                int half=n%2==0?38:18;
                // Account for both outer tips, the stroke and rounding. Upright
                // numerals have a separate footprint outside the rotating lines.
                float rise=half*Math.Abs(si);
                if(y-rise<top+3||y+rise>bottom-4)continue;
                for(int j=-1;j<=1;j+=2){
                    float u=j*half,inner=j*(half==38?10:0);
                    Line(x+co*u,y-si*u,x+co*inner,y-si*inner,white,3);
                    if(half==38){
                        int xp=Mathf.RoundToInt(x+j*57*co),yp=Mathf.RoundToInt(y-57*j*si)-7;
                        if(yp<top+3||yp+15>bottom-3)continue;
                        if(yp+15>298&&xp+12>338)continue; // Bank readout.
                        // The fixed aircraft symbol is drawn last. Do not leave
                        // fragments of a pitch number behind either wing.
                        if(yp+15>mid-8&&yp<mid+21&&Math.Abs(xp-240)<94)continue;
                        Mid(xp,yp,Digits(Math.Abs(n*5)),white,15);
                    }
                }
            }
            for(int j=-1;j<=1;j+=2){
                int a=240+j*29,b=240+j*76;
                Line(b,mid,a,mid,black,10);Line(a,mid,a,mid+14,black,10);
                Line(b,mid,a,mid,amber,5);Line(a,mid,a,mid+14,amber,5);
            }
            Rect(232,mid-8,17,17,black);Rect(235,mid-5,11,11,amber);
            Rect(0,83,480,3,dim);Rect(0,top-2,480,2,dim);Rect(0,bottom,480,3,dim);
        }
    }
}
