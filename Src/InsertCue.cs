using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Transport {
        CombatHUD helmetHud;
        RectTransform cue;
        TextMeshProUGUI message;
        Image leftEdge,rightEdge;
        float redraw;
        CanvasGroup opacity;
        // Show one short advisory on entering a slow approach, including the
        // transition from too high to ready. A hover is not a repeating alert.
        float enteredAt=-1,awaySince=-1,approachUntil,requestUntil,nextCall;
        bool onApproach,readyCalled,armedForApproach;
        internal string DescentReadout(){
            bool feet=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
            int steps=Max(1,CeilToInt(excessHeight*(feet?3.28084f:1)));
            return "DESCEND "+steps+(feet?" FT":" M");
        }
        void PilotRequest(){
            if(Time.time<nextCall)return;
            requestUntil=Time.time+3.4f;
            nextCall=Time.time+4.5f;
        }
        float CueLevel(){
            var v=air.rb.linearVelocity;float h=air.radarAlt,now=Time.time;
            float drift=v.x*v.x+v.z*v.z;
            bool leaving=drift>64||h>37||h<1.6f||v.y>2.6f;
            if(leaving){
                if(awaySince<0)awaySince=now;
                if(h<1.6f)armedForApproach=false;
                else if(now-awaySince>.82f&&(h>37||drift>64))armedForApproach=true;
                if(now-awaySince>.82f||h<1.6f){
                    enteredAt=-1;onApproach=readyCalled=false;
                }
                approachUntil=Min(approachUntil,now+.34f);
            }else{
                awaySince=-1;
                if(v.y<-.85f&&h>4)armedForApproach=true;
                bool approach=armedForApproach&&h<32&&drift<25&&v.y<.6f&&v.y>-4.5f;
                if(!approach&&!onApproach)enteredAt=-1;
                if(approach&&enteredAt<0)enteredAt=now;
                if(approach&&!onApproach&&now-enteredAt>.52f){
                    onApproach=true;approachUntil=now+2.65f;
                }
                if(approach&&onApproach&&!readyCalled&&Status=="READY"){
                    readyCalled=true;approachUntil=now+2.4f;
                }
            }
            if(active){onApproach=readyCalled=true;approachUntil=requestUntil=0;return 1;}
            return SmoothStep(0,1,(Max(approachUntil,requestUntil)-now)/.36f);
        }
        string oldCue;
        static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h,float anchor=.5f){
            var g=new GameObject(name,typeof(RectTransform));
            g.layer=parent.gameObject.layer;
            var rect=(RectTransform)g.transform;rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=new Vector2(anchor,.5f);
            rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(w,h);rect.anchoredPosition=new Vector2(x,y);
            return rect;
        }
        static Image Shade(RectTransform rect,Color c){
            var img=rect.gameObject.AddComponent<Image>();
            img.raycastTarget=false;img.color=c;return img;
        }
        void HideCue(){if(cue&&cue.gameObject.activeSelf)cue.gameObject.SetActive(false);}
        void RemoveCue(){
            if(cue)Destroy(cue.gameObject);
            cue=null;message=null;helmetHud=null;oldCue=null;opacity=null;
            enteredAt=awaySince=-1;approachUntil=requestUntil=nextCall=0;
            onApproach=readyCalled=armedForApproach=false;
        }
        bool EnsureCue(){
            if(!helmetHud)helmetHud=UnityEngine.Object.FindFirstObjectByType<CombatHUD>();
            if(!helmetHud||!helmetHud.isActiveAndEnabled||!helmetHud.targetDesignator)return false;
            if(cue&&message)return true;
            var canvas=helmetHud.targetDesignator.GetComponentInParent<Canvas>(true);
            if(!canvas)return false;
            var root=canvas.rootCanvas.transform;
            var face=helmetHud.GetComponentInChildren<TextMeshProUGUI>(true);
            if(!face||!face.font)return false;
            cue=Rect(root,"Owl | rope status",0,0,275,28);
            opacity=cue.gameObject.AddComponent<CanvasGroup>();
            opacity.interactable=false;opacity.blocksRaycasts=false;
            cue.anchorMin=cue.anchorMax=new Vector2(.5f,.705f);
            Shade(cue,new Color(.009f,.021f,.021f,.56f));
            leftEdge=Shade(Rect(cue,"L",1.35f,0,2.7f,24,0),Color.white);
            rightEdge=Shade(Rect(cue,"R",-1.35f,0,2.7f,24,1),Color.white);
            message=Rect(cue,"Insertion",0,.1f,495,31).gameObject.AddComponent<TextMeshProUGUI>();
            message.raycastTarget=false;message.font=face.font;
            message.fontSize=19;message.alignment=TextAlignmentOptions.Center;
            message.overflowMode=TextOverflowModes.Overflow;message.richText=false;
            message.characterSpacing=2;
            oldCue=null;return true;
        }
        void DrawCue(){
            if(!Active||air.disabled||!air.Ignition||!air.rb||!air.LocalSim||!GameManager.IsLocalAircraft(air)||
                (!active&&!PickupCue&&team.ammo==0)){HideCue();return;}
            bool supplied=!active&&Time.time<supplyNoticeUntil;
            float alpha=PickupCue?PickupOpacity:supplied?SmoothStep(0,1,(supplyNoticeUntil-Time.time)/.35f):CueLevel();
            var cam=CameraStateManager.i;
            if(alpha<=.001f||!cam||cam.followingUnit!=air||cam.mainCamera==null||CameraStateManager.cameraMode!=CameraMode.cockpit||
                (!active&&!PickupCue&&!supplied&&(!air.weaponManager||air.weaponManager.currentWeaponStation==null||
                !air.weaponManager.currentWeaponStation.Weapons.Contains(team)))||!EnsureCue()){
                HideCue();return;
            }
            opacity.alpha=alpha;
            if(!cue.gameObject.activeSelf){cue.gameObject.SetActive(true);redraw=0;}
            if(Time.time<redraw)return;
            redraw=Time.time+.078f;
            string text;
            Color tint=Instrument.amber;
            if(PickupCue){
                text=(PickingUp?"BOARDING":Status=="HOLD"?"ON HOLD":"PICKUP")+"   /   "+team.ammo+" ABOARD";
                if(Status!="HOLD")tint=PickingUp?Instrument.ice:Instrument.green;
            }else if(supplied){
                text=supplyNotice;tint=Instrument.green;
            }else if(Status=="TOO HIGH"){
                text="TOO HIGH   /   "+DescentReadout();
            }else if(Status=="READY"){
                text="RAPPEL READY   /   "+team.ammo+" ABOARD";tint=Instrument.green;
            }else if(Status=="ON FOOT"){text="DISMOUNT READY   /   "+team.ammo+" ABOARD";tint=Instrument.green;}
            else if(Status=="EXITING"){text="DISEMBARKING   /   "+team.ammo+" ABOARD";tint=Instrument.ice;}
            else if(Status=="SETTLE"){text="DISMOUNT   /   HOLD STILL";}
            else if(Status=="SLOW"){text="RAPPEL   /   HOLD HOVER";}
            else if(Status=="NO LZ"){text="SQUAD   /   NO CLEAR GROUND";}
            else if(Status=="LEVEL"){text="SQUAD   /   LEVEL AIRCRAFT";}
            else if(Status=="KIT FAIL"){text="SQUAD   /   BENCH DAMAGED";tint=Instrument.red;}
            else if(Status=="BREAK"){text="ROPE LIMIT   /   HOLD HOVER";tint=Instrument.red;}
            else if(Status=="RECOVER"){text="RECOVERING   /   "+team.ammo+" ABOARD";}
            else if(Status=="CLEAR"){text="TEAM CLEAR   /   STOWING";tint=Instrument.green;}
            else{text="RAPPEL   /   "+Status+"   "+team.ammo;tint=Instrument.ice;}
            if(oldCue==text)return;
            oldCue=text;
            message.text=text;message.color=tint;leftEdge.color=rightEdge.color=tint;
            cue.sizeDelta=new Vector2(Round(message.GetPreferredValues(text).x)+33,29);
        }
    }
}
