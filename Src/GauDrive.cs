using UnityEngine;

namespace AH16N {
    // Cosmetic drive on this attachment only. The game still owns trigger
    // state, safety, ammunition, recoil, projectiles and smoke.
    [DefaultExecutionOrder(200)]
    internal sealed partial class GauDrive:MonoBehaviour {
        const float Nominal=2600f, Accelerate=.12f, Coast=.52f, Hold=.061f, PulseTime=.020f;
        static readonly int Pulse=Shader.PropertyToID("_Pulse");
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        Gun gun;
        Transform rotor;
        MeshRenderer flash;
        Quaternion zero;
        int previous=-1,observed;
        float phase,speed,driveTime,pulseTime,seed,elapsed,sinceShot,turnRate=Nominal,demand=Nominal;
        Vector4 flare;

        internal static void Attach(GameObject root,bool port,Aircraft aircraft){
            var g=root.GetComponentInChildren<Gun>(true);
            if(!g||g.GetComponent<GauDrive>())return;
            var cluster=g.transform.Find(port?"recoil/LB_GauSpinL":"recoil/LB_GauSpinR");
            var pulse=g.transform.Find("recoil/muzzle/LB_GauFlash")?.GetComponent<MeshRenderer>();
            if(!cluster||!pulse){LittleOwl.Log.LogWarning("GAU-19 model mismatch. Install the matching aircraft bundle.");return;}
            var motor=g.gameObject.AddComponent<GauDrive>();
            Fittings.Coat(g.transform.Find(port?"recoil/LB_Gau19L":"recoil/LB_Gau19R"),false);
            Fittings.Coat(cluster,false,true);
            // Keep the existing native particle light and shorten its spill
            // over the belly. Never modify the shared particle light prefab.
            foreach(var system in pulse.transform.parent.GetComponentsInChildren<ParticleSystem>(true)){
                var light=system.lights;
                if(!light.enabled)continue;
                light.rangeMultiplier*=.64f;
                light.intensityMultiplier*=.70f;
            }
            motor.gun=g;motor.rotor=cluster;motor.flash=pulse;
            motor.zero=cluster.localRotation;motor.seed=port?1.26f:5.73f;
            motor.owner=aircraft;
            motor.choice=port?0:2;
        }
        // The hardpoint installs its prefab before Gun.Awake has filled sources.
        void Start()=>FitDriveSound();
        void ResetDrive(){
            OwlAudio.Stop(driveSound);
            previous=-1;observed=pendingShots=0;speed=driveTime=pulseTime=elapsed=sinceShot=0;
            turnRate=demand=Nominal;
            if(flash)flash.enabled=false;
        }
        void OnDisable()=>ResetDrive();
        void LateUpdate(){
            if(light){FollowNativeSpin();return;}
            if(!gun||!rotor||!flash||!gun.isActiveAndEnabled){
                if(previous>=0)ResetDrive();
                return;
            }
            float dt=Time.deltaTime;
            if(dt<=0)return;
            int count=gun.GetAmmoTotal();
            int fired=pendingShots>0?pendingShots:previous-count;
            bool discharge=pendingShots>0;
            pendingShots=0;
            previous=count;
            // A magazine installation, resupply or mass removal of stores
            // must never produce a flash. Observe actual rounds spent.
            bool shot=discharge||(fired>0&&fired<=Mathf.CeilToInt(26*dt)+1);
            elapsed+=dt;sinceShot+=dt;
            if(shot){
                // Native fire intervals are rounded to physics ticks. Average
                // over several rounds so the cluster stays in step without
                // snapping to the next barrel on individual shots.
                if(sinceShot>Hold+dt||speed==0){elapsed=0;observed=0;}
                else if((observed+=fired)>=8){
                    demand=Mathf.Clamp(120f*observed/elapsed,.9f*Nominal,1.15f*Nominal);
                    elapsed=0;observed=0;
                }
                sinceShot=0;driveTime=Hold;
                seed=Mathf.Repeat(seed+2.39996f,6.2831853f);
                pulseTime=PulseTime;
                flare=new Vector4(seed,1,1f/(.317f+.061f*Mathf.Sin(seed)),1.21f+.135f*Mathf.Cos(seed*3));
            }
            if(driveTime>0||speed>0){
                // Integrate a smooth speed curve in both directions. A tap during
                // coast resumes from the existing angular speed and phase.
                float start=speed;
                if(driveTime>0)speed=Mathf.Min(1,speed+dt/Accelerate);
                else speed=Mathf.Max(0,speed-dt/Coast);
                driveTime=Mathf.Max(0,driveTime-dt);
                float w0=start*start*(3-2*start),w1=speed*speed*(3-2*speed);
                turnRate=Mathf.Lerp(turnRate,demand,1-Mathf.Exp(-dt*11));
                float step=(w0+w1)*.5f*turnRate*dt;
                // Three identical barrels repeat after 120 degrees. At low
                // frame rates a full step can look frozen or run backwards.
                // Ease only the visible rotation below the half-period limit.
                if(step>48f)step=48f+6f*(1f-Mathf.Exp((48f-step)/6f));
                phase=Mathf.Repeat(phase+step,360f);
                rotor.localRotation=zero*Quaternion.AngleAxis(phase,Vector3.forward);
                UpdateDriveSound();
            }
            if(pulseTime>0){
                float t=pulseTime/PulseTime;
                flare.y=(.84f+.13f*Mathf.Sin(seed*2))*t*t*Mathf.Min(1f,PulseTime/dt);
                block.SetVector(Pulse,flare);flash.SetPropertyBlock(block);
                flash.enabled=true;pulseTime=Mathf.Max(0,pulseTime-dt);
            }else if(flash.enabled)flash.enabled=false;
        }
    }
}
