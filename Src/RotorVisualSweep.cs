using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class RotorVisual {
        // Horizontal is the position within one angular sweep. Vertical
        // encodes how much of that sweep is occupied by the blade chord.
        // Integrate a soft shutter across the chord. A single opacity for a
        // whole disc otherwise makes the tips look heavier than the roots.
        internal static float Coverage(float u,float chordFraction){
            float f=Clamp01(chordFraction),travel=Max(1-f,.0001f);
            float end=Clamp01(u/travel),start=Clamp01((u-f)/travel);
            float weight=(end-start)*(.42f+.58f*(3f*(end+start)-2f*(end*end+start*end+start*start)));
            return Clamp01(weight);
        }
        static Texture2D Density(){
            const int w=128,h=64;
            var sheet=new Texture2D(w,h,TextureFormat.RGBA32,true,true){
                name="Owl • radial coverage",filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,anisoLevel=4
            };
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                float a=Coverage(x/(w-1f),y/(h-1f));
                pixels[x+w*y]=new Color32(255,255,255,(byte)RoundToInt(a*255));
            }
            sheet.SetPixels32(pixels);sheet.Apply(true,true);return sheet;
        }
        static MeshRenderer Mount(Transform anchor,MeshRenderer source,Mesh shape,Material paint){
            var obj=new GameObject(shape.name){layer=source.gameObject.layer};
            obj.transform.SetParent(anchor,false);
            obj.AddComponent<MeshFilter>().sharedMesh=shape;
            var r=obj.AddComponent<MeshRenderer>();
            r.enabled=false;r.sharedMaterial=paint;r.renderingLayerMask=source.renderingLayerMask;
            r.allowOcclusionWhenDynamic=false;r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }
        sealed class Ribbon {
            const float Grip=.356f;
            readonly Mesh sheet;
            readonly MeshRenderer view;
            readonly V[] points;
            readonly Vector2[] lookup;
            readonly int steps;
            readonly float[] lengths;
            float oldArc=-1;
            // Stations follow the Blender grip, shoulder, span and end cap.
            static readonly float[] mainR={.327f,.425f,.62f,1.42f,2.47f,3.24f,4.03f,4.15f};
            static readonly float[] mainC={.045f,.061f,.083f,.083f,.083f,.081f,.080f,.080f};
            static readonly float[] mainY={0,0,.002f,.002f,-.003f,-.011f,-.029f,-.032f};
            static readonly float[] tailR={.049f,.09f,.211f,.435f,.65f,.852f};
            internal Ribbon(Transform root,MeshRenderer source,Material material,bool fan){
                int blades=fan?4:1;
                int rows=fan?tailR.Length:mainR.Length;
                lengths=new float[blades];steps=fan?40:20;
                int stride=steps+1;
                points=new V[rows*blades*stride];
                lookup=new Vector2[points.Length];
                var faces=new int[blades*(rows-1)*steps*6];
                int n=0;
                for(int i=0;i<blades;i++)for(int j=0;j<rows-1;j++)for(int k=0;k<steps;k++){
                    int p=(i*rows+j)*stride+k;
                    faces[n++]=p;faces[n++]=p+stride;faces[n++]=p+1;
                    faces[n++]=p+1;faces[n++]=p+stride;faces[n++]=p+stride+1;
                }
                sheet=new Mesh{name=fan?"Owl • tail sweep":"Owl • blade sweep"};
                sheet.MarkDynamic();sheet.vertices=points;sheet.triangles=faces;
                view=Mount(root,source,sheet,material);
            }
            void Row(int row,V pivot,V radial,V tangent,float r,float half,float arc){
                float chord=2f*Atan2(half,r);
                float width=arc+chord;
                int start=row*(steps+1);
                float f=chord/width;
                for(int k=0;k<=steps;k++){
                    float u=k/(float)steps;
                    float a=(u-.5f)*width;
                    points[start+k]=pivot+(Cos(a)*radial+Sin(a)*tangent)*r;
                    lookup[start+k]=new Vector2(u,f);
                }
            }
            void Submit(){
                sheet.vertices=points;sheet.uv=lookup;sheet.RecalculateBounds();
            }
            internal void Lift(Transform leaf,Transform hub,float span,float rpm){
                if(!view||!leaf||!hub||!Finite(span)||span<.025f||!Finite(rpm)||rpm<=0f){Hide();return;}
                // Keep native flap and azimuth. Pitch rotates the airfoil
                // itself, but must never roll the whole exposure like a sail.
                V forward=leaf.forward,up=hub.up;
                float basis=V.Cross(forward,up).sqrMagnitude;
                if(!Finite(basis)||basis<1e-8f){Hide();return;}
                view.transform.rotation=Q.LookRotation(forward,up);
                view.enabled=true;
                float arc=Min(1.11f,rpm*(2f*PI/(60f*64f)));
                if(Abs(arc-oldArc)<.0025f&&lengths[0]==span)return;
                oldArc=arc;lengths[0]=span;
                float tip=Grip+span;
                for(int i=0;i<mainR.Length;i++){
                    float r=Min(tip,mainR[i]);
                    int k=i;
                    while(k>0&&r<mainR[k-1])k--;
                    int prev=Max(0,k-1);
                    float t=InverseLerp(mainR[prev],mainR[k],r);
                    float y=Lerp(mainY[prev],mainY[k],t);
                    float c=Lerp(mainC[prev],mainC[k],t);
                    Row(i,new V(0,y,-Grip),V.forward,V.right,r,c,arc);
                }
                Submit();
            }
            internal void Fan(TailVane[] leaves,float rpm){
                if(!view||leaves==null||leaves.Length<4||!Finite(rpm)||rpm<=0f){Hide();return;}
                float arc=Min(PI,rpm*(2f*PI/(60f*108f)));
                bool dirty=Abs(oldArc-arc)>=.005f;
                for(int i=0;i<4;i++){
                    var leaf=leaves[i];
                    if(leaf&&(!Finite(leaf.reach)||!Finite(leaf.shift)||!Finite(leaf.axis.sqrMagnitude))){
                        Hide();return;
                    }
                    if(lengths[i]!=(leaf?leaf.reach:0))dirty=true;
                }
                view.enabled=true;
                if(!dirty)return;
                oldArc=arc;
                for(int i=0;i<4;i++){
                    var leaf=leaves[i];
                    float stop=lengths[i]=leaf?leaf.reach:0;
                    V normal=leaf?leaf.axis:V.up;
                    V tangent=new V(-normal.y,normal.x,0);
                    V offset=V.forward*(leaf?leaf.shift:0);
                    for(int j=0;j<tailR.Length;j++){
                        float r=Min(Max(stop,tailR[0]),tailR[j]);
                        float c=r<.09f?Lerp(.018f,.024f,InverseLerp(.049f,.09f,r)):
                            r<.211f?Lerp(.024f,.056f,InverseLerp(.09f,.211f,r)):Lerp(.056f,.055f,InverseLerp(.211f,.435f,r));
                        Row(i*tailR.Length+j,offset,normal,tangent,r,c,arc);
                    }
                }
                Submit();
            }
            internal void Hide(){if(view)view.enabled=false;}
            internal void Release(){if(view)Destroy(view.gameObject);if(sheet)Destroy(sheet);}
        }
    }
}
