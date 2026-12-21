using System;
using System.Linq;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace AH16N {
    public sealed partial class LittleOwl {
        const string visorName="AH16N Landing Visor";
        const string visorLabel="AH-16N Helmet View";
        internal static int visorAction=-1;
        // Registration is part of the input database, before Rewired creates
        // player maps or merges saved user assignments. Never edit PlayerPrefs.
        static void Controls(InputManager_Base __instance){
            var u=__instance.userData;
            if(u==null)return;
            try{
                var ids=u.GetActionIds();
                foreach(int id in ids){
                    var old=u.GetActionById(id);
                    if(old!=null&&old.name==visorName){visorAction=old.id;return;}
                }
                var flight=u.GetAction("Night Vis");
                if(flight==null)return;
                var type=typeof(InputAction);
                string[] fields={"_name","_descriptiveName","_type","_behaviorId","_userAssignable","_categoryId"};
                var attrs=fields.Select(n=>AccessTools.Field(type,n)).ToArray();
                if(attrs.Any(f=>f==null)){
                    Log.LogWarning("Incompatible Rewired input database. Helmet registration skipped.");
                    return;
                }
                u.AddAction(flight.categoryId);
                var act=u.GetActionById(u.GetActionIds().Except(ids).Single());
                var values=new object[]{visorName,visorLabel,InputActionType.Button,flight.behaviorId,true,flight.categoryId};
                for(int j=0;j<attrs.Length;j++)attrs[j].SetValue(act,values[j]);
                visorAction=act.id;
                foreach(int category in u.GetMapCategoryIds())foreach(int layout in u.GetKeyboardLayoutIds()){
                    if(!u.HasKeyboardMapInCategory(category))continue;
                    var map=u.GetKeyboardMap(category,layout);
                    if(map==null||!map.actionElementMaps.Any(m=>m.actionId==flight.id)||
                        map.actionElementMaps.Any(m=>m.keyboardKeyCode==KeyboardKeyCode.K||m.actionId==act.id))continue;
                    // A keyboard map in the pre-init database uses a -1 element
                    // identifier. Resolve the physical key later with the input system.
                    var mapping=new ActionElementMap(act.id,ControllerElementType.Button,-1);
                    mapping.keyboardKeyCode=KeyboardKeyCode.K;
                    map.actionElementMaps.Add(mapping);
                }
                Log.LogInfo("Registered "+visorLabel+" as Flight action "+act.id);
            }catch(Exception ex){Log.LogWarning("Cannot register helmet control: "+ex);}
        }
    }
}
