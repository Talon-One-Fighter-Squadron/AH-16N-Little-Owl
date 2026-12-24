using UnityEngine;
using HarmonyLib;
using static UnityEngine.Mathf;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using System.Collections.Generic;
namespace AH16N {
    public sealed partial class LittleOwl {
        // Native unit registration covers ejections and save restores. A
        // sleeping pilot stays registered until the game retires the unit.
        internal static readonly List<PilotDismounted> Pilots=new List<PilotDismounted>(16);
        static void PilotRegistered(Unit __0){
            if(__0 is PilotDismounted p&&!Pilots.Contains(p))Pilots.Add(p);
        }
        static void PilotRemoved(Unit unit){
            if(unit is PilotDismounted p)Pilots.Remove(p);
        }
        static void ForgetPilots(){Pilots.Clear();}
    }
    // Animate the pilot who is actually down. No duplicate unit or copied mesh.
    internal sealed partial class RescuePilot {
        internal const float SeatTime=2.74f,MoveTime=3.45f;
        static readonly System.Reflection.FieldInfo previousVelocity=AccessTools.Field(typeof(PilotDismounted),"velocityPrev");
        static readonly AccessTools.FieldRef<PilotDismounted,bool> waterFlag=AccessTools.FieldRefAccess<PilotDismounted,bool>("inWater"),
            caught=AccessTools.FieldRefAccess<PilotDismounted,bool>("captured");
        static readonly AccessTools.FieldRef<PilotDismounted,float> landed=AccessTools.FieldRefAccess<PilotDismounted,float>("landedTime");
        readonly Aircraft owner;
        internal readonly PilotDismounted p;
        internal readonly bool Water;
        internal readonly float Mass;
        internal bool AtSide {get;private set;}
        // A completed animation must belong to this particular survivor.
        // An empty recall, a release mid-swim or a skipped seating pose
        // cannot be treated as a handoff just because the cable is docked.
        internal bool InBasket {get;private set;}
        internal bool EnteredCabin {get;private set;}
        readonly float side;
        internal float BoardingSide=>side;
        readonly PilotDismounted.PilotState oldPose;
        readonly Transform hip,chest,neck;
        readonly Transform[] bones;
        readonly Q[] original;
        readonly V hipHome;
        readonly Armature[] legs=new Armature[2],arms=new Armature[2];
        readonly bool wasKinematic;
        readonly Animator anim;
        readonly V fromHip;
        readonly Q fromRotation;
        struct Walk {
            internal GlobalPosition floor;
            internal V up;
            internal Q face;
            internal float time,phase,gait,stroke;
        }
        Walk last,walk;
        V walkingVelocity;
        const float SwimCruise=1.05f, HandReach=.30f;
        V gripOffset,railVelocity;
        GlobalPosition lastEdge;
        float gripDepth;
        float step,lastTick,aboard;
        bool owned;
        bool Captured=>caught(p);
        internal bool Valid=>owned&&p&&p.rb&&!p.disabled&&p.IsServer&&p.animationState!=PilotDismounted.PilotState.dead&&
            owner&&owner.NetworkHQ==p.NetworkHQ&&p.IsSlung()&&!HandedOff;
        static float Ease(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
        static V Flat(V v)=>new V(v.x,0,v.z);
        static V Edge(V origin,Q q,float dir)=>origin+Flat(q*new V(dir*.681f,0,-.131f));
        static bool Stand(V near,bool water,out V foot,out V normal){
            return RescueCable.Surface(near+V.up*1.8f,3.75f,out foot,out normal,out bool wet)&&wet==water&&normal.y>.74f;
        }
        // Only claim a short, traversable path. No walking through a wall or
        // climbing a quay from the sea. Recheck each step if the basket drifts.
        static bool Clear(V pos,V dest,bool water, out V start){
            if(!Stand(pos,water,out start,out _))return false;
            V last=start;
            V line=Flat(dest-pos);
            int count=Max(1,CeilToInt(line.magnitude/.46f));
            for(int i=1;i<=count;i++){
                V next=start+line*(i/(float)count);next.y=last.y;
                if(!Stand(next,water,out V hit,out _)||Abs(hit.y-last.y)>.37f)return false;
                V offset=V.up*(water?.15f:.52f);
                if(Physics.Linecast(last+offset,hit+offset,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore))return false;
                last=hit;
            }
            return Abs(last.y-dest.y)<.51f;
        }
        // After 35 s the game parks landed pilots (including swimmers) by
        // switching off their physics and Behaviour. Unit.disabled means
        // a casualty, Behaviour.enabled alone cannot tell us that.
        internal static bool Available(Aircraft a,PilotDismounted pilot){
            return pilot&&pilot.gameObject.activeInHierarchy&&(pilot.enabled||pilot.NetworkisKinematic)&&
                pilot.rb&&!pilot.disabled&&pilot.IsServer&&a.NetworkHQ&&pilot.NetworkHQ==a.NetworkHQ&&
                !pilot.IsSlung()&&pilot.NetworkunitState!=Unit.UnitState.Returned&&
                pilot.animationState!=PilotDismounted.PilotState.dead&&!caught(pilot);
        }
        internal static bool Eligible(Aircraft a,PilotDismounted pilot,out bool afloat){
            afloat=false;
            if(!Available(a,pilot))return false;
            afloat=waterFlag(pilot);
            if(afloat)return true;
            bool down=landed(pilot)>0;
            return (down||pilot.animationState==PilotDismounted.PilotState.landing)&&Abs(pilot.rb.linearVelocity.y)<=2.75f;
        }
        internal static float PickupReach(bool water)=>water?10:13;
        internal static bool PathToBasket(V pos,V bottom,Q orientation,bool water,out float side,out V start){
            V delta=pos-bottom;
            side=V.Dot(delta,orientation*V.right)>=0?1:-1;
            start=default;
            return Abs(delta.y)<=1.8f&&Clear(pos,Edge(bottom,orientation,side),water,out start);
        }
        internal static RescuePilot Find(Aircraft a,V bottom,bool water,Q orientation){
            if(!a.NetworkHQ||!a.IsServer)return null;
            float best=PickupReach(water);PilotDismounted chosen=null;
            V aim=default;float dir=1;
            foreach(var pilot in LittleOwl.Pilots){
                if(!pilot||!pilot.rb)continue;
                V pos=pilot.rb.position,delta=pos-bottom;
                float d=Flat(delta).magnitude;
                if(d>best||!Eligible(a,pilot,out _)||!PathToBasket(pos,bottom,orientation,water,out float s,out V start))continue;
                chosen=pilot;dir=s;best=d;aim=start;
            }
            if(!chosen)return null;
            var r=new RescuePilot(a,chosen,water,dir,aim);
            return r.Claim()?r:null;
        }
        RescuePilot(Aircraft a,PilotDismounted pilot,bool water,float dir,V start){
            owner=a;p=pilot;Water=water;side=dir;
            Mass=Clamp(p.GetMass(),55,145);oldPose=p.animationState;
            wasKinematic=p.NetworkisKinematic;
            anim=p.GetComponentInChildren<Animator>(true);
            var nodes=p.GetComponentsInChildren<Transform>(true);
            // Get each native name once, preserving the first match from the
            // original hierarchy scan even when the pilot has duplicate names.
            var names=new string[nodes.Length];
            for(int i=0;i<nodes.Length;i++)names[i]=nodes[i].name;
            Transform Joint(string name){
                int i=System.Array.IndexOf(names,name);
                return i>=0?nodes[i]:null;
            }
            hip=Joint("pelvis");chest=Joint("chest");neck=Joint("neck");
            if(!hip||!chest||!neck)return;
            hipHome=hip.localPosition;
            bones=hip.GetComponentsInChildren<Transform>(true);
            original=System.Array.ConvertAll(bones,x=>x.localRotation);
            fromHip=hip.position-start;fromRotation=hip.rotation;
            last=walk=new Walk{floor=start.ToGlobalPosition(),up=V.up,face=Q.Euler(0,p.transform.eulerAngles.y,0)};
            lastTick=Time.fixedTime;
            for(int i=0;i<2;i++){
                string s=i==0?"_L":"_R";
                arms[i]=new Armature(Joint("upperarm"+s),Joint("forearm"+s),Joint("hand"+s),Joint("hand"+s+"_end"));
                legs[i]=new Armature(Joint("thigh"+s),Joint("shin"+s),Joint("foot"+s),Joint("foot"+s+"_end"));
            }
        }
        bool Claim(){
            if(!hip||!chest||!neck||!arms[0].Works||!arms[1].Works||!legs[0].Works||!legs[1].Works){
                LittleOwl.Log.LogWarning("Rescue pilot skeleton not recognized. Leaving the pilot at the surface.");return false;
            }
            p.AttachOrDetachSlingHook(owner,true);
            p.NetworkisKinematic=true;
            p.SetCollidable(false);
            if(anim)anim.enabled=false;
            owned=true;
            return true;
        }
        internal bool Advance(V bottom,Q rot,float dt){
            V here=walk.floor.ToLocalPosition(),goal=Edge(bottom,rot,side);
            V diff=Flat(goal-here);float gap=diff.magnitude;
            if(gap>15||Abs(here.y-bottom.y)>1.18f)return false;
            last=walk;lastTick=Time.fixedTime;
            walk.time+=dt;
            V line=diff.normalized;
            // Keep yaw planar even when the two headings are exactly opposed.
            // Inside a short stride a moving basket may require backing up.
            V inward=Flat(rot*V.right)*-side;
            float heading=LerpAngle(Atan2(inward.x,inward.z)*Rad2Deg,Atan2(line.x,line.z)*Rad2Deg,(Water?Ease(gap,.56f,1.13f):Ease(gap,.17f,.67f)));
            if(Water){
                float yaw=SmoothDampAngle(walk.face.eulerAngles.y,heading,ref turnSpeed,.215f,131,dt);
                walk.face=Q.Euler(0,yaw,0);
            }else walk.face=Q.RotateTowards(walk.face,Q.Euler(0,heading,0),dt*214);
            float alignment=V.Dot(walk.face*V.forward,line);
            // Two speed pulses per stroke. The arm pull is gentler than the
            // kick, with momentum carrying the pilot through the glide.
            V travel;float dist=0;
            if(Water){
                float kick=1+walk.stroke*(.135f*Cos(walk.phase-4.86f)+.15f*Cos(2*walk.phase-3.48f));
                // Track the rail itself, including yaw. Filter out the small
                // oscillations from the floats and survive world origin shifts.
                if(last.time>0){
                    V drift=Flat(goal-lastEdge.ToLocalPosition())/dt;
                    railVelocity=V.Lerp(railVelocity,V.ClampMagnitude(drift,1.1f),1-Exp(-dt*7f));
                }
                lastEdge=goal.ToGlobalPosition();
                // A braking curve relative to the sea can reach equilibrium
                // just short of a receding basket. Finish the last stroke in
                // rail space, with a bounded kick and a separate sideways scull.
                float closing=V.Dot(line,railVelocity);
                float effort=Ease(closing,.24f,.96f)*Ease(alignment,.32f,.89f);
                float cruise=(SwimCruise+.22f*effort)*kick*InverseLerp(-.14f,.82f,alignment);
                V stroke=line*cruise;
                V scull=railVelocity+V.ClampMagnitude((diff-railVelocity*dt)*2.35f,.83f);
                V desired=V.Lerp(scull,stroke,Ease(gap,.54f,1.22f));
                V swim=V.MoveTowards(walkingVelocity,V.ClampMagnitude(desired,1.36f),dt*Lerp(2.75f,1.23f,Ease(gap,.4f,1.36f)));
                travel=swim*dt;
                step=swim.magnitude;
            }else{
                float target=1.56f*Ease(gap,-.04f,.64f);
                target*=Lerp(Lerp(.56f,1,Clamp01(alignment)),InverseLerp(-.14f,.82f,alignment),Ease(gap,.49f,.76f));
                step=MoveTowards(step,target,dt*3.5f);
                dist=Min(step*dt,gap);
                travel=line*dist;
            }
            if(!Stand(here+travel,Water,out V newpos,out V n)||Abs(newpos.y-here.y)>.27f)return false;
            V off=V.up*(Water?.16f:.43f);
            if(Physics.Linecast(here+off,newpos+off,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore))return false;
            walk.up=V.Slerp(walk.up,n,dt*9);
            walk.floor=newpos.ToGlobalPosition();
            walkingVelocity=travel/Max(dt,.0001f);
            if(Water){
                // Scull in place until facing the basket. Begin braking
                // before reaching for the rail, even with a moving basket.
                float drive=Ease(V.Dot(walkingVelocity,walk.face*V.forward),.08f,.56f)*Ease(gap,.34f,1.26f);
                walk.stroke=SmoothDamp(walk.stroke,drive,ref strokeSpeed,.235f,4f,dt);
                walk.phase+=dt*Lerp(TreadRate,3.62f,walk.stroke);
            }else walk.phase+=dist*(2*PI/1.28f)*(alignment<-.1f?-1:1);
            walk.gait=MoveTowards(walk.gait,Clamp01(step/(Water?SwimCruise:1.3f)),dt*3.5f);
            // The water-side grip is a reach from a moving swimmer. Requiring
            // a full stop before reaching the rail makes a slow drift outrun them.
            V miss=Flat(newpos-goal);
            bool reached=Water?miss.sqrMagnitude<=HandReach*HandReach:
                miss.sqrMagnitude<.085f*.085f&&step<.23f;
            AtSide=reached&&V.Dot(walk.face*V.forward,inward.normalized)>.92f&&walk.time>.42f;
            if(Water&&AtSide){
                gripOffset=miss;
                gripDepth=newpos.y-bottom.y;
            }
            return true;
        }
        void RestoreBones(){
            for(int i=0;i<bones.Length;i++)if(bones[i])bones[i].localRotation=original[i];
            hip.localPosition=hipHome;
        }
        // Each walk cycle has a stance arc and a separate return arc. The
        // return heel rises first. On water, switch to a head-up breaststroke.
        internal void Animate(Aircraft aircraft,Transform box,float u,float exit){
            // Lerp only the most recent simulation step. This saturates while
            // waiting at the rail and survives an origin shift between ticks.
            float f=Clamp01((Time.time-lastTick)/Max(.0001f,Time.fixedDeltaTime));
            V here=V.Lerp(last.floor.ToLocalPosition(),walk.floor.ToLocalPosition(),f);
            V up=V.Slerp(last.up,walk.up,f);
            Q face=Q.Slerp(last.face,walk.face,f);
            if(Water&&u>0&&u<.79f){
                // Keep the reach continuous from the last swimming pose.
                // Once held, the hands travel with the basket while the body
                // closes the remaining few centimetres before the pull-up.
                // Carry the last kick into the pull. Match the incoming speed
                // at first contact and the speed of the basket at the end.
                const float catchEnd=.155f;
                float progress=Clamp01(u/catchEnd);
                V momentum=V.ClampMagnitude(walkingVelocity-railVelocity,1.08f)*(catchEnd*SeatTime);
                V hold=Edge(box.position,box.rotation,side)+gripOffset*(1-Ease(u,0,catchEnd))
                     +momentum*(progress*(1-progress)*(1-progress));
                hold.y=here.y+Clamp(box.position.y+gripDepth-here.y,-.15f,.15f);
                // The rail and swimmer now use the same interpolated tick.
                // Carry the incoming stroke through the handoff only once.
                float elapsed=u*SeatTime;
                here=V.Lerp(here+walkingVelocity*Min(elapsed,.10f),hold,Ease(elapsed,0,.10f));
                // A turn can still have momentum on first contact. Bring
                // the chest square to the rail with the incoming yaw rate.
                const float settle=.17f;
                float t=Clamp01(u/settle);
                float angle=V.SignedAngle(face*V.forward,Flat(box.right)*-side,V.up);
                float yaw=angle*t*t*(3-2*t)+turnSpeed*(settle*SeatTime)*t*(1-t)*(1-t);
                face=Q.Euler(0,yaw,0)*face;
            }
            // Advance stops at the rail. Carry its clock into the first
            // part of boarding until the feet actually leave the water.
            float phase=Lerp(last.phase,walk.phase,f)+(Water?u*SeatTime*TreadRate:0);
            float gait=Lerp(last.gait,walk.gait,f)*(1-Ease(u,0,.19f));
            float blend=Max(Ease(Lerp(last.time,walk.time,f),0,.51f),Ease(u,0,.2f));
            float distance=Flat(Edge(box.position,box.rotation,side)-here).magnitude;
            float cycle=Repeat(phase/(2*PI),1);
            float stroke=Water?Lerp(last.stroke,walk.stroke,f)*(1-Ease(u,0,.115f)):0;
            // A pilot already beside the basket may still be facing away.
            // Finish the turn before extending either arm toward the rail.
            float catchRail=Water?Ease(V.Dot(face*V.forward,box.right)*-side,.38f,.91f):Ease(u,.015f,.235f);
            if(Water&&u>0)catchRail=Lerp(catchRail,1,Ease(u,0,.09f));
            float pull=Ease(cycle,.12f,.445f)*(1-Ease(cycle,.445f,.8f));
            float stand=Ease(u,.082f,.36f),enter=Ease(u,.284f,.83f),seated=Ease(u,.343f,.591f);
            // Keep the hips above the float until they have passed inside it.
            // Settle onto the floor before the shoulders finish the turn.
            float settleSeat=0;
            if(Water&&u>0&&u<1){
                enter=Ease(u,.262f,.695f);
                seated=Ease(u,.415f,.59f);
                settleSeat=Ease(u,.545f,.628f)*(1-Ease(u,.628f,.755f));
            }
            // As the near float submerges, the top rail rolls toward the
            // swimmer. End the forward reach during the pull, before head height.
            float lean=Ease(u,.018f,.19f)*(1-Ease(u,.198f,Water?.316f:.368f));
            float turn=Ease(exit,.025f,.284f),stepIn=Ease(exit,0,.064f);
            float brace=Ease(exit,.077f,.33f)*(1-Ease(exit,.765f,1));
            float crouch=Ease(exit,.316f,.546f)*(1-Ease(exit,.835f,1));
            float climb=Sin(PI*Ease(u,.095f,.78f));
            Swimming=Water?Max(stroke,.5f*(1-Ease(u,.015f,.39f))):0;
            aboard=Ease(u,.21f,.69f);
            // The torso remains in the water while treading. Reach the rail
            // before pulling up, without straightening through the float.
            float rise=Water?Lerp(-.348f+.014f*Sin(phase),-.21f+.024f*pull,stroke):.865f+.036f*gait*Cos(phase*2);
            V approach=here+V.up*rise;
            V seat=box.TransformPoint(new V(0,.184f,-.205f));
            V railSide=box.TransformPoint(new V((Water?.399f:.446f)*side,Water?.454f:.434f,-.058f));
            V hips=V.Lerp(V.Lerp(approach,railSide,stand),seat,enter);
            hips.y=Lerp(Lerp(approach.y,railSide.y,stand),seat.y,seated)+.017f*climb-.013f*settleSeat;
            var craft=aircraft.transform;
            V pos=V.Lerp(hips,craft.TransformPoint(Path(weightShift,exit)),stepIn);
            pos=V.Lerp(here+fromHip,pos,blend);
            Q home=Q.Slerp(face,box.rotation,Ease(u,.352f,.79f));
            home=Q.Slerp(home,craft.rotation*Q.Euler(0,-90,0),turn);
            // Send the legs through the low side first. Lean away from the
            // fixed spreader until the helmet is beneath the crossbar.
            float tuck=Ease(u,Water?.153f:.18f,Water?.304f:.35f)*(1-Ease(u,.46f,.604f));
            float pitch=Lerp(Water?16+stroke*(55-9*pull):7,6,seated)+lean*12-tuck*(Water?20:11)+brace*23+crouch*6;
            pitch+=5.4f*settleSeat;
            float breathing=.95f*Sin(Time.time*2.78f)*seated;
            float roll=Water?1.55f*Sin(phase)*stroke:3*Sin(phase)*gait;
            Q hipQ=home*Q.Euler(pitch,(1-stand)*gait*Sin(phase)*(Water?1.5f:4),roll*(1-seated)+brace*4*Sin(PI*4*exit));
            // Sweep the hips in first while the shoulders stay on the
            // boarding side. Straighten only once the helmet clears the bar.
            float duck=Water?Ease(u,.308f,.479f)*(1-Ease(u,.545f,.745f)):0;
            if(duck>0)hipQ=Q.AngleAxis(-side*17f*duck,box.forward)*hipQ;
            p.transform.SetPositionAndRotation(pos,home);
            RestoreBones();
            hip.SetPositionAndRotation(pos,Q.Slerp(fromRotation,hipQ,blend));
            chest.localRotation=Q.Slerp(chest.localRotation,Q.Euler(5+lean*8+brace*11+crouch*7-14*stroke+breathing,
                Sin(phase)*gait*(Water?2:6)*(1-stand)-12*Sin(turn*PI),-stroke*2*Cos(phase)),blend);
            neck.localRotation=Q.Slerp(neck.localRotation,Q.Euler(-7-39*stroke-lean*3-brace*15+7*pull*stroke+
                (Water?8*tuck+3*settleSeat+6*duck:0),-19*Sin(PI*turn)+brace*6,0),blend);
            float swimming=Water?1-Ease(u,.075f,.315f):0;
            float trailingBoot=Water?1-Ease(u,.38f,.49f):0;
            float stepStart=Water?.049f:.097f,stepEnd=Water?.355f:.315f;
            for(int i=0;i<2;i++){
                float k=i==0?-1:1;
                float theta=phase+i*PI,t=Repeat(theta/(2*PI),1);
                float stepUp=Sin(PI*Clamp01((t-.5f)*2));
                float z=t<.5f?.31f-1.24f*t:Lerp(-.31f,.31f,Ease(t,.5f,1));
                V stride=face*new V(k*.104f,0,z*gait+.01f);
                V foot=here+stride+V.up*(.115f+.155f*stepUp*gait-V.Dot(stride,up)/Max(.6f,up.y));
                V hand=approach+face*new V(.238f*k,.024f+.075f*Abs(Cos(theta))*gait,.12f-z*.89f*gait);
                V elbow=new V(k*.67f,-.46f,-.615f),knee=new V(k*.22f,.78f,1);
                V fingers=new V(-k*.38f,-.73f,.48f).normalized;
                V boot=new V(0,-.16f,1);
                float catchHand=catchRail;
                float delay=k==side?0:Water?.073f:.086f;
                if(Water&&u<stepEnd+delay){
                    float offset=.009f*k*side;
                    V tread=new V(k*(.137f+.065f*Cos(phase)),-.071f+.022f*Sin(theta),.245f+.035f*Sin(phase));
                    V paddle=V.Lerp(tread,Mirror(Path(scull,Repeat(cycle+offset,1)),k),stroke);
                    hand=arms[i].Shoulder+face*paddle;
                    hand.y=here.y+paddle.y;
                    V flutter=new V(k*(.165f+.046f*Sin(theta)),-.645f+.073f*Cos(theta),-.198f+.122f*Sin(theta));
                    foot=approach+face*V.Lerp(flutter,Mirror(Path(frog,Repeat(cycle-offset,1)),k),stroke);
                    knee=V.Lerp(knee,V.Lerp(new V(k*.53f,.13f,1),new V(k*.43f,-1,.12f),stroke),swimming);
                    elbow=V.Lerp(elbow,new V(k,-.33f,-.30f),swimming);
                    // Roll the palms forward as they meet under the chin.
                    float sweep=Sin(phase)*.18f-pull*.22f+.30f*Ease(cycle,.405f,.56f)*(1-Ease(cycle,.59f,.75f));
                    fingers=V.Lerp(fingers,new V(k*Lerp(-.21f,sweep,stroke),-.24f-.49f*pull*stroke,1),swimming);
                    float flare=Ease(cycle,.39f,.585f)*(1-Ease(cycle,.62f,.805f));
                    boot=V.Lerp(boot,V.Lerp(new V(.19f*k,-.74f,.62f),new V(k*(.14f+.6f*flare),-.77f,-1+.9f*flare),stroke),swimming);
                    // Let one hand take the weight before the second lands.
                    float reach=k==side?.065f:0;
                    catchHand=Max(catchRail*(1-Ease(distance,.103f+reach,.481f+reach)),Ease(u,0,.13f));
                }
                V lip=box.TransformPoint(new V(side*.268f,.378f,k*side*.066f+.114f));
                V seatedFoot=box.TransformPoint(new V(k*.118f,.171f,.421f));
                foot=V.Lerp(foot,lip,Ease(u,stepStart+delay,stepEnd+delay));
                foot=V.Lerp(foot,seatedFoot,Ease(u,(Water?stepEnd:.314f)+delay,.68f+delay));
                V rail=box.TransformPoint(new V(side*.321f,.35f,k*side*.231f));
                V rest=box.TransformPoint(new V(k*.326f,.266f,.045f));
                float swap=Ease(u,k==side?.418f:.534f,k==side?.764f:.875f);
                V palm=V.Lerp(rail,rest,swap)+box.up*(.107f*Sin(PI*swap));
                V grasp=new V(-k*.18f,-.88f,.287f);
                if(Water&&u<.32f)grasp=V.Slerp(new V(-k*.11f,-.12f,.98f),grasp,Ease(u,.126f,.32f));
                V palmVector=V.Slerp(fingers,grasp,catchHand);
                hand=V.Lerp(hand,palm-home*palmVector.normalized*.086f,catchHand);
                if(exit>.00001f){
                    // Separate timings for the supporting and advancing limbs.
                    V step=Path(i==0?stepLeft:stepRight,exit);
                    V grip=Path(i==0?palmLeft:palmRight,exit);
                    foot=V.Lerp(foot,craft.TransformPoint(step),stepIn);
                    float takeDoor=Ease(exit,i==0?.167f:.359f,i==0?.318f:.534f);
                    palmVector=V.Slerp(palmVector,new V(k*.089f,-.33f,.84f),takeDoor);
                    hand=V.Lerp(hand,craft.TransformPoint(grip)-home*palmVector.normalized*.088f,stepIn);
                    elbow=V.Lerp(elbow,new V(k*.865f,-.55f,-.32f),stepIn);
                    knee=V.Lerp(knee,new V(k*.41f,.42f,1),stepIn);
                }
                legs[i].Guide(foot,home*knee,home*boot,blend,true,trailingBoot);
                arms[i].Reach(hand,home,elbow,home*palmVector,blend,k,swimming);
            }
            SetCabinFade(Ease(exit,.859f,.993f));
            if(AtSide&&exit==0&&u>=.90f&&(hip.position-seat).sqrMagnitude<.12f*.12f)InBasket=true;
            if(InBasket&&exit>=.93f&&(craft.InverseTransformPoint(hip.position)-Path(weightShift,1)).sqrMagnitude<.40f*.40f)EnteredCabin=true;
        }
        internal void Release(V inherited){
            // An airbase can return the pilot while our boarding animation
            // is running. The game keeps that object for two more seconds.
            if(owned&&p&&HandedOff){
                if(!p.disabled&&p.NetworkunitState!=Unit.UnitState.Returned)
                    LittleOwl.Log.LogWarning("Another unit claimed the pilot before the Owl finished boarding.");
                FinishVisuals();
                return;
            }
            ClearCabinFade();
            if(!owned||!p||!p.rb)return;
            owned=false;
            if(!p.IsServer)return;
            RestoreBones();
            bool dead=p.disabled||p.animationState==PilotDismounted.PilotState.dead;
            V pos=p.transform.position;
            bool near=RescueCable.Surface(pos+V.up*.63f,1.23f,out V surface,out _,out bool wet);
            bool dry=near&&!wet&&pos.y>=surface.y-.08f&&pos.y<=surface.y+.51f;
            bool afloat=near&&wet&&Abs(pos.y-surface.y)<.39f;
            // Native detach wakes the pilot, enables interpolation and enters
            // the parachuting state. Never re-freeze an airborne survivor.
            p.AttachOrDetachSlingHook(owner,false);
            if(anim)anim.enabled=true;
            if(dead)p.SetPilotState(PilotDismounted.PilotState.dead);
            else{
                if(dry){
                    // Native capsule bottom is 0.40 m below the pilot root.
                    if(pos.y<surface.y+.402f){
                        pos.y=surface.y+.402f;
                        p.rb.position=pos;
                    }
                    p.SetPilotState(PilotDismounted.PilotState.landing);
                }else if(afloat){
                    waterFlag(p)=true;
                    if(Water)p.SetPilotState(oldPose);
                }
                p.SetCollidable(true);
            }
            V velocity=V.Lerp(walkingVelocity,V.ClampMagnitude(inherited,28),aboard);
            bool settled=wasKinematic&&!dead&&dry&&aboard<.01f&&velocity.sqrMagnitude<.01f;
            if(settled)velocity=V.zero;
            if(!p.rb.isKinematic)p.rb.linearVelocity=velocity;
            // TooMuchForce compares consecutive dynamic frames. A suspended
            // pilot has no such history, so seed only the release sample.
            previousVelocity?.SetValue(p,(V?)velocity);
            if(settled)p.NetworkisKinematic=true;
        }
        sealed class Armature {
            readonly Transform root,mid,tip,end;
            internal V Shoulder=>root.position;
            internal Transform Wrist=>tip;
            internal bool Works=>root&&mid&&tip&&end;
            internal Armature(Transform a,Transform b,Transform c,Transform d){root=a;mid=b;tip=c;end=d;}
            V lastReach;
            bool reaching;
            internal void Reach(V point,Q heading,V reference,V fingers,float weight,float side,float swim=0){
                // A vertical elbow pole becomes singular when the wrist passes
                // directly below the shoulder. Define the working plane using
                // the actor's transverse axis and keep the wrist in front.
                V wrist=Q.Inverse(heading)*(point-root.position);
                // Guide the hand around the ribs when it comes off the rail.
                // Use a smooth clearance envelope, avoiding a square-root
                // cusp and a flipped elbow at the closest point to the chest.
                wrist.x=side*Clamp(side*wrist.x,-.119f,.294f);
                float pad=.045f+.194f*Exp(-19f*(wrist.y*wrist.y+wrist.x*wrist.x));
                float delta=wrist.z-pad;
                wrist.z=.5f*(wrist.z+pad+Sqrt(delta*delta+.000784f));
                wrist=V.ClampMagnitude(wrist,.44f);
                if(reaching){
                    float dt=Min(.1f,Time.deltaTime);
                    wrist=V.RotateTowards(lastReach,wrist,dt*5.12f,dt*1.54f);
                }
                reaching=true;lastReach=wrist;
                V plane=V.Cross(V.right,wrist.normalized);
                float spread=Abs(reference.x);
                V pole=plane+new V(side*(.27f+spread*.25f+.42f*swim),-.33f+.24f*swim,-.018f);
                Guide(root.position+heading*wrist,heading*pole,fingers,weight,false,swim);
            }
            internal void Guide(V point,V pole,V direction,float weight,bool leg=true,float swim=0){
                V aim=point-root.position;
                if(leg&&aim.sqrMagnitude<.29f*.29f){
                    // Keep the calf clear of the thigh through the tucked
                    // step. Blend into the reach limit before full flexion.
                    float length=aim.magnitude;
                    float excess=Max(0,length-.219f);
                    float target=.219f+excess*excess*(.142f-excess)/(.071f*.071f);
                    if(length<.15f)aim+=V.down*(.078f*(1-Ease(length,.04f,.15f)));
                    aim=aim.normalized*target;
                }
                if(aim.sqrMagnitude<.00001f)return;
                V dir=aim.normalized;
                float a=V.Distance(root.position,mid.position),b=V.Distance(mid.position,tip.position);
                float r=Clamp(aim.magnitude,Abs(a-b)+.004f,a+b-.006f);
                float first=(a*a-b*b+r*r)/(2*r);
                V bend=V.ProjectOnPlane(pole,dir).normalized;
                if(bend.sqrMagnitude<.01f)bend=V.Cross(dir,V.right).normalized;
                V elbow=dir*first+bend*Sqrt(Max(0,a*a-first*first));
                root.rotation=Q.Slerp(root.rotation,Q.FromToRotation(mid.position-root.position,elbow)*root.rotation,weight);
                mid.rotation=Q.Slerp(mid.rotation,Q.FromToRotation(tip.position-mid.position,root.position+dir*r-mid.position)*mid.rotation,weight);
                if(swim>0){
                    // As the hand takes hold, keep the knuckles in front of the
                    // forearm. Let the boots trail the shin until clear of water.
                    V lower=(tip.position-mid.position).normalized;
                    // Roll into the limit over a small band to avoid a hard
                    // stop as each foot turns out for the kick.
                    float limit=leg?1.78f:.89f;
                    float angle=V.Angle(lower,direction)*Deg2Rad;
                    float excess=angle-limit;
                    if(excess>-.16f){
                        float soft=Max(0,.16f-excess);
                        float allowed=limit-soft*soft/.64f;
                        direction=V.Slerp(direction,lower,swim*(1-allowed/angle));
                    }
                }
                tip.rotation=Q.Slerp(tip.rotation,Q.FromToRotation(end.position-tip.position,direction)*tip.rotation,weight);
            }
        }
    }
}
