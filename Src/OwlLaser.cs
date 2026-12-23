using System;
using System.Reflection.Emit;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using NuclearOption.PhysicalHUD;

namespace AH16N {
    // Each equipped Owl keeps its own designation priorities. Never edit
    // the pilot's list, which also drives the TGP and other weapons.
    internal sealed class OwlLaser : MonoBehaviour {
        internal const float Scale=1.10f;
        Aircraft owner;
        WeaponManager wm;
        LaserDesignator designator;
        List<Unit> previous;
        readonly List<Unit> priority=new List<Unit>(2);
        readonly List<Unit> ready=new List<Unit>(4);
        readonly List<Unit> display=new List<Unit>(1);
        readonly List<(Missile m,Unit u)> airborne=new List<(Missile,Unit)>(2);
        readonly List<(Unit u,int shots)> history=new List<(Unit,int)>(16);
        readonly List<(Unit u,int tries)> eligible=new List<(Unit,int)>(4);
        Unit queued;
        float queueExpiry;
        int lastFireFrame=-100;
        float heldSince;
        // Choose the trigger mode once per press. Clearing the last track
        // during a guided pass must not start a stream of manual shots.
        bool guidedPress;
        bool TriggerActive=>Time.frameCount-lastFireFrame<=1;
        internal bool Manual=>wm&&wm.GetTargetList().Count==0&&(!guidedPress||!TriggerActive);
        // Only these two game definitions are tanks. Unknown vehicles and
        // modded units retain the normal one-per-spot behavior.
        static bool Tank(Unit u){
            if(!(u is GroundVehicle)||!u.definition)return false;
            string key=u.definition.jsonKey;
            return key=="MBT"||key=="MBT1";
        }
        bool CanPair(Unit u){
            if(Time.frameCount-lastFireFrame>1||Time.time-heldSince<.3f||!Tank(u)||Attempts(u)!=1)return false;
            for(int i=0;i<airborne.Count;i++)
                if(airborne[i].u==u)return airborne[i].m.timeSinceSpawn>=.28f;
            return false;
        }
        int Attempts(Unit target){
            for(int i=0;i<history.Count;i++)if(history[i].u==target)return history[i].shots;
            return 0;
        }
        void Committed(Missile missile,Unit u){
            if(queued==u)queued=null;
            airborne.Add((missile,u));
            for(int i=0;i<history.Count;i++){
                if(history[i].u!=u)continue;
                history[i]=(u,history[i].shots+1);return;
            }
            history.Add((u,1));
        }
        readonly List<(Unit u,GlobalPosition p,float angle,float distance,bool inRange)> contacts=new List<(Unit,GlobalPosition,float,float,bool)>(8);
        static readonly AccessTools.FieldRef<LaserDesignator,List<Unit>> LaserList=
            AccessTools.FieldRefAccess<LaserDesignator,List<Unit>>("targetList");
        GlobalPosition focus;
        float nextUpdate;
        internal int ReadyCount=>Math.Min(ready.Count,Math.Max(0,wm?.currentWeaponStation?.Ammo??0));

        internal string CountLabel=>Manual?"MANUAL":Labels[Math.Min(ReadyCount,Labels.Length-1)];
        static readonly string[] Labels=MakeLabels();
        static string[] MakeLabels(){
            var labels=new string[3];
            for(int i=0;i<labels.Length;i++)labels[i]=i+" LASED";
            return labels;
        }

        internal static void Install(Harmony h){
            HarmonyMethod Handler(string name)=>new HarmonyMethod(typeof(OwlLaser),name);
            h.Patch(AccessTools.Method(typeof(WeaponManager),"Fire"),prefix:Handler(nameof(AllowFire)));
            h.Patch(AccessTools.Method(typeof(WeaponManager),"SalvoFire"),prefix:Handler(nameof(FilterSalvo)));
            h.Patch(AccessTools.Method(typeof(WeaponStation),"LaunchMount"),prefix:Handler(nameof(CheckLaunch)));
            h.Patch(AccessTools.Method(typeof(LaserSeeker),"Initialize"),postfix:Handler(nameof(Assigned)));
            foreach(var type in new[]{typeof(HUDLaserGuidedState),typeof(PhysicalHUDLaserGuidedState)})
                h.Patch(AccessTools.DeclaredMethod(type,"UpdateWeaponDisplay"),prefix:Handler(nameof(FocusHud)),postfix:Handler(nameof(LaseCount)),transpiler:Handler(nameof(ScaleRing)));
        }
        internal static void Bind(Aircraft a){
            if(!a||a.TryGetComponent<OwlLaser>(out _))return;
            a.gameObject.AddComponent<OwlLaser>().owner=a;
        }
        // Let each game HUD size and colour its own ring. Adjust only the
        // APKWS angular radius before the stock scale and SHOOT cue are set.
        static IEnumerable<CodeInstruction> ScaleRing(IEnumerable<CodeInstruction> body){
            var field=AccessTools.Field(typeof(HUDWeaponState),"weaponInfo");
            var scale=AccessTools.Method(typeof(OwlLaser),nameof(Widen));
            foreach(var op in body){
                if(op.opcode==OpCodes.Stfld&&op.operand is System.Reflection.FieldInfo f&&f.Name=="currentMaxArc"){
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld,field);
                    yield return new CodeInstruction(OpCodes.Call,scale);
                }
                yield return op;
            }
        }
        // Both HUDs and the launch check use this angular radius. Flatten
        // the close-in curve, meeting the existing value and slope at 1.6 km.
        static float Ring(float stock){
            const float join=3.2f, nearScale=1.025f;
            if(stock<join){
                float t=stock/join;
                float t2=t*t;
                return join*nearScale*(.75f+.25f*t2*t2);
            }
            return stock*Mathf.SmoothStep(nearScale,Scale,Mathf.InverseLerp(join,6f,stock));
        }
        static float Widen(float stock,WeaponInfo wi)=>Hydra.Owns(wi)?Ring(stock):stock;
        static void FocusHud(Aircraft __0,ref List<Unit> __1,WeaponInfo ___weaponInfo,ref List<Unit> ___targetList,ref GlobalPosition ___knownPos){
            if(!Hydra.Owns(___weaponInfo)||!__0||!__0.TryGetComponent<OwlLaser>(out var ctl))return;
            // Legacy HUD caches this field. Physical HUD copies its argument
            // over the field every frame. Both must see the same lead.
            __1=___targetList=ctl.display;
            if(ctl.display.Count>0)___knownPos=ctl.focus;
        }
        static void LaseCount(Aircraft __0,WeaponInfo ___weaponInfo,TMPro.TMP_Text ___hint,Component ___noShoot,bool ___hidden){
            if(!Hydra.Owns(___weaponInfo)||!__0||!___hint||!__0.TryGetComponent<OwlLaser>(out var ctl))return;
            // Stock hides its range rings and hint together when no target
            // is selected. In manual mode restore just the existing text.
            if(___hidden){
                var station=ctl.wm?ctl.wm.currentWeaponStation:null;
                bool show=station!=null&&station.WeaponInfo==___weaponInfo&&station.Ammo>0&&
                    !station.SafetyIsOn(__0)&&ctl.wm.GetTargetList().Count==0;
                if(___hint.enabled!=show)___hint.enabled=show;
                if(!show){
                    if(___noShoot is Renderer oldMesh&&oldMesh.enabled)oldMesh.enabled=false;
                    else if(___noShoot is UnityEngine.UI.Image oldImage&&oldImage.enabled)oldImage.enabled=false;
                    return;
                }
            }
            string label=ctl.CountLabel;
            if(___hint.text!=label)___hint.text=label;
            bool hold=!ctl.Manual&&ctl.ReadyCount==0;
            if(___noShoot is Renderer mesh&&mesh.enabled!=hold)mesh.enabled=hold;
            else if(___noShoot is UnityEngine.UI.Image image&&image.enabled!=hold)image.enabled=hold;
        }
        // A held button calls Fire every player tick. Do not create an empty
        // async salvo on every tick while both channels are in use.
        static bool AllowFire(WeaponManager __instance,Aircraft ___aircraft){
            if(!Hydra.Owns(__instance.currentWeaponStation?.WeaponInfo))return true;
            if(!___aircraft||!___aircraft.TryGetComponent<OwlLaser>(out var ctl))return false;
            var selected=__instance.GetTargetList().Count;
            if(!ctl.TriggerActive){
                ctl.heldSince=Time.time;
                ctl.guidedPress=selected!=0;
            }else if(selected!=0)ctl.guidedPress=true;
            ctl.lastFireFrame=Time.frameCount;
            return ctl.guidedPress?selected!=0&&ctl.ReadyCount>0:GameManager.IsLocalAircraft(___aircraft);
        }
        // The native asynchronous salvo keeps its list between launches.
        // Freeze just the eligible entries, preserving selection order.
        static void FilterSalvo(WeaponManager __instance,Aircraft ___aircraft,ref List<Unit> __0){
            if(!Hydra.Owns(__instance.currentWeaponStation?.WeaponInfo))return;
            if(!___aircraft||!___aircraft.TryGetComponent<OwlLaser>(out var ctl)){
                __0=empty;return;
            }
            ctl.Refresh();
            int n=ctl.ReadyCount;
            __0=n==0?empty:ctl.ready.GetRange(0,n);
            ctl.queued=n>1?__0[1]:null;
            ctl.queueExpiry=Time.time+.48f;
        }
        static readonly List<Unit> empty=new List<Unit>(0);
        // Also handles a single selection. Check again on the actual launch
        // tick so a delayed round cannot chase a deselected or off-axis unit.
        static bool CheckLaunch(WeaponStation __instance,Unit __0,Unit __1){
            if(!Hydra.Owns(__instance.WeaponInfo))return true;
            if(!(__0 is Aircraft a)||!a||!a.LocalSim||
               !a.weaponManager||a.weaponManager.currentWeaponStation!=__instance||
               __instance.SafetyIsOn(a)||!a.TryGetComponent<OwlLaser>(out var ctl))return false;
            if(ReferenceEquals(__1,null))
                return !ctl.guidedPress&&ctl.lastFireFrame==Time.frameCount&&GameManager.IsLocalAircraft(a)&&
                    a.weaponManager.GetTargetList().Count==0;
            if(!__1||__1.disabled)return false;
            ctl.Refresh();
            return ctl.ready.Contains(__1);
        }
        static void Assigned(Missile ___missile,ref Unit ___targetUnit){
            if(!___missile||!Hydra.Owns(___missile.GetWeaponInfo()))return;
            // Stock laser seekers may pick a different friendly laser spot
            // on a lost lock. An APKWS shot must stay with its assignment.
            if(___missile.targetID==PersistentID.None){
                ___targetUnit=null;
                ___missile.NetworkseekerMode=Missile.SeekerMode.passive;
                return;
            }
            if(!___targetUnit||___missile.targetID!=___targetUnit.persistentID){
                ___targetUnit=null;return;
            }
            if(___missile.owner is Aircraft a&&a&&a.TryGetComponent<OwlLaser>(out var ctl))
                ctl.Committed(___missile,___targetUnit);
        }
        void FixedUpdate(){
            if(Time.fixedTime<nextUpdate)return;
            nextUpdate=Time.fixedTime+.05f;
            Refresh();
        }
        void OnDisable(){
            Restore();
            history.Clear();eligible.Clear();airborne.Clear();display.Clear();ready.Clear();contacts.Clear();
            nextUpdate=0;
        }
        void Restore(){
            if(designator&&ReferenceEquals(LaserList(designator),priority))LaserList(designator)=previous;
            previous=null;designator=null;priority.Clear();queued=null;lastFireFrame=-100;
        }
        void PruneFlights(){
            for(int i=airborne.Count-1;i>=0;i--){
                var shot=airborne[i];
                if(!shot.m||shot.m.disabled||!shot.m.isActiveAndEnabled||!shot.u||shot.u.disabled||
                    shot.m.targetID!=shot.u.persistentID)airborne.RemoveAt(i);
            }
        }
        void Refresh(){
            wm=owner?owner.weaponManager:null;
            var wi=wm?wm.currentWeaponStation?.WeaponInfo:null;
            ready.Clear();display.Clear();contacts.Clear();
            if(!wm||!owner.LocalSim||owner.disabled||!owner.NetworkHQ){
                if(designator)Restore();
                history.Clear();airborne.Clear();eligible.Clear();return;
            }
            // Yield both laser slots to the selected weapon, retaining the
            // original commitments until their rockets finish. A quick
            // station change must not create another free shot.
            if(!Hydra.Owns(wi)){
                if(designator)Restore();
                if(airborne.Count!=0)PruneFlights();
                if(airborne.Count==0&&history.Count!=0)history.Clear();
                return;
            }
            if(wm.currentWeaponStation.Ammo<=0){
                PruneFlights();
                if(airborne.Count==0){
                    if(designator)Restore();
                    history.Clear();return;
                }
            }
            var d=owner.GetLaserDesignator();
            if(designator!=d)Restore();
            if(d&&!designator){
                designator=d;previous=LaserList(d);LaserList(d)=priority;
            }
            priority.Clear();
            var selected=wm.GetTargetList();
            int limit=d?d.GetMaxTargets():0;
            for(int i=history.Count-1;i>=0;i--){
                Unit u=history[i].u;
                if(!u||u.disabled||!selected.Contains(u))history.RemoveAt(i);
            }
            // Preserve an in-flight lock while its target remains selected.
            for(int i=airborne.Count-1;i>=0;i--){
                var shot=airborne[i];
                if(!shot.m||shot.m.disabled||!shot.m.isActiveAndEnabled||!shot.u||shot.u.disabled||
                   shot.m.targetID!=shot.u.persistentID||!selected.Contains(shot.u)){
                    airborne.RemoveAt(i);continue;
                }
                if(priority.Count<limit&&!priority.Contains(shot.u))priority.Add(shot.u);
            }
            if(selected.Count==0||wm.currentWeaponStation.Ammo<=0)return;
            var origin=owner.GlobalPosition();
            var nose=owner.transform.forward;
            var hq=owner.NetworkHQ;
            var req=wi.targetRequirements;
            // A launch and the seeker spawn may straddle a pose update.
            // Keep the firing edge just inside the drawn line.
            float Arc(float metres)=>Ring(Mathf.Min(req.minAlignment,.002f*Mathf.Max(req.minRange,metres)))-.025f;
            var eye=d?d.transform.position:owner.transform.position;
            int first=-1;
            if(!queued||queued.disabled||Time.time>queueExpiry||!selected.Contains(queued))queued=null;
            for(int i=0;i<selected.Count;i++){
                var u=selected[i];
                if(!u||u.disabled||u==owner||!u.NetworkHQ||u.NetworkHQ==hq||!hq.TryGetKnownPosition(u,out var pos))continue;
                var delta=pos-origin;
                float distance=delta.magnitude,angle=Vector3.Angle(nose,delta);
                bool within=distance>=req.minRange&&distance<=Hydra.LaserRange&&angle<=Arc(distance);
                // Keep one fallback for HUD range. Skip the range simulation
                // and LOS work for all other unusable contacts.
                if(!within&&contacts.Count!=0)continue;
                bool inRange=within&&Hydra.InReach(owner.speed,origin.y,pos.y,distance);
                if(first<0&&inRange&&(!priority.Contains(u)||CanPair(u))&&
                   hq.IsTargetPositionAccurate(u,100f)&&u.LineOfSight(eye,1000f))first=contacts.Count;
                contacts.Add((u,pos,angle,distance,inRange));
                if(first>=0&&priority.Count>=limit&&Time.frameCount-lastFireFrame>1)break;
            }
            if(contacts.Count==0)return;
            // A single visible ring must bound every shot, even if the
            // selected vehicles are at different distances.
            var lead=contacts[Math.Max(0,first)];
            float radius=Arc(lead.distance);
            display.Add(lead.u);focus=lead.p;
            eligible.Clear();
            if(!d||first<0)return;
            // A held trigger can share an existing spot for the second
            // round of a tank pair only. Check sight and both rings again.
            for(int i=first;i<contacts.Count&&ready.Count<priority.Count;i++){
                var c=contacts[i];
                if(!c.inRange||c.angle>radius||!priority.Contains(c.u)||
                   !CanPair(c.u)||ready.Contains(c.u)||!d.IsLased(c.u)||!hq.IsTargetLased(c.u))continue;
                if(i==first||hq.IsTargetPositionAccurate(c.u,100f)&&c.u.LineOfSight(eye,1000f))ready.Add(c.u);
            }
            if(priority.Count>=limit)return;
            // Rotate through the next two pairs in selection order. A
            // surviving vehicle can get another round after impact without
            // waiting behind the entire column as it leaves the ring.
            for(int i=first;i<contacts.Count;i++){
                var c=contacts[i];
                if(!c.inRange||c.angle>radius||priority.Contains(c.u))continue;
                if(i!=first&&(!hq.IsTargetPositionAccurate(c.u,100f)||!c.u.LineOfSight(eye,1000f)))continue;
                bool pending=c.u==queued;
                int score=pending?-1:Attempts(c.u);
                int at=eligible.Count;
                while(at>0&&eligible[at-1].tries>score)at--;
                eligible.Insert(at,(c.u,score));
                if(eligible.Count>=limit*2||eligible.Count>=limit-priority.Count&&
                   eligible[limit-priority.Count-1].tries==0&&!queued)break;
            }
            for(int i=0;i<eligible.Count&&priority.Count<limit;i++){
                var u=eligible[i].u;
                if(priority.Contains(u))continue;
                priority.Add(u);
                if(d.IsLased(u)&&hq.IsTargetLased(u))ready.Add(u);
            }
        }
    }
}
