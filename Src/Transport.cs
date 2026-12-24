using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N {
    public sealed partial class LittleOwl {
        static void TeamSeats(Weapon __instance,ref int __result){
            if(__instance is MountedTroops&&__instance.info&&__instance.info.name=="AH16N_TeamInfo")__result=8;
        }
        static void SquadBalance(Aircraft __0,Hardpoint __1,WeaponMount __2,ref float ___mass){
            if(!IsBird(__0)||!__2||__2.jsonKey!=Transport.Id)return;
            // The station has already added the empty kit before AttachToHardpoint.
            // MountedTroops debits it again. Keep its OnDestroy inverse exact.
            __1.ModifyMass(-__2.emptyMass);___mass-=__2.emptyMass;
        }
        static void LoadTeam(Hardpoint hp){
            if(hp==null||hp.HardpointIndex!=6||!hp.part||!(hp.part.parentUnit is Aircraft air)||!IsBird(air))return;
            var t=air.GetComponent<Transport>();
            var go=hp.GetSpawnedPrefab();
            if(go&&hp.mount.WeaponMount&&hp.mount.WeaponMount.jsonKey==Transport.Id){
                if(!t)t=air.gameObject.AddComponent<Transport>();
                t.Board(air,hp,go.GetComponent<MountedTroops>());
            }else if(t)t.Unfit();
        }
    }
    [DefaultExecutionOrder(43)]
    internal sealed partial class Transport : MonoBehaviour {
        internal const string Id="AH16N_Squad",GuardId="AH16N_Dismount";
        internal Aircraft air;
        internal MountedTroops team;
        internal Hardpoint hp;
        internal Rider[] riders;
        internal Transform[] lines=new Transform[2];
        internal bool Active=>team&&air;
        internal bool GroundDoorInUse=>Active&&(active||PickingUp||team.ammo>0);
        Pilot observer;
        readonly List<GameObject> removed=new List<GameObject>(),added=new List<GameObject>();
        // Mesh names cross the native boundary as fresh managed strings. Cache
        // the role while the mesh is unchanged, but still enforce it every frame
        // when the game reparents parts or changes the active hardpoints.
        readonly struct Contact {
            internal readonly MeshCollider collider;
            internal readonly Mesh mesh;
            internal readonly bool bench,pylon;
            internal Contact(MeshCollider collider,Mesh mesh){
                this.collider=collider;this.mesh=mesh;
                string name=mesh?mesh.name:string.Empty;
                bench=name.StartsWith("LB_Hull_Bench",StringComparison.Ordinal);
                pylon=name.StartsWith("LB_Hull_Pylon",StringComparison.Ordinal);
            }
        }
        readonly List<Contact> contacts=new List<Contact>();
        void SetContacts(bool aboard){
            for(int i=0;i<contacts.Count;i++){
                var contact=contacts[i];
                var c=contact.collider;
                if(!c)continue;
                var mesh=c.sharedMesh;
                if(!ReferenceEquals(mesh,contact.mesh))contacts[i]=contact=new Contact(c,mesh);
                bool on=mesh&&(aboard?contact.bench:contact.pylon);
                if(c.enabled!=on)c.enabled=on;
            }
        }
        void Hide(Transform tr){
            if(!tr||!tr.gameObject.activeSelf)return;
            removed.Add(tr.gameObject);tr.gameObject.SetActive(false);
        }
        void Include(Transform tr){
            if(!tr)return;
            added.Add(tr.gameObject);tr.gameObject.SetActive(true);
        }
        internal void Board(Aircraft a,Hardpoint station,MountedTroops group){
            if(!group||group==team)return;
            if(riders!=null)Unfit();
            air=a;team=group;hp=station;
            var prefab=team.transform.Find("LB_Rider");
            if(!prefab){LittleOwl.Log.LogWarning("Transport rig missing. Verify both Little Owl files.");return;}
            foreach(var tr in GetComponentsInChildren<Transform>(true)){
                switch(tr.name){
                    case "LB_PylonL":case "LB_PylonR":case "LB_ShoeL":case "LB_ShoeR":
                    case "LB_MissionRack":case "LB_CyclicR":case "LB_CollectiveR":
                        Hide(tr);break;
                    case "LB_AnchorL":case "LB_AnchorR":
                        Fittings.Coat(tr,true);
                        lines[tr.name.EndsWith("L",StringComparison.Ordinal)?0:1]=tr.Find("Line guide");
                        Include(tr);break;
                    case "LB_BenchL":case "LB_BenchR":case "LB_JumpSeat":Include(tr);break;
                }
            }
            // The physics solver detaches these transforms into separate rigid
            // bodies. Keep direct station references even after that reparenting.
            for(int i=0;i<2;i++){
                var arm=air.weaponManager.hardpointSets[i].hardpoints[0].part.transform;
                string suffix=i==0?"L":"R";
                Hide(arm.Find("LB_Pylon"+suffix));Hide(arm.Find("LB_Shoe"+suffix));
                Include(arm.Find("LB_Bench"+suffix));
                foreach(var m in arm.GetComponents<MeshCollider>()){
                    if(!m||!m.sharedMesh)continue;
                    var contact=new Contact(m,m.sharedMesh);
                    if(contact.bench||contact.pylon)contacts.Add(contact);
                }
            }
            if(air.pilots?.Length==2){
                observer=air.pilots[1];
                if(observer)Hide(observer.transform);
            }
            loadSample=false;seatLoad=V.zero;
            riders=new Rider[8];
            BenchCradle.Fit(a,2);BenchCradle.Fit(a,3);
            BeginRoster();
            for(int i=0;i<8;i++){
                var person=riders[i]=new Rider(prefab,team.transform,true);
                person.Sit(i,transform,Time.time);
            }
            LittleOwl.Log.LogInfo("Infantry Squad aboard. Ibis appearance "+riders[0].Uniform+", two lines "+(lines[0]&&lines[1]));
            enabled=true;
            WatchPassengers();
        }
        internal void Unfit(){
            ForgetPassengers();
            if(riders==null)return;
            BenchCradle.Remove(air,2);BenchCradle.Remove(air,3);
            Finish();EndRoster();group=null;RemoveCue();
            foreach(var g in removed)if(g)g.SetActive(true);
            foreach(var g in added)if(g)g.SetActive(false);
            SetContacts(false);
            foreach(var r in riders)if(r!=null&&r.Root)Destroy(r.Root.gameObject);
            removed.Clear();added.Clear();contacts.Clear();
            air=null;team=null;hp=null;riders=null;enabled=false;
        }
        void LateUpdate(){
            if(!Active){Unfit();return;}
            UpdateBench();
            SetContacts(true);
            if(active){ResetSupply();Cycle(Min(Time.deltaTime,.12f));DrawCue();return;}
            if(Time.time>=lockout)Status=Condition();
            Recall(Time.deltaTime);
            ServiceSquad();
            WatchSky();
            DrawCue();
            for(int i=0;i<8;i++){
                var person=riders[i];
                if(person==null||!person.Root)continue;
                if(Seating(i,person))continue;
                if(!Rider.AntiAir(i)||!CoverSeat(roster[i],person))person.Sit(i,transform,Time.time);
                person.Render();
            }
            if(stowing&&!WeaponsRaised){stowing=false;Request();}
        }
    }
}
