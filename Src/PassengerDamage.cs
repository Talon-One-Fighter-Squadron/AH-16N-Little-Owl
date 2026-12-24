using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Transport {
        // Observe the game's first solid linecast. No body colliders on the airframe,
        // no extra ray per shot, and no change to penetration, scoring or bullet travel.
        static readonly List<Transport> carriers=new List<Transport>(4);
        void WatchPassengers(){
            if(!carriers.Contains(this))carriers.Add(this);
        }
        void ForgetPassengers()=>carriers.Remove(this);
        internal static void ObserveFlight(List<CodeInstruction> code){
            var trace=AccessTools.Method(typeof(Physics),nameof(Physics.Linecast),
                new[]{typeof(V),typeof(V),typeof(RaycastHit).MakeByRefType(),typeof(int)});
            var args=AccessTools.Method(typeof(BulletSim.Bullet),nameof(BulletSim.Bullet.TrajectoryTrace)).GetParameters();
            int i=code.FindIndex(c=>c.Calls(trace));
            if(i<0||code[i].blocks.Count!=0||args.Length<7||args[5].ParameterType!=typeof(bool)||
               args[6].ParameterType!=typeof(float)||typeof(BulletSim.Bullet).IsValueType){
                LittleOwl.Log.LogWarning("Unsupported bullet sweep. Seated projectile hits unavailable.");return;
            }
            var round=new CodeInstruction(OpCodes.Ldarg_0);
            round.labels.AddRange(code[i].labels);
            code[i]=round;
            code.InsertRange(i+1,new[]{new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Ldarg_S,(byte)6),new CodeInstruction(OpCodes.Ldarg_S,(byte)7),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Transport),nameof(ObserveShot)))});
        }
        static bool ObserveShot(V start,V end,out RaycastHit impact,int mask,BulletSim.Bullet shot,WeaponInfo info,Unit owner,bool cosmetic,float dt){
            bool blocked=Physics.Linecast(start,end,out impact,mask);
            if(cosmetic||carriers.Count==0||info.pierceDamage<=0||dt<=0)return blocked;
            // No eligible passengers on our own aircraft. The stock linecast
            // above still runs for every segment, including outgoing rounds.
            if(carriers.Count==1&&ReferenceEquals(carriers[0].air,owner))return blocked;
            // The visual trace looks 1.5 steps ahead. Only test the distance the
            // bullet actually moved unless the game ends its flight this tick.
            V d=blocked?impact.point-start:shot.velocity*dt;
            float sq=d.sqrMagnitude;
            if(sq<.000001f)return blocked;
            Transport chosen=null;
            int slot=-1;
            float near=1f;
            for(int j=carriers.Count-1;j>=0;j--){
                var t=carriers[j];
                if(!t||!t.air||t.air==owner||!t.team||t.team.ammo<=0||!t.isActiveAndEnabled)continue;
                V a=t.transform.position-start;
                if((a-d*Clamp01(V.Dot(a,d)/sq)).sqrMagnitude>8.41f)continue;
                if(!t.air.LocalSim||!t.air.IsServer||t.roster==null||t.riders==null||!t.air.rb)continue;
                if(t.Repeated(shot))return blocked;
                for(int i=0;i<t.riders.Length;i++){
                    var r=t.riders[i];
                    if(r==null||!r.Root||t.active&&t.phase[i]>=2||!r.Intersect(start,d,ref near))continue;
                    chosen=t;slot=i;
                }
            }
            if(slot>=0){
                chosen.Remember(shot);
                float power=info.pierceDamage*Clamp(shot.velocity.sqrMagnitude/Max(1f,info.muzzleVelocity*info.muzzleVelocity),0,1.25f);
                chosen.Wound(slot,power*.385f,d.normalized);
            }
            return blocked;
        }
        // A bullet can begin the next step inside the same pose. Retain just
        // a few recent references, only on a transport that has actually been hit.
        struct Recent {internal BulletSim.Bullet shot;internal float expiry;}
        Recent[] hits;
        int hitIndex;
        bool Repeated(BulletSim.Bullet shot){
            if(hits!=null)for(int i=0;i<hits.Length;i++)
                if(ReferenceEquals(hits[i].shot,shot)&&Time.time<=hits[i].expiry)return true;
            return false;
        }
        void Remember(BulletSim.Bullet shot){
            if(hits==null)hits=new Recent[12];
            hits[hitIndex]=new Recent{shot=shot,expiry=Time.time+.2f};
            hitIndex=(hitIndex+1)%hits.Length;
        }
        void Wound(int i,float damage,V direction){
            var p=roster[i];
            p.health=Max(0,p.health-damage);
            if(p.health>0)return;
            var rb=air.rb;
            V velocity=rb.GetPointVelocity(riders[i].Root.position);
            ReleaseSeat(i,velocity,direction,false);
        }
        internal void Crash(V approach,float speed){
            if(speed<13||!Active||!air.LocalSim||!air.IsServer||roster==null||riders==null||team.ammo<=0)return;
            V motion=V.ClampMagnitude(approach,46f);
            motion.y=Clamp(motion.y,-4f,2f);
            for(int i=0;i<riders.Length;i++){
                if(riders[i]==null||!riders[i].Root)continue;
                if(active&&phase[i]>=2)continue; // the fast-line or ground transition owns this rider
                ReleaseSeat(i,motion,V.zero,true);
            }
        }
        void ReleaseSeat(int i,V velocity,V hit,bool crash){
            var passenger=roster[i];var person=riders[i];
            V outwards=transform.right*(i<3||i==7?-1:1);
            float bias=i>=6?1.85f:1f;
            V drift=transform.forward*(.42f*Cos(2.86f*i));
            V push=outwards*((crash?2.18f:1.64f)*bias)+drift+V.ProjectOnPlane(hit,outwards)*.58f;
            // Start at the exact last rendered pose, including a raised launcher.
            // Keep the manifest slot for later trips but retire only this body.
            person.Root.SetParent(null,true);
            DropTrack(passenger);
            passenger.health=passenger.airDraw=passenger.airHeld=passenger.airShock=passenger.seatTime=0;
            passenger.rounds=0;
            if(active)phase[i]=5;
            if((bool)passive.GetValue(team))air.ModifyCaptureStrength(-1);
            Debit(i,true);
            var collapse=person.Root.gameObject.AddComponent<LastPose>();
            collapse.FromSeat(person,i,velocity+push,outwards,crash);
            LittleOwl.Log.LogInfo("Squad seat "+i+" lost to "+(crash?"impact":"incoming fire")+", aboard "+team.ammo);
        }
    }
    internal sealed partial class Rider {
        // Compare the segment to the actual animated head, trunk, hips and limbs.
        // Work in pose coordinates so a bank or a gunner leaning out stays aligned.
        internal bool Intersect(V from,V travel,ref float near,float padding=0){
            var view=Root.worldToLocalMatrix;
            V a=view.MultiplyPoint3x4(from),d=view.MultiplyVector(travel);
            float sq=d.sqrMagnitude,limit=near;
            float bounds=padding>0?(1.17f+padding)*(1.17f+padding):1.35f;
            if(sq<1e-7f||(a+d*Clamp01(-V.Dot(d,a)/sq)).sqrMagnitude>bounds)return false;
            bool Sphere(V center,float radius){
                radius+=padding;
                V p=center-a;
                float dot=V.Dot(p,d),outside=p.sqrMagnitude-radius*radius;
                if(dot<=0&&outside>0)return false;
                float disc=dot*dot-outside*sq;
                if(disc<0)return false;
                float u=Max(0,(dot-Sqrt(disc))/sq);
                if(u>=limit)return false;
                limit=u;return true;
            }
            Sphere(poseP[0]+poseR[0]*V.up*.055f,.181f);
            Sphere(poseP[1]+poseR[1]*V.up*.153f,.207f);
            Sphere(poseP[1]+poseR[1]*V.up*.29f,.17f);
            Sphere(poseP[2]+poseR[2]*V.up*.105f,.142f);
            for(int k=4;k<=10;k+=6){
                Sphere((poseP[k]+poseP[k+1])*.5f,.095f);
                Sphere(poseP[k+1],.087f);
                Sphere((poseP[k+3]+poseP[k+4])*.5f,.123f);
                Sphere(poseP[k+4],.104f);
                Sphere((poseP[k+4]+poseP[k+5])*.5f,.093f);
            }
            if(limit>=near)return false;
            near=limit;return true;
        }
    }
}
