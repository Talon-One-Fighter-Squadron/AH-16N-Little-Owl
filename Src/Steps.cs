using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    // World-space footholds through each short relocation. One boot supports
    // the body as the other lifts. The rear knee folds only on the final step.
    internal sealed partial class Sentry {
        struct Plant { internal V p;internal Q r; }
        readonly Plant[] feet=new Plant[10];
        int countSteps;
        static float AdvanceAt(float u){
            u=Clamp01(u);
            return (u<.21f?u*u/.42f:u>.79f?.79f-(1-u)*(1-u)/.42f:u-.105f)/.79f;
        }
        void PlanFeet(float scale){
            float turn=Q.Angle(fromHeading,toHeading);
            countSteps=stepLength>1.27f||turn>137?7:stepLength>.56f||turn>45?5:3;
            span=Max(span,.86f+(countSteps-2)*.30f);
            V origin=start.ToLocalPosition(),shift=stop.ToLocalPosition()-origin;
            int down=(seat&1)==1?-1:1;
            // -1 and 0 describe the two boot positions before the first step.
            // Store offsets from the origin so a world recenter is harmless.
            for(int j=-1;j<=countSteps;j++){
                bool rear=(j&1)!=0,last=j>=countSteps-1;
                int k=rear?down:-down;
                if(j<=0||last){
                    Q basis=last?toSlope:fromSlope;
                    V n=last?k<0?leftAnkle:rightAnkle:k<0?oldLeft:oldRight;
                    V contact=rear?new V(k*.19f,k<0?.227f:.222f,-.255f):new V(k*.17f,.102f,.354f);
                    var rotation=Q.Euler(rear?66:0,k*(rear?9:7),0);
                    if(n.sqrMagnitude>.5f)rotation=Q.FromToRotation(V.up,n)*rotation;
                    feet[j+1]=new Plant{p=(last?shift:V.zero)+V.up*(last?newLift:oldLift)+basis*contact*scale,
                        r=basis*rotation};continue;
                }
                float f=AdvanceAt((j-.25f)/(countSteps-2f));
                Q footHeading=Q.Slerp(fromHeading,toHeading,Smooth(f));
                V baseAt=origin+shift*f+footHeading*(new V(k*.151f,0,.02f)*scale);
                if(!Transport.Support(baseAt+V.up*.74f,1.54f,out V pt,out V normal)){pt=baseAt;normal=V.up;}
                Q sole=Q.FromToRotation(V.up,normal)*footHeading;
                feet[j+1]=new Plant{p=pt-origin+normal*(.102f*scale),r=sole*Q.Euler(0,k*7,0)};
            }
        }
        void SetFeet(ref Rider.Move move){
            int rear=(seat&1)==1?-1:1;
            float frame=travel<.42f?travel/.42f:travel>=span-.44f?countSteps-(span-travel)/.44f:
                1+(countSteps-2)*(travel-.42f)/(span-.86f);
            frame=Clamp(frame,0,countSteps-.0001f);
            int step=FloorToInt(frame)+1;
            float t=frame-step+1;
            int swing=(step&1)==1?rear:-rear;
            for(int leg=-1;leg<=1;leg+=2){
                bool lifting=swing==leg;
                var boot=feet[lifting?step-1:step];
                if(lifting){
                    var next=feet[step+1];
                    float u=Smooth(t),arch=Sin(PI*t);
                    boot.p=V.Lerp(boot.p,next.p,u)+V.up*(arch*arch*.104f);
                    boot.r=Q.Slerp(boot.r,next.r,u)*Q.Euler(12.5f*arch*arch,0,0);
                }
                V target=person.Root.InverseTransformPoint(start.ToLocalPosition()+boot.p);
                Q tilt=Q.Inverse(person.Root.rotation)*boot.r;
                if(leg<0){move.leftPlant=target;move.leftRotation=tilt;}
                else {move.rightPlant=target;move.rightRotation=tilt;}
            }
            move.planted=true;
        }
    }
    internal sealed partial class Rider {
        internal V Sole(int j)=>Root.TransformPoint(poseP[j]+poseR[j]*new V(0,-.097f,.043f));
    }
}
