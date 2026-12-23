using UnityEngine;
namespace AH16N {
    // Side elevation of our Blender projectile. Reserve the same space on
    // either end as the stock rocket icons. The HUD supplies the ink color.
    internal static class HydraIcon {
        static Texture2D image;
        static Sprite sprite;
        public static Sprite Draw(){
            if(sprite)return sprite;
            const int w=896,h=448;
            var pixels=new Color32[w*h];
            // White in empty texels avoids a dark fringe in the small mipmaps.
            var clear=new Color32(255,255,255,0);
            for(int i=0;i<pixels.Length;i++)pixels[i]=clear;
            // Draw only inside each segment's bounds, once at registration.
            void Line(float x0,float y0,float x1,float y1,float weight=4.5f){
                float dx=x1-x0,dy=y1-y0;
                float inv=1f/Mathf.Max(.01f,dx*dx+dy*dy);
                float r=.5f*weight+.5f;
                int left=(int)(Mathf.Min(x0,x1)-r),right=(int)(Mathf.Max(x0,x1)+r);
                int lower=(int)(Mathf.Min(y0,y1)-r),upper=(int)(Mathf.Max(y0,y1)+r);
                for(int y=lower;y<=upper;y++)for(int x=left;x<=right;x++){
                    float a=x-x0,b=y-y0;
                    float t=Mathf.Clamp01((a*dx+b*dy)*inv);
                    a-=dx*t;b-=dy*t;
                    float cov=r-Mathf.Sqrt(a*a+b*b);
                    if(cov<=0)continue;
                    int i=(y+h/2)*w+x;
                    byte alpha=(byte)(255*Mathf.Min(1,cov)+.5f);
                    if(pixels[i].a<alpha)pixels[i].a=alpha;
                }
            }
            foreach(int k in new[]{-1,1}){
                Line(88,k*4,96,k*9);Line(96,k*9,116,k*9);
                Line(116,k*9,159,k*14);Line(159,k*14,195,k*17);
                Line(195,k*17,741,k*17);
                Line(741,k*17,746,k*14);Line(746,k*14,803,k*14);
                Line(803,k*14,808,k*10);
                // Wrap-around fin silhouette, hinge and retaining collar.
                Line(754,k*14,766,k*42);
                Line(766,k*42,799,k*42);Line(799,k*42,799,k*14);
            }
            Line(88,-4,88,4);Line(116,-9,116,9);
            Line(251,-17,251,17);Line(266,-17,266,17);
            Line(292,-17,292,17,3.5f);
            Line(727,-17,727,17);Line(741,-17,741,17);
            Line(760,0,798,0,3.5f);Line(798,-14,798,14);
            Line(808,-10,808,10);
            image=new Texture2D(w,h,TextureFormat.RGBA32,true){name="Hydra 70 side view",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            image.SetPixels32(pixels);image.Apply(true,true);
            sprite=Sprite.Create(image,new Rect(0,0,w,h),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            sprite.name="M261";return sprite;
        }
        public static void Release(){
            if(sprite)Object.Destroy(sprite);
            if(image)Object.Destroy(image);
        }
    }
}
