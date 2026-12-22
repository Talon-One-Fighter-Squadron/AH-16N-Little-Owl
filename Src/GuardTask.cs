using System;
using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Perimeter {
        internal float formedAt;
        internal bool Room(Sentry mover,V p){
            foreach(var other in soldiers){
                if(!other||other==mover||other.lost)continue;
                if((other.transform.position-p).sqrMagnitude<4.22f||
                    other.moving&&(other.stop.ToLocalPosition()-p).sqrMagnitude<4.22f)return false;
            }
            return true;
        }
    }
    internal sealed partial class Sentry {
        // Each member owns a short section of the perimeter. A step always
        // starts and ends at a fitted knee pose, even across a terrain seam.
        internal bool moving;
        internal GlobalPosition stop;
        GlobalPosition start;
        Q facing,fromHeading,toHeading,fromSlope,toSlope;
        float nextStep,travel,span,stepLength,oldLift,newLift;
        V oldLeft,oldRight;
        static readonly float[] beat={.71f,3.51f,6.78f,2.03f,5.71f,8.1f,1.24f,4.63f};
        static readonly int[] checks={0,39,-52,85,-111,140,180};
        float draw,shock,scanOffset;
        int stepCount;
        bool firstSet;
        void TakePost(){
            if(!unit||!person.Root)return;
            facing=guard;start=stop=end;
            nextStep=Time.time+beat[seat];
            scanOffset=seat*1.71f;
            // Ammunition was restored from this passenger's seat on dismount.
            nextLook=Time.time+.45f+Repeat(seat*.137f,.761f);
        }
        void OnLoss(){
            if(footMark)footMark.enabled=false;
            victim=null;
        }
        static Q FlatHeading(V direction,Q fallback){
            direction.y=0;
            return direction.sqrMagnitude<.00001f?fallback:Q.LookRotation(direction,V.up);
        }
        bool StepTo(Q heading,bool tracking){
            V at=transform.position-.645f*V.up;
            V baseAt=end.ToLocalPosition();
            float sign=((seat+stepCount)&1)==0?1:-1;
            float offset=Cos(2.316f*seat+.614f*stepCount);
            V chosen=at;
            for(int j=0;j<7;j++){
                V delta=tracking?heading*new V(sign*(.433f+.124f*offset),0,.664f+.251f*offset):
                    guard*new V(sign*(.307f+.122f*offset),0,(firstSet?.238f:.708f)+.204f*offset);
                delta=Q.Euler(0,checks[j],0)*delta;
                V pick=baseAt+delta;
                if(V.Distance(pick,at)<.34f||!detail.Room(this,pick))continue;
                if(!Transport.FreeLanding(at,pick,out var dest)||!Transport.Stable(dest,heading))continue;
                if(V.Distance(at,dest)>1.88f||Abs(dest.y-at.y)>.45f)continue;
                chosen=dest;break;
            }
            stepLength=V.Distance(at,chosen);
            float angle=Q.Angle(facing,heading);
            if(stepLength<.05f&&angle<5)return false;
            if(stepLength<.05f&&!Transport.Stable(chosen,heading))return false;
            moving=true;travel=0;start=at.ToGlobalPosition();stop=chosen.ToGlobalPosition();
            fromHeading=facing;toHeading=heading;
            fromSlope=restPlane;oldLift=floorLift;
            oldLeft=leftAnkle;oldRight=rightAnkle;
            Fit(chosen,heading,Rider.Size(seat));
            toSlope=restPlane;newLift=floorLift;
            stepCount++;firstSet=true;
            span=1.06f+Max(Max(.42f,stepLength/1.319f),angle/95f)+.051f*(seat%3);
            PlanFeet(Rider.Size(seat));
            nextStep=Time.time+span+9.63f+6.7f*Abs(Sin(stepCount*.729f+seat*4.724f));
            return true;
        }
        void Guard(float dt){
            if(detail==null)return;
            dt=Min(dt,.1f);
            float now=Time.time;
            if(abortAt>=0){Brace(dt);return;}
            if(returning){
                victim=null;
                if(!moving&&draw<.001f&&now>=waitAfterShot){Approach(dt);return;}
            }else if(unit.IsServer)Review(now);
            // Small staggered movements around the circle, never pursuit.
            if(!returning&&!moving&&draw<.001f&&!victim&&now>=nextStep){
                var outwards=guard*Q.Euler(0,Sin(scanOffset+stepCount*2.25f)*14,0);
                int occupied=0;
                foreach(var member in detail.soldiers)if(member&&member!=this&&!member.lost&&member.moving)occupied++;
                if(occupied>=2)nextStep=now+.56f+Repeat(seat*.23f,.55f);
                else if(!StepTo(outwards,false))nextStep=now+8;
            }
            float size=Rider.Size(seat);
            float kneel=1,steps=0,pace=0,lift=floorLift;
            Q slope=restPlane;
            V ground=transform.position-.645f*V.up;
            V ankleL=leftAnkle,ankleR=rightAnkle;
            float weight=0;
            if(moving){
                travel=Min(travel+dt,span);
                float t=travel/span,walkTime=span-.86f;
                float u=Clamp01((travel-.42f)/walkTime);
                float d=AdvanceAt(u);
                float rising=Smooth(travel/.615f),dropping=Smooth((span-travel)/.662f);
                kneel=1-rising*dropping;
                pace=Smooth(u/.213f)*Smooth((1-u)/.213f);
                ground=V.Lerp(start.ToLocalPosition(),stop.ToLocalPosition(),d);
                if(Transport.Surface(ground+V.up*.95f,1.85f,out V basePoint))ground=basePoint;
                facing=Q.Slerp(fromHeading,toHeading,Smooth((t-.18f)/.633f));
                slope=Q.Slerp(Q.Slerp(fromSlope,toSlope,d),facing,1-kneel);
                lift=Lerp(oldLift,newLift,d);
                ankleL=V.Lerp(oldLeft,leftAnkle,d);ankleR=V.Lerp(oldRight,rightAnkle,d);
                steps=d*Max(Max(.93f,stepLength/.896f),Q.Angle(fromHeading,toHeading)/102f);
                weight=Sin(PI*t);
                transform.SetPositionAndRotation(ground+V.up*.645f,facing);
                if(body){
                    float h=Lerp(1.566f,1.316f,kneel)*size;
                    body.center=new V(0,h*.5f-.645f,.043f);body.size=new V(.514f,h,.526f);
                }
                if(travel>=span){moving=false;nextLook=now+.15f;}
            }
            float h0=(seat&1)==1?.422f:.412f;
            float breath=Sin(now*(1.498f+seat*.049f)+scanOffset);
            float shift=Sin(now*.778f+scanOffset)*Sin(now*.346f+seat);
            float swing=Sin(steps*PI*2);
            float y=Lerp(.706f,h0,kneel)-.028f*pace*swing*swing+.005f*breath;
            V hips=new V(.023f*pace*swing+.018f*shift*kneel,y,.015f*shift+.023f*weight);
            V center=ground+V.up*(lift*kneel)+size*(slope*hips);
            person.Place(center,slope,size);
            var move=new Rider.Move{idx=seat,now=now,reach=1,hang=1,release=1,run=pace,
                kneel=kneel,patrol=Smooth((Time.time-detail.formedAt)/.78f),walk=steps,vertical=Q.Inverse(slope)*V.up,
                soleNormalL=ankleL,soleNormalR=ankleR,
                offset=hips-V.up*Lerp(.706f,h0,kneel)};
            if(moving)SetFeet(ref move);
            Present(ref move,dt);
            person.Pose(move);
            person.Render();
            Footing(ground,facing,kneel,pace,seat);
            if(!returning&&unit.IsServer)TryLaunch(now);
        }
    }
}
