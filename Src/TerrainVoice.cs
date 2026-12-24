using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace AH16N {
    internal static class TerrainVoice {
        internal static void Install(Harmony patches){
            try {
                patches.Patch(AccessTools.Method(typeof(CockpitWarningLights),"Update"),
                    transpiler:new HarmonyMethod(typeof(TerrainVoice),nameof(Route)));
            } catch(Exception e){
                LittleOwl.Log.LogWarning("Keeping stock terrain audio. "+e.Message);
            }
        }

        // Replace only the terrain clip's playback call. The stock terrain scan,
        // cockpit lamp, HUD events, warning timer and other voice calls stay intact.
        static IEnumerable<CodeInstruction> Route(IEnumerable<CodeInstruction> instructions){
            var code=new List<CodeInstruction>(instructions);
            var panel=typeof(CockpitWarningLights);
            var aircraft=AccessTools.Field(panel,"aircraft");
            var clip=AccessTools.Field(panel,"terrainWarningClip");
            var play=AccessTools.Method(typeof(SoundManager),nameof(SoundManager.PlayInterfaceOneShot),new[]{typeof(AudioClip)});
            int at=-1;
            if(clip!=null&&play!=null&&play.IsStatic&&play.ReturnType==typeof(void)){
                for(int i=1;i<code.Count;i++){
                    if(!code[i-1].LoadsField(clip)||!code[i].Calls(play))continue;
                    if(at>=0){at=-1;break;}
                    at=i;
                }
            }
            if(at<0||aircraft==null||aircraft.FieldType!=typeof(Aircraft)){
                LittleOwl.Log.LogWarning("Terrain audio hook unavailable. Keeping stock audio.");
                return code;
            }
            code[at].operand=AccessTools.Method(typeof(TerrainVoice),nameof(Play));
            code.Insert(at,new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[at]));
            code.Insert(at+1,new CodeInstruction(OpCodes.Ldfld,aircraft));
            return code;
        }

        static void Play(AudioClip clip,Aircraft a){
            if(LittleOwl.IsBird(a)&&GameManager.IsLocalAircraft(a))return;
            SoundManager.PlayInterfaceOneShot(clip);
        }
    }
}
