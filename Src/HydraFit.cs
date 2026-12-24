using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.SavedMission;
using TMPro;

namespace AH16N {
    internal static partial class Hydra {
        static bool HasPod(Loadout l) => rack && l!=null &&
            ((l.mounts.Count>0&&l.mounts[0].WeaponMount==rack)||(l.mounts.Count>1&&l.mounts[1].WeaponMount==rack));
        static WeaponMount Cabin(Loadout l)=>l!=null&&l.mounts.Count>6?l.mounts[6].WeaponMount:null;
        static bool FitsCabin(WeaponMount cabin,int slot,WeaponMount store){
            if(slot==6)return store==cabin;
            return cabin&&cabin.jsonKey==Transport.Id&&store&&
                (slot==2&&store.jsonKey=="LB_GAU19_L"||slot==3&&store.jsonKey=="LB_GAU19_R");
        }
        static bool AllowedWithPod(int slot,WeaponMount m) {
            if(!m)return false;
            if(slot==0||slot==1)return m==rack;
            if(slot==4||slot==5)return m.jsonKey=="IRMS1_double"||m.jsonKey=="AGM1_double_compact"||
                m.jsonKey=="AGM_scanner1_double_compact";
            if(slot==2)return m.jsonKey=="LB_Rotary_L"||m.jsonKey=="LB_GAU19_L";
            if(slot==3)return m.jsonKey=="LB_Rotary_R"||m.jsonKey=="LB_GAU19_R";
            return false;
        }

        // Imported missions and old saved combinations can bypass the selector.
        // Only copy a conflicting loadout. Never edit a shared preset in place.
        static void CheckSaved(Aircraft __instance,ref Loadout __0){
            if(!LittleOwl.IsBird(__instance))return;
            var original=__0;
            var cabin=Cabin(original);
            if(!cabin&&!HasPod(original))return;
            for(int i=0;i<original.mounts.Count;i++){
                var entry=original.mounts[i];
                var m=entry.WeaponMount;
                if(!m&&entry.CargoLoad==null)continue;
                if(cabin?FitsCabin(cabin,i,m):AllowedWithPod(i,m))continue;
                if(ReferenceEquals(__0,original))__0=original.Clone();
                __0.mounts[i]=Loadout.Mount.Empty;
            }
        }
        static void CheckSpawn(Aircraft ___aircraft){
            if(___aircraft)CheckSaved(___aircraft,ref ___aircraft.loadout);
        }
        // Keep TMP labels and the native private option tuples in lockstep.
        // Preserve this particular base's inventory and sort order, never the global catalogue.
        sealed class Choices {
            public readonly IList rows;
            public readonly TMP_Dropdown menu;
            public readonly object[] all;
            public readonly TMP_Dropdown.OptionData[] labels;
            public Choices(WeaponSelector s){
                rows=(IList)AccessTools.Field(typeof(WeaponSelector),"dropdownOptions").GetValue(s);
                menu=(TMP_Dropdown)AccessTools.Field(typeof(WeaponSelector),"dropdown").GetValue(s);
                all=new object[rows.Count];
                rows.CopyTo(all,0);
                labels=menu.options.ToArray();
            }
            public WeaponMount cabin;
            public void Apply(WeaponSelector s,int slot,bool restrict,WeaponMount kit){
                cabin=kit;
                var old=s.GetValue();
                rows.Clear();menu.options.Clear();
                for(int i=0;i<all.Length;i++){
                    if(restrict&&((ITuple)all[i])[1] is WeaponMount m&&m&&
                       !(kit?FitsCabin(kit,slot,m):AllowedWithPod(slot,m)))continue;
                    rows.Add(all[i]);menu.options.Add(labels[i]);
                }
                s.SetValue(old);
                menu.RefreshShownValue();
            }
        }
        static readonly ConditionalWeakTable<WeaponSelector,Choices> filtered=new ConditionalWeakTable<WeaponSelector,Choices>();
        static void Filter(List<WeaponSelector> ui,int slot,bool restrict,WeaponMount kit=null){
            var s=ui[slot];
            if(!s)return;
            bool found=filtered.TryGetValue(s,out var options);
            if(found==restrict&&(!found||options.cabin==kit))return;
            if(restrict&&!found){
                options=new Choices(s);
                if(options.all.Length!=options.labels.Length)return;
                filtered.Add(s,options);
            }else if(!restrict)filtered.Remove(s);
            options.Apply(s,slot,restrict,kit);
        }
        static void RestoreChoices(List<WeaponSelector> ___weaponSelectors){
            if(___weaponSelectors==null||___weaponSelectors.Count!=7)return;
            Filter(___weaponSelectors,0,false);Filter(___weaponSelectors,1,false);
            Filter(___weaponSelectors,2,false);Filter(___weaponSelectors,3,false);
            Filter(___weaponSelectors,4,false);Filter(___weaponSelectors,5,false);
        }
        static void PrepareLoadout(Aircraft ___aircraft,List<WeaponSelector> ___weaponSelectors){
            var ui=___weaponSelectors;
            if(!rack||!LittleOwl.IsBird(___aircraft)||ui==null||ui.Count!=7)return;
            var left=ui[0].GetValue();var right=ui[1].GetValue();
            bool armed=left==rack||right==rack;
            var cabin=ui[6].GetValue();
            if(cabin||armed){
                for(int i=0;i<6;i++){
                    var m=ui[i].GetValue();
                    if(m&&!(cabin?FitsCabin(cabin,i,m):AllowedWithPod(i,m)))ui[i].SetValue(null);
                }
                if(cabin)armed=false;
            }
            Filter(ui,2,cabin,cabin);Filter(ui,3,cabin,cabin);
            Filter(ui,0,armed&&right==rack);Filter(ui,1,armed&&left==rack);
            Filter(ui,4,armed);Filter(ui,5,armed);
        }
    }
}
