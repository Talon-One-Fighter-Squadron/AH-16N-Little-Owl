using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using static AH16N.Instrument;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // Read the turbine itself. Unit.GetIRSource() may return an ejected
        // flare, which must never cause a spike on the cockpit display.
        static readonly System.Reflection.FieldInfo heatField=AccessTools.Field(typeof(TurbineEngine),"heatSource");
        IRSource turbineIR,filteredSource;
        float emittedIR,displayHeat;
        int band;
        static readonly string[] percentages=new string[101];
        internal IRSource TurbineIR {
            get {
                if(!engine||!enginePart||enginePart.IsDetached())return null;
                if(turbineIR==null||!turbineIR.transform)
                    turbineIR=heatField?.GetValue(engine) as IRSource;
                return turbineIR;
            }
        }
        internal float HeatFraction(float intensity)=>Mathf.InverseLerp(engine.GetIRMin(),engine.GetIRMax(),intensity);
        // The native governor has already produced shaft power and written the
        // instantaneous IR demand. Only the external heat signal has inertia.
        // Keep the original source object so existing seeker locks see it too.
        internal void EmitHeat(TurbineEngine turbine,IRSource source,float dt){
            if(turbine!=engine||!enginePart||enginePart.IsDetached())return;
            float demand=source.intensity;
            if(!(demand>=0)||float.IsInfinity(demand))return;
            if(!ReferenceEquals(source,filteredSource)){
                turbineIR=filteredSource=source;
                emittedIR=demand;
            }else if(dt>0){
                float tau=demand>emittedIR?1.5f:3f;
                emittedIR+=(demand-emittedIR)*(1f-Mathf.Exp(-dt/tau));
                if(Mathf.Abs(demand-emittedIR)<.00001f)emittedIR=demand;
            }
            source.intensity=emittedIR;
        }
        // Share one readout between the tactical plot and the flight page
        // shown when the left display is presenting a camera feed.
        void DrawHeat(Instrument flight){
            var source=TurbineIR;
            bool valid=source!=null&&source.transform&&source.intensity>=0&&!float.IsInfinity(source.intensity);
            int amount=0;
            string value="--";
            Color32 ink=dim;
            if(valid){
                displayHeat=HeatFraction(source.intensity);
                amount=R(displayHeat*100);
                band=amount>=60||band==2&&amount>=57?2:amount>=35||band>0&&amount>=32?1:0;
                ink=band==2?red:band==1?amber:green;
                value=percentages[amount]??(percentages[amount]=Digits(amount)+"%");
            }else{displayHeat=0;band=0;}
            int fill=R(amount*1.72f);
            if(flight==null){
                plot.Text(11,10,"HEAT",ice,21);plot.Right(183,4,value,ink,29);
                plot.Rect(11,37,172,7,steel);
                if(fill>0)plot.Rect(11,37,fill,7,ink);
                plot.Rect(70,37,2,7,black);plot.Rect(113,37,2,7,black);
            }else{
                flight.Text(11,350,"HEAT",ice,21);flight.Right(183,344,value,ink,29);
                flight.Rect(11,379,172,7,black);
                if(fill>0)flight.Rect(11,379,fill,7,ink);
                flight.Rect(70,379,2,7,steel);flight.Rect(113,379,2,7,steel);
            }
        }
    }

    internal static class OwlHeat {
        static void AfterTurbine(TurbineEngine __instance,IRSource ___heatSource){
            var aircraft=__instance.aircraft;
            if(___heatSource==null||___heatSource.flare||!LittleOwl.IsBird(aircraft)||
               !aircraft.LocalSim||aircraft.disabled||!aircraft.TryGetComponent<FlightDeck>(out var deck))return;
            deck.EmitHeat(__instance,___heatSource,Time.deltaTime);
        }
        internal static void Install(Harmony patcher){
            var update=AccessTools.DeclaredMethod(typeof(TurbineEngine),"Update");
            if(update!=null&&AccessTools.Field(typeof(TurbineEngine),"heatSource")?.FieldType==typeof(IRSource))
                patcher.Patch(update,postfix:new HarmonyMethod(typeof(OwlHeat),nameof(AfterTurbine)){priority=Priority.Last});
            else LittleOwl.Log.LogWarning("Unknown turbine IR source. Keeping stock heat.");
            var method=AccessTools.DeclaredMethod(typeof(IRSeeker),"IRSeeker_OnTargetFlare",new[]{typeof(IRSource)});
            if(method==null||method.IsStatic){
                LittleOwl.Log.LogWarning("Unknown IR flare event. Keeping stock response.");
                return;
            }
            patcher.Patch(method,transpiler:new HarmonyMethod(typeof(OwlHeat),nameof(RouteThreshold)));
        }
        // Change only the value on the evaluation stack. Native seeker state,
        // dazzle gain, direction errors and lock loss stay under game control.
        static IEnumerable<CodeInstruction> RouteThreshold(IEnumerable<CodeInstruction> body){
            var code=new List<CodeInstruction>(body);
            var intensity=AccessTools.Field(typeof(IRSource),"intensity");
            var target=AccessTools.Field(typeof(MissileSeeker),"targetUnit");
            var source=AccessTools.Field(typeof(IRSeeker),"IRTarget");
            var rejection=AccessTools.Field(typeof(IRSeeker),"flareRejectionCurrent");
            int start=code.FindIndex(c=>c.LoadsField(intensity));
            int end=start+8;
            int gain=code.FindIndex(c=>c.LoadsField(rejection));
            if(target==null||source==null||start<0||end+1>=code.Count||gain<end+4||
               gain+1>=code.Count||code[gain+1].opcode!=OpCodes.Div||
               !code[gain-3].IsLdloc()||code[gain-2].opcode!=OpCodes.Add||
               start!=code.FindLastIndex(c=>c.LoadsField(intensity))||
               code[start+3].opcode!=OpCodes.Add||code[start+4].opcode!=OpCodes.Mul||
               code[end-1].opcode!=OpCodes.Add||code[end].opcode!=OpCodes.Div||!code[end+1].IsStloc()){
                LittleOwl.Log.LogWarning("Unknown IR threshold calculation. Keeping stock response.");
                return code;
            }
            // Reuse the game's normalized separation term (computed before
            // the threshold). No extra transform, sun or distance queries.
            code.InsertRange(end+1,new[]{
                new CodeInstruction(code[gain-3].opcode,code[gain-3].operand),
                new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,target),
                new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,source),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(OwlHeat),nameof(Threshold)))
            });
            return code;
        }
        static float Threshold(float stock,float separation,Unit target,IRSource hot,IRSource decoy){
            if(!(target is Aircraft owl)||!LittleOwl.IsBird(owl)||!owl.LocalSim||owl.disabled||
               hot==null||hot.flare||decoy==null||!decoy.flare||!(stock>0)||float.IsInfinity(stock)||
               !owl.TryGetComponent<FlightDeck>(out var deck)||!ReferenceEquals(hot,deck.TurbineIR))return stock;
            return Response(stock,hot.intensity,deck.HeatFraction(hot.intensity),separation);
        }
        internal static float Response(float stock,float intensity,float heat,float separation){
            // A broadside pair adds nearly twice the dazzle of a nose-on
            // pair. Soften that difference without removing the advantage.
            float load=Mathf.SmoothStep(1.55f,2.49f,Mathf.InverseLerp(.38f,.85f,heat));
            float scene=Mathf.Clamp(stock/Mathf.Max(.01f,intensity)-2.2f,-1.8f,2.5f);
            return (load+.12f*scene)*(1+.74f*separation);
        }
    }
}
