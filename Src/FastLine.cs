using System;
using UnityEngine;
using UnityEngine.Rendering;
using NuclearOption.Networking;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N {
    // Damped position-based rope in world space. The fairlead is the only fixed
    // point. Ground friction and moving loads are constraints, not fixed poses.
    internal sealed class FastLine : IDisposable {
        readonly Transform guide;
        readonly int n,sign;
        readonly V[] p,curve,tube,normal;
        readonly Vector2[] uv;
        readonly int[] faces;
        readonly GameObject display;
        readonly Mesh mesh;
        readonly Material coating;
        readonly V[] loads=new V[4];
        readonly float[] locations=new float[4];
        int nload;
        internal const float MaxLength=24;
        internal const float Limit=MaxLength-.75f;
        const int sides=8;
        readonly V[] offset,speed;
        readonly float[] yaw,yawRate;
        float full,paid,phase,roll;
        V groundNormal;
        
        public float Height{get;private set;}
        public bool Terrain{get;private set;}
        public float Paid=>paid;
        public float Bow{get;private set;}
        public float Stretch{get;private set;}
        public V Floor{get;private set;}
        public V Tip=>p[n];
        public V Top=>p[0];
        internal FastLine(Transform anchor,float length,int side,Material fabric){
            guide=anchor;sign=side;
            full=Clamp(length+.85f,1.88f,MaxLength);n=Clamp(CeilToInt(full/.088f),24,274);
            offset=new V[n+1];speed=new V[n+1];yaw=new float[n+1];yawRate=new float[n+1];
            p=new V[n+1];
            for(int i=0;i<=n;i++)p[i]=guide.position+V.down*(i*.003f);
            
            curve=new V[n*2+1];tube=new V[sides*curve.Length];normal=new V[tube.Length];
            faces=new int[(curve.Length-1)*sides*6];uv=new Vector2[tube.Length];
            display=new GameObject(side<0?"Port line":"Starboard line");display.layer=guide.gameObject.layer;
            coating=new Material(fabric){name="Woven descent line",hideFlags=HideFlags.DontSave};
            coating.SetColor("_BaseColor",new Color(.172f,.158f,.122f,1));
            coating.SetFloat("_Metallic",.02f);coating.SetFloat("_Smoothness",.172f);
            mesh=new Mesh{name="Twisted line",hideFlags=HideFlags.DontSave};mesh.MarkDynamic();
            display.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=display.AddComponent<MeshRenderer>();renderer.sharedMaterial=coating;
            renderer.shadowCastingMode=ShadowCastingMode.On;renderer.allowOcclusionWhenDynamic=false;
            for(int i=0,t=0;i<curve.Length;i++)for(int j=0;j<sides;j++){
                int a=i*sides+j,b=i*sides+(j+1)%sides;
                uv[a]=new Vector2(j/(float)sides,i*.84f+j*.06f);
                if(i==curve.Length-1)continue;
                faces[t++]=a;faces[t++]=b;faces[t++]=a+sides;
                faces[t++]=b;faces[t++]=b+sides;faces[t++]=a+sides;
            }
            mesh.vertices=tube;mesh.uv=uv;mesh.triangles=faces;
        }
        public void Load(float drop,V sway){
            if(nload>=4)return;
            locations[nload]=drop;loads[nload++]=sway;
        }
        public V Sample(float distance){
            float f=Clamp01(distance/Max(.01f,paid))*n;
            int j=Min(n-1,(int)f);
            float t=f-j;
            V a=p[Max(0,j-1)],b=p[j],c=p[j+1],d=p[Min(n,j+2)];
            return b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
        }
        // The line has spare length on the ground, so arc length is not
        // elevation. Intersect the hanging section at the requested height.
        public V Level(float y){
            if(y>=p[0].y)return p[0];
            for(int i=1;i<=n;i++){
                if(p[i].y>y)continue;
                float s=InverseLerp(p[i-1].y,p[i].y,y);
                V a=Sample((i-1+s)*(paid/n));
                a.y=y;
                return a;
            }
            return p[n];
        }
        static V Flat(V d)=>new V(d.x,0,d.z);
        public void Advance(float dt,float time,bool haul,V side,V wind){
            if(!guide||!display)return;
            V top=guide.position;

            Terrain=Transport.Support(top+V.up*.05f,32,out V ground,out V groundUp);
            Floor=Terrain?ground:top-V.up*31;
            Height=Clamp(top.y-Floor.y,.22f,32);
            if(!haul)full=MoveTowards(full,Clamp(Height+.86f,1.74f,MaxLength),3*dt);
            phase+=dt;
            float goal=haul?Max(.025f,paid-dt*Max(4.5f,full*.91f)):Min(full,.043f+1.9f*phase+4.91f*phase*phase);
            V pull=Flat(side).normalized;
            V tangent=V.Cross(V.up,pull);
            // Offsets live relative to the fairlead. The wave equation only acts
            // in the tangent plane, leaving length to the reconstruction pass.
            // Explicit velocity, bounded substeps and a moving upper boundary
            // avoid feeding payout or a floating-origin jump back into velocity.
            int steps=Clamp(CeilToInt(dt*144),1,20);
            float h=dt/steps;
            float initial=paid;
            for(int k=0;k<steps;k++){
                paid=Lerp(initial,goal,(k+1f)/steps);
                float ds=Max(.0001f,paid/n);
                float clock=time-dt+(k+1)*h;
                V windLoad=V.ClampMagnitude(Flat(wind),3.1f);
                float gust=Sin(clock*2.17f+sign*1.49f);
                float curl=Sin(clock*3.27f+sign*.623f);
                // The low-frequency side motion is driven by drift and downwash.
                // Each rider pulls a length of the line, with a smaller bow above.
                V stream=pull*(.143f+.061f*gust)+tangent*(.105f*curl)+windLoad*.119f;
                for(int i=1;i<=n;i++){
                    float at=ds*i,f=(float)i/n;
                    float clearance=Height-at;
                    float loose=1-SmoothStep(0,1,(clearance+.72f)/2.55f);
                    V toward=stream*(f*(.56f+.72f*f));
                    toward+=tangent*(.086f*loose*Sin(clock*3.43f+at*.76f+sign));
                    float weight=0;V loadPoint=V.zero;
                    for(int m=0;m<nload;m++){
                        float u=locations[m];
                        float strength=1-SmoothStep(0,1,Abs(at-u)/2.3f);
                        strength=Max(strength,at<u?.44f:0);
                        loadPoint+=strength*loads[m]*Min(1,at/Max(.3f,u));
                        weight+=strength;
                    }
                    if(weight>0)toward=V.Lerp(toward,loadPoint/weight,Min(weight*1.55f,1));
                    if(haul)toward*=.1f;
                    float omega=Lerp(3.1f,8.4f,Clamp01(weight));
                    V wave=offset[i-1]+offset[Min(i+1,n)]-2*offset[i];
                    float stiffness=Lerp(1710,492,loose);
                    V acceleration=wave*stiffness+(toward-offset[i])*(omega*omega);
                    speed[i]=V.ClampMagnitude((speed[i]+acceleration*h)*Exp(-h*omega*1.19f),1.45f);
                    // Ground friction slows the tip. A travelling change of curl
                    // makes the loose end uncoil and drag instead of pivoting as a rod.
                    float a=sign*(.39f+.89f*Sin(1.52f*clock-f*1.2f+sign));
                    float b=1.31f*Sin((at-paid)*5.3f-clock*2.01f+sign*.8f);
                    float angle=a+b*(.32f+loose*.68f)+.29f*curl;
                    yawRate[i]=(yawRate[i]+(angle-yaw[i])*37*h)*Exp(-h*(6.5f+loose*2.1f));
                }
                for(int i=1;i<=n;i++){
                    yaw[i]+=yawRate[i]*h;
                    V proposal=offset[i]+speed[i]*h;
                    offset[i]=offset[i-1]+V.ClampMagnitude(proposal-offset[i-1],.32f*ds);
                    offset[i]=V.ClampMagnitude(offset[i],.58f);
                    if((proposal-offset[i]).sqrMagnitude>.000001f)speed[i]*=.73f;
                }
            }
            p[0]=top;
            float step=paid/n;
            // A switch between two terrain triangles should not flick the tail.
            V normalGoal=Terrain?groundUp:V.up;
            groundNormal=groundNormal.sqrMagnitude<.5f?normalGoal:V.Slerp(groundNormal,normalGoal,1-Exp(-dt*15));
            V support=groundNormal;
            for(int i=1;i<=n;i++){
                V delta=offset[i]-offset[i-1];
                delta.y=-Sqrt(Max(0,step*step-delta.sqrMagnitude));
                float left=V.Dot(p[i-1]-Floor,support)-.022f;
                if(left<.47f&&step>.00001f){
                    V lateral=pull*Cos(yaw[i])+tangent*Sin(yaw[i]);
                    V along=V.ProjectOnPlane(lateral,support).normalized;
                    // Round the last quarter metre into a natural contact patch.
                    float u=Clamp01(1-(left-.003f)/.455f);
                    delta=V.Slerp(delta/step,along,u*(1.23f-.23f*u))*step;
                    if(V.Dot(delta,support)<-left){
                        float normal=Clamp(-left,-step,step);
                        delta=along*Sqrt(Max(0,step*step-normal*normal))+support*normal;
                    }
                }
                p[i]=p[i-1]+delta;
            }
            nload=0;Bow=0;Stretch=0;
            for(int i=1;i<=n;i++){
                Bow=Max(Bow,Flat(p[i]-top).magnitude);
                Stretch=Max(Stretch,V.Distance(p[i],p[i-1])-paid/n);
            }
            display.transform.position=p[0];display.SetActive(paid>.058f);
            roll+=.2f*dt;
            for(int i=0;i<curve.Length;i++)curve[i]=Sample(paid*i/(curve.Length-1))-p[0];
            V x=V.forward;
            var view=CameraStateManager.i?CameraStateManager.i.mainCamera:null;
            float minimum=view?Tan(view.fieldOfView*(Deg2Rad*.5f))*1.39f/Max(300,view.pixelHeight):0;
            for(int i=0;i<curve.Length;i++){
                V d=(curve[Min(curve.Length-1,i+1)]-curve[Max(0,i-1)]).normalized;
                if(d.sqrMagnitude<.1f)d=V.down;
                if(Abs(V.Dot(d,x))>.99f)x=V.right;
                x=V.ProjectOnPlane(x,d).normalized;V y=V.Cross(d,x);
                float r=i>=curve.Length-3?.024f:.019f;
                // A fractional-pixel cable otherwise breaks into dashes as
                // the exterior camera pulls back. Preserve near-field width.
                if(view)r=Max(r,Min(.041f,minimum*V.Distance(top+curve[i],view.transform.position)));
                for(int j=0;j<sides;j++){
                    float theta=j*(2*PI/sides)+i*.12f+roll;
                    int id=i*sides+j;
                    normal[id]=x*Cos(theta)+y*Sin(theta);tube[id]=curve[i]+normal[id]*r;
                }
            }
            mesh.vertices=tube;mesh.normals=normal;mesh.RecalculateBounds();
        }
        public void Dispose(){
            if(display)UnityEngine.Object.Destroy(display);
            if(mesh)UnityEngine.Object.Destroy(mesh);
            if(coating)UnityEngine.Object.Destroy(coating);
        }
    }
}
