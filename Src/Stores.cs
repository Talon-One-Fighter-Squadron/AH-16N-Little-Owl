using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using static AH16N.Instrument;

namespace AH16N {
    internal sealed partial class FlightDeck {
        Instrument aux;
        MeshRenderer auxFace;
        RenderTexture scope;
        RawImage targetWindow,landWindow;
        RawImage relayPrimary,relayAux;
        static readonly Vector4 fullFrame=new Vector4(0,0,1,1);
        internal void Connect(TacScreen native){
            var canvas=native.transform.Find("Canvas");
            if(!canvas)return;
            RebuildRelay(canvas);
            targetWindow=canvas.Find("TargetCam")?.GetComponent<RawImage>();
            landWindow=canvas.Find("LandingCam")?.GetComponent<RawImage>();
            scope=AccessTools.Field(typeof(TacScreen),"renderTexture")?.GetValue(native) as RenderTexture;
        }
        static string WeaponCode(string key){
            switch(key){
                case "RocketPod1_single":case "info_rocket1":return "AGR-18";
                case "IRMS1_double":case "info_SAM_IR1":return "IRM-S1";
                case "ATGM1_quad":case "GTG1_info":return "AT-145";
                case "AGM1_double_compact":case "AGM1_triple":case "AGM1_quad":case "info_AGM1":return "AGM-48";
                case "AGM_scanner1_double_compact":case "info_AGM_scanner1":return "RECON";
                case "LB_Rotary_L":case "LB_Rotary_R":case "LB_RotaryInfo":return "7.62";
                case "LB_GAU19_L":case "LB_GAU19_R":case "LB_GAU19Info":return "GAU-19";
                case "UnitCargo":return "CARGO";
                case "AH16N_Rescue":case "AH16N_HoistInfo":return "HOIST";
                case "AH16N_Squad":case "AH16N_TeamInfo":return "SQUAD";
                default:return "STORES";
            }
        }
        void DisplayPair(){
            bool landing=landWindow&&landWindow.isActiveAndEnabled;
            bool tracked=targetWindow&&targetWindow.isActiveAndEnabled;
            var lens=sight&&optic!=null?optic.GetValue(sight) as Camera:null;
            var image=landing?landWindow:targetWindow;
            bool video=(landing||tracked)&&lens&&lens.isActiveAndEnabled&&image&&image.texture;
            var wm=a.weaponManager;
            if(video){
                // A sensor image is always presented in front of the pilot.
                // No scaled copy of a stock cockpit instrument sheet.
                pfd.Video(image.texture,0,38,480,320,fullFrame);
                pfd.Rect(0,35,480,2,dim);
                pfd.Rect(0,359,480,2,dim);
                pfd.Text(10,6,landing?"LAND":"TGP",landing?amber:ice,24);
                int count=wm?.GetTargetList()?.Count??0;
                if(!landing)pfd.Right(470,7,count>0?"TRACK  "+count:"LAST",count>0?green:amber,22);
                var station=wm?.currentWeaponStation;
                if(landing){
                    DrawLanding(lens);
                    bool imp=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
                    pfd.Text(9,367,"RALT  "+R(a.radarAlt*(imp?3.28084f:1))+(imp?" FT":" M"),white,22);
                    float v=a.rb.linearVelocity.y;
                    pfd.Right(471,367,imp?R(v*196.85f).ToString("+0;-0;0")+" FPM":v.ToString("+0.0;-0.0;0.0")+" M/S",v< -3?amber:green,22);
                }else if(station!=null&&station.WeaponInfo){
                    bool safe=station.SafetyIsOn(a);
                    string name=station.Cargo?"CARGO":WeaponCode(station.WeaponInfo.name);
                    var winch=name=="HOIST"?a.GetComponent<RescueWinch>():null;
                    pfd.Text(9,367,winch?"HOIST":name+"  "+station.GetAmmoTotal(),white,22);
                    bool dry=station.GetAmmoTotal()<1;
                    var section=name=="SQUAD"?a.GetComponent<Transport>():null;
                    pfd.Right(471,367,winch&&winch.Equipped?winch.Status:section&&section.Active?section.Status:dry?"EMPTY":safe?"SAFE":station.Cargo?"LOAD":"ARMED",safe||dry?amber:green,22);
                }
                Flight(aux);
            }else{
                Flight(pfd);
                Navigation();
                DrawStores();
            }
        }
        bool Extra(int side){
            var sets=a.weaponManager?.hardpointSets;
            return sets!=null&&sets.Length>=6&&sets[side].hardpoints[0].mount.WeaponMount&&sets[4+side].hardpoints[0].mount.WeaponMount;
        }
        bool VerticalPair(int side){
            if(!Extra(side))return false;
            var tr=a.weaponManager.hardpointSets[side+4].hardpoints[0].transform;
            return tr&&(tr.localRotation*Vector3.up).y<-.5f;
        }
        int PhysicalSlot(int side,int row){
            int i=side;
            if(row==2)return 2+i;
            var sets=a.weaponManager.hardpointSets;
            if(sets.Length<6)return i;
            var main=sets[i].hardpoints[0];var rail=sets[i+4].hardpoints[0];
            bool flipped=!main.mount.WeaponMount&&rail.mount.WeaponMount;
            return (row==0)!=flipped?4+i:i;
        }
        static string StoreTag(string code){
            switch(code){
                case "AGR-18":return "RKT";
                case "IRM-S1":return "IRM";
                case "AGM-48":return "AGM";
                case "AT-145":return "ATGM";
                case "GAU-19":return "GAU19";
                case "RECON":return "EYE";
                case "EMPTY":return "MT";
                case "CLEAN":return "-";
                default:return code;
            }
        }
        void DrawStores(){
            var wm=a.weaponManager;if(!wm||wm.hardpointSets==null||wm.hardpointSets.Length<4)return;
            aux.Rect(0,298,480,2,dim);
            var lift=a.GetComponent<RescueWinch>();
            if(lift&&lift.Equipped){
                var c=lift.cable;
                bool feet=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
                string mode=lift.Status;
                Color col=mode=="TOO HIGH"||mode=="HOLD HOVER"?amber:mode=="RESCUED"||mode=="AFLOAT"||mode=="ON GROUND"?green:ice;
                aux.Mid(66,310,"CABLE",ice,17);
                aux.Mid(66,345,(c.Paid*(feet?3.28084f:1f)).ToString("0.0")+(feet?" FT":" M"),white,20);
                aux.Mid(414,310,"SAVED",ice,17);
                aux.Mid(414,345,lift.Saved.ToString(),white,22);
                aux.Mid(240,307,mode,col,22);
                aux.Mid(240,343,lift.ActionText,white,16);
                aux.Rect(139,377,202,3,dim);
                aux.Rect(139,377,Mathf.Max(1,Mathf.RoundToInt(c.Paid*202f/RescueCable.Limit)),3,col);
                return;
            }
            var section=a.GetComponent<Transport>();
            if(section&&section.Active){
                string note=section.Status;
                var cue=note=="READY"||note=="ON FOOT"||note=="CLEAR"?green:note=="LINES"||note=="SLIDING"||note=="EXITING"?ice:amber;
                aux.Mid(240,310,"SQUAD   "+section.team.ammo+" / 8",white,21);
                if(note=="TOO HIGH"){
                    aux.Mid(240,336,note,cue,21);
                    aux.Mid(240,359,section.DescentReadout(),cue,18);
                }else aux.Mid(240,348,note,cue,26);
                for(int side=0;side<2;side++){
                    int x=side==0?12:366;
                    aux.Mid(x+49,314,side==0?"PORT":"STBD",ice,18);
                    for(int j=0;j<4;j++){
                        int k=j==3?7-side:side*3+j;
                        bool present=section.riders[k]!=null;
                        var marker=present?(section.phase[k]==0?white:amber):dim;
                        aux.Rect(x+j*26,350,19,21,marker);
                        if(!present)aux.Rect(x+j*26+3,353,13,15,steel);
                    }
                }
                return;
            }
            // Actual station order as viewed from behind the aircraft.
            bool six=Extra(0)||Extra(1);
            int columns=six?6:4,cell=480/columns;
            for(int position=0;position<columns;position++){
                int side=position<columns/2?0:1,sign=2*side-1;
                int row=(six?0:1)+Math.Min(position,columns-1-position);
                int i=PhysicalSlot(side,row);
                var hp=wm.hardpointSets[i];var anchor=hp.hardpoints[0];var mount=anchor.mount.WeaponMount;
                int x=position*cell;
                bool detached=!anchor.part||anchor.part.IsDetached(),selected=false;
                int qty=0;string code=detached?"LOST":"CLEAN";
                if(!detached&&mount){
                    code=WeaponCode(mount.jsonKey);
                    if(wm.HardpointsIndexes!=null&&wm.HardpointsIndexes.TryGetValue(anchor.HardpointIndex,out var weapons)){
                        foreach(var w in weapons)if(w){
                            qty+=Math.Max(0,w.GetAmmoTotal());
                            if(wm.currentWeaponStation!=null&&wm.currentWeaponStation.Weapons.Contains(w))selected=true;
                            if(w is UnitCargo pod){
                                selected=selected&&wm.currentWeaponStation.GetNextCargo()==pod;
                                var loads=pod.GetCargoDefinitions();
                                if(loads!=null){
                                    qty=pod.currentMass>0?Math.Min(1,loads.Count):0;
                                    if(qty==0)code="EMPTY";
                                    else if(loads[0])code=loads[0].jsonKey=="LB_Fuel180"?"FUEL":"AMMO";
                                }
                            }
                        }
                    }
                }
                bool stacked=VerticalPair(side);
                int station=381+sign*(row==2?37:stacked?66:row==1?52:71);
                if(row!=0||Extra(side))aux.Rect(station-5,row==0&&stacked?130:151,11,10,detached?red:!mount?dim:selected?green:ice);
                if(position>0)aux.Rect(x-1,309,2,77,dim);
                var color=detached?red:selected?green:ice;
                if(selected){aux.Rect(x+3,303,cell-6,87,steel);aux.Rect(x+4,302,cell-8,5,green);}
                aux.Mid(x+cell/2,317,six?StoreTag(code):code,color,19);
                aux.Mid(x+cell/2,348,mount&&!detached?qty.ToString():"-",qty>0?white:amber,six?25:30);
            }
        }
    }
}
