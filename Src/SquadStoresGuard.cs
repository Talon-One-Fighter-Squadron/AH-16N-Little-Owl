using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace AH16N {
    internal static class SquadStoresGuard {
        internal static void Install(Harmony patches){
            patches.Patch(AccessTools.Method(typeof(MountedTroops),nameof(MountedTroops.AttachToHardpoint)),
                postfix:new HarmonyMethod(typeof(SquadStoresGuard),nameof(Attach)));
            var request=AccessTools.Method(typeof(Rearmer),nameof(Rearmer.ProcessRearmRequest),
                new[]{typeof(Unit),typeof(int).MakeByRefType()});
            if(request==null||request.IsStatic){
                LittleOwl.Log.LogWarning("Unknown Rearmer signature. Cannot exclude squad seats from stores.");
                return;
            }
            patches.Patch(request,transpiler:new HarmonyMethod(typeof(SquadStoresGuard),nameof(ExcludeSeats)));
        }

        // A dismount is not a request for replacement passengers.
        static void Attach(MountedTroops __instance,Aircraft __0,WeaponMount __2){
            if(LittleOwl.IsBird(__0)&&__2&&__2.jsonKey==Transport.Id)__instance.Rearmable=false;
        }

        // Requests made by guns or countermeasures still visit every station.
        // Use the normal cargo exclusion only inside the stock supply calculation.
        // Changing the shared cargo flag would also alter HUD, cost and firing logic.
        static bool SkipStores(WeaponStation station,Unit receiver){
            if(station.WeaponInfo.cargo)return true;
            return station.Weapons?.Count==1&&station.Weapons[0] is MountedTroops team&&
                LittleOwl.IsBird(receiver as Aircraft)&&team.info&&team.info.name=="AH16N_TeamInfo";
        }

        static IEnumerable<CodeInstruction> ExcludeSeats(IEnumerable<CodeInstruction> instructions){
            var code=new List<CodeInstruction>(instructions);
            var info=AccessTools.Field(typeof(WeaponStation),nameof(WeaponStation.WeaponInfo));
            var cargo=AccessTools.Field(typeof(WeaponInfo),nameof(WeaponInfo.cargo));
            int i=code.FindIndex(c=>c.opcode==OpCodes.Ldfld&&cargo.Equals(c.operand));
            if(i<1||i+1>=code.Count||i!=code.FindLastIndex(c=>c.opcode==OpCodes.Ldfld&&cargo.Equals(c.operand))||
               code[i-1].opcode!=OpCodes.Ldfld||!info.Equals(code[i-1].operand)||code[i].labels.Count!=0||
               (code[i+1].opcode!=OpCodes.Brtrue&&code[i+1].opcode!=OpCodes.Brtrue_S)){
                LittleOwl.Log.LogWarning("Unknown Rearmer station loop. Cannot exclude squad seats from stores.");
                return code;
            }
            // Station is already on the evaluation stack. Preserve instruction
            // count, labels and the native branch that leaves its grant at zero.
            code[i-1].opcode=OpCodes.Ldarg_1;
            code[i-1].operand=null;
            code[i].opcode=OpCodes.Call;
            code[i].operand=AccessTools.Method(typeof(SquadStoresGuard),nameof(SkipStores));
            return code;
        }
    }
}
