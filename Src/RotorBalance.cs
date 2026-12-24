using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N {
    // Keep the native tail rotor and pedal channel. Update its neutral demand
    // with the torque produced in this physics step, before the fan integrates.
    internal static class RotorBalance {
        internal static void Install(Harmony patches,ManualLogSource log) {
            var t=typeof(DuctedFan);
            var step=AccessTools.DeclaredMethod(t,"FixedUpdate",Type.EmptyTypes);
            if(step==null||step.IsStatic||step.ReturnType!=typeof(void)||
               AccessTools.Field(t,"rotorShaft")?.FieldType!=typeof(RotorShaft)||
               AccessTools.Field(t,"thrustVector")?.FieldType!=typeof(Transform)||
               AccessTools.Field(t,"inoperable")?.FieldType!=typeof(bool)||
               !typeof(UnitPart).IsAssignableFrom(AccessTools.Field(t,"unitPart")?.FieldType)||
               AccessTools.Method(t,"SetDesiredBaseThrust",new[]{typeof(float)})==null){
                log.LogWarning("Keeping stock torque trim because the tail drive interface changed.");
                return;
            }
            patches.Patch(step,prefix:new HarmonyMethod(typeof(RotorBalance),nameof(Synchronize)));
            log.LogInfo("Little Owl tail torque synchronization enabled.");
        }

        static void Synchronize(DuctedFan __instance, RotorShaft ___rotorShaft,
                                UnitPart ___unitPart,Transform ___thrustVector,bool ___inoperable) {
            if(___inoperable||!___rotorShaft||!Time.inFixedTimeStep)return;
            var a=___rotorShaft.aircraft;
            if(!LittleOwl.IsBird(a)||!a.LocalSim||!a.rb||a.simplePhysics||a.disabled||
                !___unitPart||___unitPart.IsDetached()||!___unitPart.rb||!___thrustVector||
                !a.TryGetComponent<FlightDeck>(out var deck))return;
            deck.TailTrim(__instance,___rotorShaft,___thrustVector);
        }
    }

    internal sealed partial class FlightDeck {
        readonly HashSet<Rigidbody> weighed=new HashSet<Rigidbody>();
        double nextBalance,balancedAt=double.NegativeInfinity;
        float momentArm,departureMass;
        Rigidbody calibratedBody;
        int parkedPrecision;
        bool lifting;
        float freeTime,meanLoad;

        // The cabin rigidbody is only one member of the assembled helicopter.
        // Weigh each intact body once so weapons, fuel and occupants contribute.
        void WeighAirframe(Transform fan) {
            momentArm=0f;
            if(a.partLookup==null)return;
            weighed.Clear();
            Vector3 center=Vector3.zero;
            float kg=0;
            foreach(var part in a.partLookup){
                if(!part||part.IsDetached())continue;
                var body=part.rb;
                if(!body||body.isKinematic||!weighed.Add(body))continue;
                float m=body.mass;
                center+=(body.worldCenterOfMass-fan.position)*m;
                kg+=m;
            }
            weighed.Clear();
            if(!(kg>=700f))return;
            float lever=Vector3.Dot(a.transform.forward,center)/kg;
            if(!(lever>=4.35f&&lever<=5.65f))return;
            momentArm=lever;
            departureMass=kg;
        }

        internal void TailTrim(DuctedFan fan,RotorShaft main,Transform line) {
            if(main!=shaft||!mastPart||mastPart.IsDetached())return;
            var rb=a.rb;
            if(calibratedBody!=rb) {
                calibratedBody=rb;
                parkedPrecision=rb.solverIterations;
                nextBalance=0;
            }
            // Resolve the torque transmitted through the breakable tail joints.
            // Leave velocity iterations, damping, masses and break limits alone.
            var rpm=main.GetRPMRatio();
            int precision=Max(parkedPrecision,RoundToInt(64f*SmoothStep(0f,1f,InverseLerp(.18f,.78f,rpm))));
            if(rb.solverIterations!=precision)rb.solverIterations=precision;
            double now=Time.fixedTimeAsDouble;
            if(now>=nextBalance||now+.5<nextBalance) {
                WeighAirframe(line);
                nextBalance=now+.25;
            }
            if(!(momentArm>0))return;
            // The native fan still limits thrust, requests power and applies
            // RPM, damage, pedal authority and the actual off-centre force.
            float torque=main.GetTorque();
            if(!(torque>=0f&&torque<20000f))return;
            fan.SetDesiredBaseThrust(torque/momentArm);
            balancedAt=now;
        }

        // A tail rotor produces sideways thrust even when it balances yaw.
        // Blend a small takeoff cyclic trim out shortly after skid release.
        // No position, heading or velocity target is stored or commanded.
        internal void DepartureTrim(ControlInputs c) {
            // Only a settled two-skid contact can start a new departure.
            // Keep running the existing fade once the skids clear the pad.
            if(!lifting&&RailsDown!=2)return;
            // Controls precede the fan in the physics update. Do not carry a
            // previous correction across a disabled, missing or damaged drive.
            double age=Time.fixedTimeAsDouble-balancedAt;
            if(age<0||age>1.5*Time.fixedDeltaTime||
               !shaft||!mastPart||mastPart.IsDetached()||a.rb!=calibratedBody||!a.rb||a.simplePhysics||
               departureMass<700||momentArm<=0||shaft.GetRPMRatio()<.84f){
                lifting=false;return;
            }
            float load=shaft.GetThrust()/(9.81f*departureMass);
            var v=a.rb.linearVelocity;
            float across=v.x*v.x+v.z*v.z;
            if(Settled&&across<1.44f&&Abs(v.y)<.6f&&a.transform.up.y>.98f){
                if(!lifting)meanLoad=load;
                lifting=true;freeTime=0;
            }
            if(!lifting)return;
            if(!onShoe||freeTime>0||a.radarAlt>.08f)freeTime+=Time.fixedDeltaTime;
            if(freeTime>1.35f||across>16f||a.radarAlt>7f){lifting=false;return;}
            // During a slow pull, feeding in roll too soon unloads one
            // skid and lets the aircraft pivot on the other. Give the
            // rotor more lead only if lift is building quickly.
            float lag=Time.fixedDeltaTime/(.22f+Time.fixedDeltaTime);
            meanLoad+=(load-meanLoad)*lag;
            float lead=Clamp(1.21f*(load-meanLoad),0,.36f);
            float fraction=InverseLerp(.808f-lead,1.02f,load);
            if(fraction<=0)return;
            float stick=Max(Sqrt(c.roll*c.roll+c.pitch*c.pitch),Abs(c.yaw));
            float fade=1f-SmoothStep(0,1,InverseLerp(.4f,1.35f,freeTime));
            fade*=1f-SmoothStep(0,1,InverseLerp(.02f,.18f,stick));
            fade*=1f-SmoothStep(0,1,InverseLerp(1.44f,16f,across));
            float lean=Atan(Max(0,shaft.GetTorque())/(momentArm*9.81f*departureMass))*Rad2Deg;
            float bank=DeltaAngle(0,a.transform.eulerAngles.z);
            float trim=Clamp(.021f+.059f*(lean+bank),0,.176f);
            float nose=Lerp(-.031f,-.044f,InverseLerp(1495,1995,departureMass));
            c.roll+=fraction*fade*trim;
            c.pitch+=fraction*fade*nose;
        }
        float rollMean,pitchMean;
        bool collectivePrimed;

        // At speed a quick change in blade loading briefly rolls the disc
        // and lifts the nose. Feed forward only the change in collective.
        // There is no attitude target, velocity correction or change in lift.
        internal void CollectiveTrim(ControlInputs c){
            float dt=Time.fixedDeltaTime,lever=c.throttle;
            if(!collectivePrimed||dt<=0f||dt>.1f||!a.rb||a.rb!=calibratedBody||
               a.simplePhysics||onShoe||!shaft||!mastPart||mastPart.IsDetached()||
               shaft.GetRPMRatio()<.88f||Time.fixedTimeAsDouble-balancedAt>1.5*dt){
                rollMean=pitchMean=lever;
                collectivePrimed=true;
                return;
            }
            rollMean+=(lever-rollMean)*dt/(.19f+dt);
            pitchMean+=(lever-pitchMean)*dt/(.31f+dt);
            float forward=Vector3.Dot(a.rb.linearVelocity,a.transform.forward);
            if(forward<=5f)return;
            float demand=Max(Abs(c.pitch),Max(Abs(c.roll),Abs(c.yaw)));
            float weight=InverseLerp(5f,55f,forward)*(1f-SmoothStep(0,1,InverseLerp(.055f,.31f,demand)));
            c.roll=Clamp(c.roll-Clamp((lever-rollMean)*.226f*weight,-.068f,.068f),-1f,1f);
            c.pitch=Clamp(c.pitch+Clamp((lever-pitchMean)*.216f*weight,-.064f,.064f),-1f,1f);
        }
        internal void CancelDeparture(){lifting=false;collectivePrimed=false;}
    }
}
