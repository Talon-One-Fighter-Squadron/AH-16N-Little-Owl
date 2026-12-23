using System;
using UnityEngine;

namespace AH16N {
    public sealed partial class LittleOwl {
        // Older bundles carry 24. Set the inventory before the game records
        // its maximum and registers the dispenser with the HUD and rearm logic.
        static void LoadFlares(FlareEjector __instance){
            if(IsBird(__instance.aircraft))__instance.ammo=60;
        }
        // Pairing is native. On a damaged aircraft, skip sockets on a missing
        // side. The last single cartridge must never schedule a second flare.
        static bool PopPair(FlareEjector __instance,ref int ___ejectionGrouping,ref int ___ejectionIndex){
            Aircraft plane=__instance.aircraft;
            if(!IsBird(plane))return true;
            if(plane.disabled||__instance.ammo<=0)return false;
            var deck=plane.GetComponent<FlightDeck>();
            if(!deck)return false;
            int available=deck.LiveCassettes(__instance);
            if(available==0||__instance.ammo<=0)return false;
            ___ejectionGrouping=Math.Min(available==3?2:1,__instance.ammo);
            if(available==1&&(___ejectionIndex&1)!=0)___ejectionIndex++;
            if(available==2&&(___ejectionIndex&1)==0)___ejectionIndex++;
            ___ejectionIndex%=24; // Twelve reusable outlets on each side.
            return true;
        }
        static bool FlapMotion(FlareEjector __instance,float ___lastEjectionTime){
            Aircraft plane=__instance.aircraft;
            if(!IsBird(plane))return true;
            var deck=plane.GetComponent<FlightDeck>();
            return deck&&deck.KeepNativePair(__instance,___lastEjectionTime);
        }
    }

    internal sealed partial class FlightDeck {
        FlareEjector dispenser;
        AeroPart portBox,starBox;
        Transform portFlap,starFlap;
        int lastCassettes=3;
        void FitCassettes(){
            dispenser=a.GetComponent<FlareEjector>();
            portFlap=Node("ShutterL")?.parent;
            starFlap=Node("ShutterR")?.parent;
            portBox=portFlap?portFlap.GetComponentInParent<AeroPart>():null;
            starBox=starFlap?starFlap.GetComponentInParent<AeroPart>():null;
        }
        static bool Attached(AeroPart p)=>p&&p.hitPoints>0&&!p.IsDetached();
        internal int LiveCassettes(FlareEjector f){
            int sides=(portFlap&&Attached(portBox)?1:0)|(starFlap&&Attached(starBox)?2:0);
            if(sides==3){lastCassettes=sides;return sides;}
            int stock=f.ammo;
            if(sides==0)stock=0;
            else if(lastCassettes==3)stock=sides==1?stock/2:(stock+1)/2;
            stock=Mathf.Clamp(stock,0,f.GetMaxAmmo()/2);
            lastCassettes=sides;
            if(f.ammo!=stock){
                f.ammo=stock;
                if(a.Player!=null&&GameManager.IsLocalAircraft(a)&&a.countermeasureManager?.GetActiveCountermeasure()==f)
                    f.UpdateHUD();
            }
            return sides;
        }
        internal bool KeepNativePair(FlareEjector f,float time){
            if(lastCassettes==3&&portFlap&&starFlap)return true;
            // A destroyed flap can no longer be dereferenced by the native door loop.
            var t=lastCassettes==1?portFlap:lastCassettes==2?starFlap:null;
            if(!t){f.enabled=false;return false;}
            bool open=Time.timeSinceLevelLoad-time<.34f;
            t.localRotation=Quaternion.RotateTowards(t.localRotation,
                open?Quaternion.Euler(0,0,-58):Quaternion.identity,58*(open?15:4.6f)*Time.deltaTime);
            if(!open&&Quaternion.Angle(t.localRotation,Quaternion.identity)<.001f)f.enabled=false;
            return false;
        }
    }
}
