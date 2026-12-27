using System;
using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Perimeter {
        internal float formedAt;
        // Reserve the whole landing pattern before the first rider exits.
        // Query these only when choosing a route or a new firing position.
        readonly GlobalPosition[] posts=new GlobalPosition[8];
        int booked;
        internal void Reserve(int seat,GlobalPosition p){
            booked|=1<<seat;posts[seat]=p;
        }
        static float GapSq(V a,V b){a-=b;return a.x*a.x+a.z*a.z;}
        static float PathGapSq(V from,V to,V spot){
            V path=to-from;path.y=0;
            float d=path.sqrMagnitude;
            return d<.0001f?GapSq(from,spot):GapSq(from+path*Clamp01(V.Dot(spot-from,path)/d),spot);
        }
        internal bool Room(int seat,V from,V p,float spread=2.55f){
            float min=spread*spread;
            for(int i=0;i<soldiers.Length;i++){
                if(i==seat)continue;
                var other=soldiers[i];
                if(other&&other.lost)continue;
                if((booked&(1<<i))!=0){
                    V post=posts[i].ToLocalPosition();
                    if(GapSq(p,post)<min)return false;
                    if(!other)continue;
                    V at=other.transform.position;
                    if(!other.holding){
                        // A runner can still be dropping to a knee as the next
                        // person leaves the line. Keep both routes clear.
                        const float lane=1.65f*1.65f;
                        if(PathGapSq(at,post,p)<lane||
                           PathGapSq(from,p,post)+.001f<Min(lane,GapSq(from,post))||
                           (GapSq(at,post)<1.5f*1.5f&&PathGapSq(from,p,at)+.001f<Min(lane,GapSq(from,at))))return false;
                    }
                }
                if(!other||!other.holding)continue;
                V next=other.stop.ToLocalPosition();
                V here=other.transform.position;
                if(GapSq(here,p)<min||other.moving&&GapSq(next,p)<min)return false;
                // A drifted rope can start inside this margin. Allow the
                // incoming soldier to move away, never closer or through it.
                if(PathGapSq(from,p,here)+.001f<Min(1.65f*1.65f,GapSq(from,here)))return false;
                if(other.moving&&PathGapSq(here,next,p)<min)return false;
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
        bool firstSet,onPost;
        float postedAt;
        void TakePost(){
            if(onPost||!unit||!person.Root)return;
            onPost=true;postedAt=Time.time;
            GroupContact();
            facing=guard;start=stop=end;
            nextStep=Time.time+Max(1.25f,beat[seat]);
            scanOffset=seat*1.71f;
            // Ammunition was restored from this passenger's seat on dismount.
            nextLook=Time.time+(AA?.20f+.04f*(seat%2):.14f+.035f*seat);
        }
        void OnLoss(){
            FadeExposure();
            if(footMark)footMark.enabled=false;
            victim=null;ForgetAssignment();
        }
        // Native optical scans still decide who sees whom, including LOS,
        // range, and scan cadence. Never seed the enemy HQ with a contact.
        float exposure,nextSample,revealUntil;
        void FadeExposure(){
            if(exposure!=0&&unit)unit.ModifyVisibility(-exposure);
            exposure=revealUntil=nextSample=0;
        }
        void Exposure(float now){
            if(now<nextSample)return;
            nextSample=now+.24f;
            float extra=0;
            if(!returning&&person.HasTube){
                float settled=cleared?Smooth((now-detail.formedAt-.7f-.14f*seat)/3.2f):0;
                if(rounds>0)extra=settled*460f+draw*160f;
                if(now<revealUntil)extra=Max(extra,910f*Smooth((revealUntil-now)/3f));
            }
            if(extra==exposure)return;
            unit.ModifyVisibility(extra-exposure);
            exposure=extra;
        }
        void OnDisable(){batch?.Remove(this);FadeExposure();ForgetAssignment();}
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
                if(V.Distance(pick,at)<.34f||!detail.Room(seat,at,pick))continue;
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
        // Give quiet posts independent clocks. A long frame no longer puts
        // every distant guard on the same deadline for the next breathing pose.
        static int idleSequence;
        readonly float phaseOffset=(unchecked(++idleSequence*2531)&4095)/4096f;
        float nextIdlePose,priorInterval;
        bool Due(float now){
            float interval=person.IdleInterval(seat);
            if(interval==0){priorInterval=0;return true;}
            if(priorInterval==interval&&now<nextIdlePose&&nextIdlePose-now<=interval)return false;
            priorInterval=interval;
            nextIdlePose=now+interval-Repeat(now+phaseOffset*interval,interval);
            return true;
        }
        // Guard breathing and weight shift depend on time and seat only.
        // All terrain fitting and simulation stay local to the unit.
        static readonly V[] shifts=new V[8];
        static readonly int[] shiftFrames=new int[8];
        static V ReadyShift(int index,float now,float phase){
            int frame=Time.frameCount;
            if(shiftFrames[index]!=frame){
                float breath=Sin(now*(1.498f+index*.049f)+phase);
                float shift=Sin(now*.778f+phase)*Sin(now*.346f+index);
                shifts[index]=new V(.018f*shift,Lerp(.706f,(index&1)==1?.422f:.412f,1)+.005f*breath,.015f*shift);
                shiftFrames[index]=frame;
            }
            return shifts[index];
        }
        void Guard(float dt){
            if(detail==null)return;
            dt=Min(dt,.1f);
            float now=Time.time;
            bool server=unit.IsServer;
            if(server)Exposure(now);
            if(abortAt>=0){Brace(dt);return;}
            if(returning){
                victim=null;ForgetAssignment();
                if(!moving&&draw<.001f&&now>=waitAfterShot){Approach(dt);return;}
            }else if(server)Review(now);
            // Small staggered movements around the circle, never pursuit.
            if(cleared&&!returning&&!moving&&draw<.001f&&!victim&&now>=nextStep){
                var outwards=guard*Q.Euler(0,Sin(scanOffset+stepCount*2.25f)*14,0);
                int occupied=0;
                foreach(var member in detail.soldiers)if(member&&member!=this&&!member.lost&&member.moving)occupied++;
                if(occupied>=2)nextStep=now+.56f+Repeat(seat*.23f,.55f);
                else if(!StepTo(outwards,false))nextStep=now+8;
            }
            // Simulation, sight checks, movement and every launch keep their normal cadence.
            // Only subpixel breathing and glances at settled posts may be throttled.
            bool resting=!moving&&!returning&&!victim&&cleared&&draw==0&&shock==0&&now>waitAfterShot&&
               now-postedAt>1.2f&&fixedMark;
            if(resting){
                if(!Due(now))return;
                if(QuickPost(now))return;
            }else priorInterval=0;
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
                kneel=kneel,patrol=Smooth((Time.time-postedAt)/.78f),walk=steps,vertical=Q.Inverse(slope)*V.up,
                soleNormalL=ankleL,soleNormalR=ankleR,
                offset=hips-V.up*Lerp(.706f,h0,kneel)};
            if(moving)SetFeet(ref move);
            Present(ref move,dt);
            if(resting)person.Posture(in move);
            else person.Pose(move);
            person.Render();
            Footing(ground,facing,kneel,pace,seat);
            if(!returning&&server)TryLaunch(now);
        }
        bool QuickPost(float now){
            if(!person.Uniform)return false;
            // No target, motion, recovery, launcher, or contact changes.
            // The guard/visibility logic above has already run at full speed.
            var hips=ReadyShift(seat,now,scanOffset);
            var size=Rider.Size(seat);
            var ground=transform.position-.645f*V.up;
            person.Place(ground+V.up*floorLift+size*(restPlane*hips),restPlane,size);
            var move=new Rider.Move{idx=seat,now=now,reach=1,hang=1,release=1,kneel=1,patrol=1,
                vertical=Q.Inverse(restPlane)*V.up,soleNormalL=leftAnkle,soleNormalR=rightAnkle,
                offset=hips-V.up*Lerp(.706f,(seat&1)==1?.422f:.412f,1)};
            if(lastAim.sqrMagnitude>.5f)move.sight=Q.Inverse(person.Root.rotation)*lastAim;
            settled=0;
            person.Posture(in move);
            person.Render();
            return true;
        }
    }
}
