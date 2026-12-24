using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Transport {
        V previousSpeed,seatLoad;
        bool loadSample;
        float sampleTime;
        // One filtered load sample for the entire bench. Use velocity changes,
        // not position differences, so floating-origin shifts cannot kick a pose.
        void UpdateBench(){
            if(!air.rb||team.ammo<=0){loadSample=false;seatLoad=V.zero;return;}
            float dt=Time.deltaTime;
            if(dt<=0)return;
            float stamp=Time.fixedTime;
            if(!loadSample||stamp>sampleTime){
                V speed=air.rb.linearVelocity;
                float step=stamp-sampleTime;
                V load=V.zero;
                if(loadSample&&step>0&&step<=.2f){
                    V apparent=(previousSpeed-speed)/step+Physics.gravity;
                    load=transform.InverseTransformDirection(apparent)/9.81f+V.up;
                    load=V.ClampMagnitude(load,.85f);
                }
                seatLoad=V.Lerp(seatLoad,load,1-Exp(-7f*Max(step,0)));
                previousSpeed=speed;sampleTime=stamp;loadSample=true;
            }
            for(int i=0;i<6;i++){
                var r=riders[i];
                if(r!=null)r.Settle(seatLoad,dt,i);
            }
        }
    }

    internal sealed partial class Rider {
        // Shoulders, weapon cant, support hand and seated stance form a set.
        // The weapon and both wrist targets share one coordinate system.
        readonly struct Rest {
            internal readonly V stock,angles;
            internal readonly float pitch,yaw,side,grasp,spread,lead;
            internal Rest(float forward,float turn,float tilt,float x,float y,float z,
                          float rake,float swivel,float roll,float hand,float width,float offset){
                pitch=forward;yaw=turn;side=tilt;
                stock=new V(x,y,z)*.001f;angles=new V(rake,swivel,roll);
                grasp=.001f*hand;spread=.001f*width;lead=.001f*offset;
            }
        }
        static readonly Rest[] rests={
            new Rest( 4,  8,-3, -25, 24,  5, -6, 12, 15, -17,  5,  32),
            new Rest( 1, -4, 3,  13, 51,-19,  9,-14,-18,  14, 14, -24),
            new Rest( 6,-10,-2, -10, 11, 18,  4,  6, -5, -10, -5,  12),
            new Rest( 1, -7, 3,  21, 40, -8,  6,-11,-14,  12, 11, -31),
            new Rest( 6,  5,-3, -22, 16, 15, -5,  7, 16, -20, -4,  23),
            new Rest( 2,  9, 1,  16, 35,  2,  7, 14,  5,   4,  8, -18)
        };
        V brace;
        internal void Settle(V force,float dt,int seat){
            int side=seat<3?-1:1;
            // Seat faces outboard; aircraft fore/aft load is lateral to a rider.
            V local=new V(-side*force.z,force.y,side*force.x);
            brace=V.Lerp(brace,local,1-Exp(-Min(dt,.08f)*(6.1f+seat*.49f)));
        }
        static float AtRest(in Move m){
            if(m.idx>=6)return 0;
            float leave=Max(Max(m.draw*1.53f,m.reach*1.8f),Max(m.stow,Max(m.hang,m.release)));
            if(m.dismount)leave=Max(leave,2.6f*m.stepOff);
            return 1-Blend(leave);
        }
        // Pause on a point of interest between glances. Lead with the head
        // and follow with a smaller shoulder movement a fraction later.
        static float Look(float clock){
            float f=Repeat(clock,1);
            return Blend((f-.095f)*7.4f)-Blend((f-.42f)*5.6f)
                 -.64f*(Blend((f-.69f)*8.1f)-Blend((f-.86f)*7.4f));
        }
    }
}
