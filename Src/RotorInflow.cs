using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AH16N {
    internal static class RotorInflow {
        static FieldInfo hold,neutral,initial;
        static bool installed;

        internal static void Install(Harmony patches, ManualLogSource log){
            var t=typeof(RotorShaft);
            var step=AccessTools.DeclaredMethod(t,"RotorPhysics",Type.EmptyTypes);
            hold=AccessTools.Field(typeof(ControlsFilter),"autoHover");
            neutral=hold==null?null:AccessTools.Field(hold.FieldType,"hoverBaseThrottle");
            initial=hold==null?null:AccessTools.Field(hold.FieldType,"throttleOverride");
            if(step==null || step.IsStatic || step.ReturnType!=typeof(void) ||
               hold==null || hold.IsStatic || hold.FieldType.IsValueType ||
               neutral?.FieldType!=typeof(float) || neutral.IsStatic || neutral.IsInitOnly ||
               initial?.FieldType!=typeof(float) || initial.IsStatic || initial.IsInitOnly ||
               AccessTools.Field(t,"unitPart")?.FieldType!=typeof(UnitPart) ||
               AccessTools.Field(t,"rotorDiskArea")?.FieldType!=typeof(float) ||
               AccessTools.Field(t,"downdraft")?.FieldType!=typeof(float)){
                log.LogWarning("The rotor interface has changed. Keeping stock inflow.");
                return;
            }
            patches.Patch(step,
                prefix:new HarmonyMethod(typeof(RotorInflow),nameof(Before)),
                postfix:new HarmonyMethod(typeof(RotorInflow),nameof(After)));
            installed=true;
            log.LogInfo("Little Owl low-speed rotor inflow enabled.");
        }

        // Only the local Owl's own controller is adjusted. The native hold
        // loop, input dead band, pilot lever and vehicle forces are untouched.
        internal static void EnterHover(Aircraft a){
            if(!installed)return;
            var filter=a.GetControlsFilter();
            if(filter==null)return;
            var controller=hold.GetValue(filter);
            if(controller==null)return;
            neutral.SetValue(controller,InflowCurve.HoverCenter(a.GetMass()));
            // Direct activation does not prime the hold controller like
            // the toggle does. Begin on the existing collective either way.
            var input=a.GetInputs();
            if(input!=null)initial.SetValue(controller,Mathf.Clamp01(input.throttle));
        }

        static void Before(float ___downdraft,out float __state){
            __state=___downdraft;
        }
        static void After(RotorShaft __instance, UnitPart ___unitPart, float ___rotorDiskArea,
                          float __state, ref float ___downdraft){
            var a=__instance.aircraft;
            if(!LittleOwl.IsBird(a)||a.disabled||!a.LocalSim||!___unitPart||
                !___unitPart.rb||!(___rotorDiskArea>0f))return;
            var velocity=___unitPart.rb.linearVelocity;
            var level=LevelInfo.i;
            if(level)velocity+=level.GetWind(GlobalPositionExtensions.GlobalPosition(___unitPart.xform));
            // Resolve the flow in the plane of the rotor, independent of heading.
            float speedSquared=Vector3.Cross(velocity,__instance.transform.up).sqrMagnitude;
            if(speedSquared>=InflowCurve.End*InflowCurve.End)return;
            float load=__instance.GetThrust()/___rotorDiskArea;
            float radius=Mathf.Sqrt(___rotorDiskArea/Mathf.PI);
            ___downdraft=InflowCurve.Airflow(__state,___downdraft,load,speedSquared,
                a.radarAlt,radius,Time.fixedDeltaTime);
        }
    }
}
