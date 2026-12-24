using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace AH16N {
    // Only the penetration ray still has the projectile direction. Pass it to
    // the damage recipient for the directional armor calculation.
    internal static class AirframeArmor {
        sealed class Section {
            internal Transform frame;
            internal bool cabin;
        }
        static readonly ConditionalWeakTable<IDamageable,Section> sections=new ConditionalWeakTable<IDamageable,Section>();

        internal static void Register(Aircraft air,IDamageable part,bool cabin=false){
            sections.Remove(part);
            sections.Add(part,new Section{frame=air.transform,cabin=cabin});
        }

        internal static void Install(Harmony h){
            var method=AccessTools.DeclaredMethod(typeof(DamageEffects),nameof(DamageEffects.ArmorPenetrate),
                new[]{typeof(Vector3),typeof(Vector3),typeof(float),typeof(float),typeof(float),typeof(PersistentID)});
            if(method==null||!method.IsStatic){
                LittleOwl.Log.LogWarning("Unknown penetration signature. Retaining uniform Owl armor.");
                return;
            }
            h.Patch(method,transpiler:new HarmonyMethod(typeof(AirframeArmor),nameof(RouteHit)));
        }

        static IEnumerable<CodeInstruction> RouteHit(IEnumerable<CodeInstruction> body){
            var code=new List<CodeInstruction>(body);
            var damage=AccessTools.Method(typeof(IDamageable),nameof(IDamageable.TakeDamage),
                new[]{typeof(float),typeof(float),typeof(float),typeof(float),typeof(float),typeof(PersistentID)});
            int index=damage==null?-1:code.FindIndex(op=>op.Calls(damage));
            if(index<0||code.FindLastIndex(op=>op.Calls(damage))!=index||code[index].blocks.Count!=0){
                LittleOwl.Log.LogWarning("Unknown penetration path. Retaining uniform Owl armor.");
                return code;
            }
            var velocity=new CodeInstruction(OpCodes.Ldarg_1);
            velocity.labels.AddRange(code[index].labels);
            code[index]=velocity;
            code.Insert(index+1,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(AirframeArmor),nameof(Impact))));
            return code;
        }

        static void Impact(IDamageable part,float pierce,float blast,float area,float fire,float impact,PersistentID dealer,Vector3 velocity){
            if(pierce>0f && (part is AeroPart || part is Pilot) && sections.TryGetValue(part,out var s) && s.frame
                && !(part is Pilot pilot && pilot.ejected) && !(part is AeroPart surface && surface.IsDetached())){
                float plate=part.GetArmorProperties().pierceArmor;
                if(pierce>plate && velocity.sqrMagnitude>.001f){
                    float up=Vector3.Dot(velocity.normalized,s.frame.up);
                    float gain=s.cabin ? Shell(up) : Protected(up);
                    // Only change damage after penetration. Bound the effect on
                    // very high-energy rounds. The next layer uses stock energy.
                    pierce+=Mathf.Min(pierce-plate,s.cabin?100f:160f)*(gain-1f);
                }
            }
            if(pierce>0f)pierce=GauStructures.PartHit(part,pierce);
            part.TakeDamage(pierce,blast,area,fire,impact,dealer);
        }

        // Local upward travel means a shot through the floor. Blend the
        // sidewalls, upper glazing and roof with no world-altitude dependency.
        static float Shell(float up){
            if(up<-.707f)return Mathf.Lerp(1.89f,1.075f,(-up-.707f)/.20f);
            if(up<-.423f)return Mathf.Lerp(2.36f,1.89f,(-up-.423f)/.284f);
            if(up<-.139f)return Mathf.Lerp(1.96f,2.36f,(-up-.139f)/.284f);
            if(up<0f)return Mathf.Lerp(1.55f,1.96f,-up/.139f);
            if(up<.139f)return Mathf.Lerp(1.55f,1.085f,up/.139f);
            if(up<.423f)return Mathf.Lerp(1.085f,.91f,(up-.139f)/.284f);
            if(up<.707f)return Mathf.Lerp(.91f,.42f,(up-.423f)/.284f);
            return Mathf.Lerp(.42f,.185f,(up-.707f)/.2f);
        }

        // Floor shielding extends under the seats, drivetrain and powerplant.
        static float Protected(float up){
            if(up<.139f)return 1f;
            if(up<.423f)return Mathf.Lerp(1f,.59f,(up-.139f)/.284f);
            if(up<.707f)return Mathf.Lerp(.59f,.23f,(up-.423f)/.284f);
            return Mathf.Lerp(.23f,.085f,(up-.707f)/.20f);
        }
    }
}
