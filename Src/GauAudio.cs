using System;
using HarmonyLib;
using UnityEngine;

namespace AH16N {
    internal sealed partial class GauDrive {
        static bool hookActive;
        AudioSource shotAudio,driveSound;
        readonly AudioClip[] reports=new AudioClip[4];
        int choice,pendingShots;
        bool light;
        static AccessTools.FieldRef<Gun,float> spin;
        Aircraft owner;
        // This attachment already has a native barrel animation. Read its
        // normalized speed, including coast, without writing to the transform.
        internal static void AttachLight(GameObject root,bool port,Aircraft aircraft){
            if(!hookActive||spin==null||!LittleOwl.IsBird(aircraft))return;
            var g=root.GetComponentInChildren<Gun>(true);
            if(!g||g.GetComponent<GauDrive>())return;
            var d=g.gameObject.AddComponent<GauDrive>();
            d.gun=g;d.owner=aircraft;d.light=true;d.choice=port?0:2;
        }
        void FollowNativeSpin(){
            if(!driveSound||Time.deltaTime<=0)return;
            float rate=gun&&gun.isActiveAndEnabled?Mathf.Clamp01(spin(gun)):0;
            if(rate<=0&&speed<=0)return;
            speed=rate;
            UpdateDriveSound();
        }
        internal static void PatchReports(Harmony harmony){
            var method=AccessTools.DeclaredMethod(typeof(Gun),"ShotSound",Type.EmptyTypes);
            if(method==null||method.ReturnType!=typeof(void))return;
            try{
                harmony.Patch(method,prefix:new HarmonyMethod(typeof(GauDrive),nameof(OnDischarge)));
                hookActive=true;
            }catch(Exception ex){LittleOwl.Log.LogWarning("Keeping original gun audio. "+ex.Message);}
            try{spin=AccessTools.FieldRefAccess<Gun,float>("currentSpinRate");}
            catch(Exception ex){LittleOwl.Log.LogWarning("Keeping original 7.62 sound. "+ex.Message);}
        }
        void FitDriveSound(){
            if(!hookActive||!gun)return;
            if(!owner)owner=gun.GetComponentInParent<Aircraft>();
            if(!owner||!LittleOwl.IsBird(owner))return;
            var tracks=gun.GetComponents<AudioSource>();
            if(tracks.Length<1||!tracks[0])return;
            for(int i=0;i<reports.Length;i++){
                reports[i]=OwlAudio.Get((light?"Zip":"Bark")+i);
                if(!reports[i])return;
            }
            shotAudio=tracks[0];
            shotAudio.volume=Mathf.Min(1,shotAudio.volume*(light ? .82f : 1.17f));
            driveSound=OwlAudio.Mount(transform,light?"Whir":"Drive",tracks.Length>1?tracks[1]:tracks[0],6,92);
        }
        // The native discharge occurs once for every round actually spawned.
        // The trigger alone must never produce a report, including on safety.
        static bool OnDischarge(Gun __instance){
            if(!__instance.TryGetComponent<GauDrive>(out var d)||!d.isActiveAndEnabled)return true;
            if(!d.light)d.pendingShots++;
            if(!d.shotAudio||!d.shotAudio.isActiveAndEnabled||!d.owner)return true;
            if(d.owner.displayDetail<1)return false;
            var clip=d.reports[d.choice++&3];
            if(!clip)return true;
            d.shotAudio.pitch=1;
            d.shotAudio.PlayOneShot(clip,1f);
            return false;
        }
        void UpdateDriveSound(){
            if(!driveSound)return;
            if(speed<=0||!owner||owner.displayDetail<1){OwlAudio.Stop(driveSound);return;}
            float v=speed*speed*(3-2*speed);
            OwlAudio.Follow(driveSound,(light ? .15f : .21f)*v,.39f+.63f*v,58);
        }
    }
}
