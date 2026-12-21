using UnityEngine;
using V=UnityEngine.Vector3;
namespace AH16N {
    internal sealed partial class FlightDeck {
        // The long tail cantilevers from the rear frame. The engine, gearbox
        // and fairings continue moving after the bottom of the cabin stops.
        // Measure the change at the first impulse, before any pieces fall free.
        float frameEnergy,frameSide,framePitch,frameInverted;
        int frameStep;
        V frameNormal;
        void ScheduleBulkheadLoad(float rate){
            if(rate<13||!a.IsServer||!a.LocalSim||a.simplePhysics)return;
            var t=a.transform;
            frameNormal=t.InverseTransformDirection(V.up);
            framePitch=Mathf.Clamp(frameNormal.z,-1,1);
            frameSide=Mathf.Clamp(frameNormal.x,-1,1);
            frameInverted=Mathf.Clamp01(-frameNormal.y);
            // Only the normal component of speed is arrested by a touchdown.
            // Include sliding speed only to the extent it was actually lost.
            var slide=approach-a.rb.linearVelocity;slide.y=0;
            var lateral=Mathf.Min(.52f*rate,slide.magnitude);
            frameEnergy=Mathf.Clamp01((rate*rate+.18f*lateral*lateral-169f)/(26*26-169f));
            frameStep=1;
        }
        void TransferLoad(float now){
            if(frameStep==0||!a.IsServer||!a.LocalSim)return;
            float age=now-impactTime;
            if(age>.45f){frameStep=0;return;}
            if(age<(frameStep==1?.016f:frameStep==2?.046f:.079f))return;
            int stage=frameStep++;
            if(stage==3)frameStep=0;
            float roll=Mathf.Abs(frameSide),pitch=Mathf.Abs(framePitch),energy=frameEnergy;
            foreach(var p in panels){
                if(p==null||!p.part||p.detached||p.part.IsDetached())continue;
                void Load(V point,V force,float damage,float failure){
                    if(damage<=0)return;
                    Hit(p,point,force.normalized,Mathf.Max(6,dropRate*Mathf.Clamp(.64f+damage*.003f,.55f,1.13f)));
                    float health=p.part.hitPoints;
                    Crush(p,damage);
                    if(p.part.IsDetached()||health-damage>failure||damage<18||!p.part.rb||p.part.rb==a.rb)return;
                    // Release only this frame's own fasteners. The fin, tail
                    // motor and stabilizers stay with the boom. No explosions
                    // or added velocities. The existing rigid bodies separate.
                    var joints=p.part.Joints;
                    if(joints==null||joints.Length==0)return;
                    p.part.BreakAllJoints();
                    p.requested=true;
                    a.BreakPart(p.part.id,p.part.rb.linearVelocity,p.part.transform.position-a.transform.position);
                }
                V reaction=-frameNormal;
                float near=Mathf.Clamp(1-frameSide*p.side,.46f,1.44f);
                switch(p.key){
                    case "Engine" when stage==1:
                        Load(new V(0,-.15f,-.84f),frameNormal+V.forward*.24f,
                            energy*(85+23*pitch+9*roll),-27);break;
                    case "Saddle" when stage==1:
                        Load(new V(0,.45f,-1.94f),reaction+V.forward*.14f,
                            energy*(72+20*pitch+19*roll),-16);break;
                    case "Cowl" when stage==2:
                        Load(new V(-.225f*frameSide,1.09f,-.62f),reaction+V.forward*.24f,
                            energy*(131+33*frameInverted+32*roll),-4);break;
                    case "CoverL" when stage==2:
                    case "CoverR" when stage==2:
                        Load(new V(p.side*.52f,.22f,-1.05f),new V(-p.side,.24f,.36f),
                            energy*near*(89+17*pitch+10*frameInverted),-6);break;
                    case "Boom" when stage==3:
                        float bending=Mathf.Sqrt(Mathf.Max(0,1-framePitch*framePitch));
                        Load(new V(0,.52f,-2.60f),reaction+V.right*.18f*frameSide,
                            energy*(61+94*bending+22*roll),-12);break;
                    case "Mast" when stage==3:
                        Load(new V(0,1.065f,0),reaction,
                            energy*(77+64*frameInverted+49*roll+Mathf.Max(0,dropRate-26)*9),-24);break;
                }
            }
        }
    }
}
