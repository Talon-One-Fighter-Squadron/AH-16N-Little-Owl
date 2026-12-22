using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class RescueWinch {
        HoistScope scope;
        internal bool guideVisible,guideReady;
        internal int guideCount;
        internal PilotDismounted guidePilot;
        internal Vector2 guideOffset;
        readonly List<PilotDismounted> survivors=new List<PilotDismounted>(8);
        float scanAt,routeAt;
        bool guideFailed,lastWet,lastDown,lastHigh;
        Phase routePhase;
        readonly List<PilotDismounted> eligible=new List<PilotDismounted>();
        readonly List<PilotDismounted> routes=new List<PilotDismounted>();
        readonly List<Vector2> marks=new List<Vector2>();
        const float GuideRange=40f;
        const float BearingRange=500f;

        bool GuideSelected(){
            if(!Live||!manager||!air.Ignition||air.HasEjected()||!GameManager.IsLocalAircraft(air)||
               (state!=Phase.Docked&&state!=Phase.Lowering&&state!=Phase.Ready&&state!=Phase.Approach))return false;
            var view=CameraStateManager.i;
            if(!view||view.followingUnit!=air||CameraStateManager.cameraMode!=CameraMode.cockpit)return false;
            if(!HoistSelected())return false;
            return !TryGetComponent<GroundRecovery>(out var ground)||!ground.Busy;
        }
        void ReleaseGuide(){
            scope?.Dispose();scope=null;guideFailed=false;
            ClearGuide();
        }
        void ClearGuide(){
            guideVisible=guideReady=false;guideCount=0;guidePilot=null;guideOffset=default;
            survivors.Clear();routes.Clear();eligible.Clear();scanAt=routeAt=0;
            scope?.Hide();
        }
        void UpdateGuide(){
            if(guideFailed)return;
            try{
                if(!GuideSelected()){ClearGuide();return;}
                PlotGuide();
            }catch(System.Exception ex){
                // A game HUD revision must never interrupt the winch itself.
                ReleaseGuide();guideFailed=true;
                LittleOwl.Log.LogWarning("Hoist guide unavailable: "+ex);
            }
        }
        void PlotGuide(){
            guideVisible=guideReady=false;guideCount=0;guidePilot=null;guideOffset=default;marks.Clear();
            // Use a level heading frame. A banked helicopter does not turn a
            // vertical separation into a lateral correction on the display.
            V forward=V.ProjectOnPlane(air.transform.forward,V.up).normalized;
            if(forward.sqrMagnitude<.5f){scope?.Hide();return;}
            V right=V.Cross(V.up,forward);
            bool parked=state==Phase.Docked,locked=state==Phase.Approach;
            V top=davit.position,origin=parked?top:box.position;
            bool scan=!locked&&(Time.time>=scanAt||routePhase!=state);
            if(scan){
                // Only keep the nearby pilots and one off-scale bearing.
                // Leave 10 m of margin for motion between position samples.
                survivors.Clear();
                PilotDismounted far=null;
                float range2=BearingRange*BearingRange;
                foreach(var p in LittleOwl.Pilots){
                    if(!p||!p.rb)continue;
                    V v=p.rb.position-origin;
                    float d=v.x*v.x+v.z*v.z;
                    if(d<=(GuideRange+10)*(GuideRange+10))survivors.Add(p);
                    else if(!parked&&d<=range2&&RescuePilot.Eligible(air,p,out _)){
                        far=p;range2=d;
                    }
                }
                if(far)survivors.Add(far);
                scanAt=Time.time+.25f;
                routePhase=state;
            }
            if(parked&&survivors.Count==0){scope?.Hide();return;}

            V probe=new V(origin.x,top.y+.2f,origin.z);
            bool below=RescueCable.Surface(probe,RescueCable.Limit+RescueCable.Hook+1,out var floor,out var normal,out bool wet);
            V bottom=floor+V.up*(wet?-.389f:.013f);
            bool high=!below||(top-bottom).magnitude>RescueCable.Limit+RescueCable.Hook;
            bool down=!parked&&cable.Down;
            if(down){bottom=cable.Base;wet=cable.Wet;high=false;}
            float reach=RescuePilot.PickupReach(wet);
            bool settled=down?cable.Velocity.sqrMagnitude<1.45f:air.rb.GetPointVelocity(top).sqrMagnitude<1.45f;
            bool refresh=scan||Time.time>=routeAt||routePhase!=state||lastWet!=wet||lastDown!=down||lastHigh!=high;
            if(refresh){
                routeAt=Time.time+.12f;routes.Clear();eligible.Clear();
                lastWet=wet;lastDown=down;lastHigh=high;routePhase=state;
            }
            int primary=-1;
            float nearest=float.PositiveInfinity;
            float outside=float.PositiveInfinity;
            Vector2 bearing=default;
            bool validRoute=false;
            int n=locked?(rider!=null&&rider.Valid?1:0):survivors.Count;
            for(int i=0;i<n;i++){
                var p=locked?rider.p:survivors[i];
                if(!p||!p.rb)continue;
                V delta=p.rb.position-origin;
                var xy=new Vector2(V.Dot(delta,right),V.Dot(delta,forward));
                float d=xy.sqrMagnitude;
                if(d>BearingRange*BearingRange||(parked&&d>GuideRange*GuideRange))continue;
                if(!locked){
                    if(refresh){
                        if(!RescuePilot.Eligible(air,p,out _))continue;
                        eligible.Add(p);
                    }else if(!eligible.Contains(p)||!RescuePilot.Available(air,p))continue;
                }
                // The ring is calibrated to 40 m. With the cable out and
                // nobody on scale, show one edge bearing and its true range.
                // An off-scale bearing is never a selectable pickup.
                if(d>GuideRange*GuideRange){
                    if(d<outside){outside=d;bearing=xy;}
                    continue;
                }
                bool reachable=locked;
                if(!locked&&!high&&normal.y>.79f&&d<=reach*reach){
                    if(refresh&&RescuePilot.PathToBasket(p.rb.position,bottom,parked?Q.LookRotation(forward):cable.Orientation,wet,out _,out _))routes.Add(p);
                    reachable=routes.Contains(p);
                }
                // Mirror the winch's nearest unobstructed choice. Keep distant
                // survivors visible as smaller bearings until one is claimed.
                if((reachable&&!validRoute)||(reachable==validRoute&&d<=nearest)){
                    primary=marks.Count;guidePilot=p;nearest=d;guideOffset=xy;validRoute=reachable;
                }
                marks.Add(xy);
            }
            if(parked&&primary<0){scope?.Hide();return;}
            guideReady=validRoute&&settled&&!high&&(parked||down);
            bool edge=primary<0&&outside<float.PositiveInfinity;
            int visibleCount=marks.Count;
            if(edge)marks.Add(bearing.normalized*(GuideRange-1.5f));
            string cue=high?"TOO HIGH":locked?Status:edge?"OUT OF RANGE":primary<0?"NONE IN 40 M":!validRoute?
                (nearest>reach*reach?"ALIGN":"REPOSITION"):!settled&&state!=Phase.Lowering?"HOLD HOVER":
                parked?"FIRE TO LOWER":state==Phase.Lowering?"LOWERING":"HOLD HOVER";
            if(scope==null)scope=new HoistScope(air.transform);
            if(scope.Draw(marks,edge?0:primary,reach,below,guideReady,high,cue,parked?-1:cable.Paid,edge?Sqrt(outside):-1)){
                guideVisible=true;guideCount=visibleCount;
            }else{guideReady=false;guidePilot=null;guideOffset=default;}
        }
    }

    // Borrow only the stock sling artwork at runtime. The native weapon
    // controller expects a real SlingloadHook and a selected cargo target.
    internal sealed class HoistScope {
        readonly Transform airframe;
        internal HoistScope(Transform airframe){this.airframe=airframe;}
        static readonly System.Reflection.FieldInfo meshPrefab=AccessTools.Field(typeof(PhysicalHUDRoot),"physicalSlingPrefab"),
            uiPrefab=AccessTools.Field(typeof(CombatHUD),"SlingUI");
        sealed class Marker {
            internal readonly Transform node;
            readonly Image icon;
            readonly MeshRenderer[] lines;
            Color last;
            internal Marker(Transform marker){
                node=marker;icon=node.GetComponent<Image>();
                if(!icon)lines=node.GetComponentsInChildren<MeshRenderer>(true);
            }
            internal void Tint(Color color){
                if(color==last)return;
                if(icon)icon.color=color;
                else foreach(var line in lines)HUDMeshRendererHelper.SetColor(line,color);
                last=color;
            }
        }
        readonly List<Marker> dots=new List<Marker>();
        TMP_Text[] labels;
        GameObject root;
        Transform radius;
        TMP_Text status,detail;
        bool physical;
        float scale;
        float fit,lift;
        Vector2 statusHome,detailHome;
        V[] labelSizes;
        V statusSize,detailSize;
        string lastCue;
        int lastTenths=-1;
        bool lastPilot;
        public void Hide(){if(root&&root.activeSelf)root.SetActive(false);}
        public void Dispose(){
            Hide();if(root)Object.Destroy(root);
            root=null;dots.Clear();labels=null;radius=null;status=null;detail=null;lastCue=null;lastTenths=-1;
            labelSizes=null;fit=lift=0;
        }
        static void Off(Transform parent,string path){
            var node=parent.Find(path);if(node)node.gameObject.SetActive(false);
        }
        bool Bind(){
            bool mesh=HUDModeManager.i&&HUDModeManager.i.IsPhysical3D;
            var parent=mesh?(PhysicalHUDRoot.i?PhysicalHUDRoot.i.HUDCenter:null):
                            (FlightHud.i?FlightHud.i.GetLegacyHUDCenter():null);
            if(dots.Count>0&&(!root||!radius||!status||!detail||!dots[0].node||physical!=mesh||root.transform.parent!=parent))Dispose();
            if(!parent||!parent.gameObject.activeInHierarchy||(!mesh&&!FlightHud.i.LegacyHUDVisible)){Hide();return false;}
            if(root)return true;
            var prefab=(mesh?meshPrefab?.GetValue(PhysicalHUDRoot.i):
                        CombatHUD.i?uiPrefab?.GetValue(CombatHUD.i):null) as GameObject;
            if(!prefab)return false;
            physical=mesh;
            root=Object.Instantiate(prefab,parent,false);
            root.name="AH16N Rescue alignment";
            var t=root.transform;
            foreach(var g in root.GetComponentsInChildren<Graphic>(true))g.raycastTarget=false;
            if(mesh){
                var controller=root.GetComponent<PhysicalHUDSlingState>();if(controller)controller.enabled=false;
                scale=t.Find("ReticleCircle").localScale.x/80;
                radius=t.Find("RangeRadiusCircle");Off(t,"RopeInfoText");
                var dot=t.Find("UnitMarker");Off(dot,"UnitForwardMarker");
                foreach(Transform line in dot){
                    bool horizontal=line.name=="LineTop"||line.name=="LineBottom";
                    float sign=line.name=="LineLeft"||line.name=="LineBottom"?-1:1;
                    line.localPosition=(horizontal?V.up:V.right)*(.62f*sign);
                    line.localScale=horizontal?new V(1.46f,.22f,1):new V(.22f,1.24f,1);
                }
                dots.Add(new Marker(dot));
            }else{
                var controller=root.GetComponent<HUDSlingState>();if(controller)controller.enabled=false;
                var ret=(RectTransform)t.Find("Reticle");
                scale=ret.sizeDelta.x/80;
                radius=t.Find("CenterImage");
                var dot=(RectTransform)ret.Find("Target");Off(dot,"direction");Off(dot,"ropeInfo");
                dot.sizeDelta=Vector2.one*15;
                dot.GetComponent<Image>().fillCenter=false;dots.Add(new Marker(dot));
            }
            dots[0].node.localRotation=Q.Euler(0,0,45);
            labels=t.Find(mesh?"RangeObject":"rangeObject").GetComponentsInChildren<TMP_Text>(true);
            labelSizes=new V[labels.Length];
            for(int i=0;i<labels.Length;i++)labelSizes[i]=labels[i].transform.localScale;
            status=t.Find(mesh?"HookStateText":"HookState").GetComponent<TMP_Text>();
            detail=t.Find(mesh?"VehicleInfoText":"vehicleInfo").GetComponent<TMP_Text>();
            statusHome=status.rectTransform.anchoredPosition;statusSize=status.transform.localScale;
            detailHome=detail.rectTransform.anchoredPosition;detailSize=detail.transform.localScale;
            foreach(var text in new[]{status,detail}){
                text.gameObject.SetActive(true);text.enabled=true;text.alignment=TextAlignmentOptions.Center;
                text.textWrappingMode=TextWrappingModes.NoWrap;text.overflowMode=TextOverflowModes.Overflow;
            }
            return true;
        }
        void FitWindshield(){
            // Work in the aircraft's forward plane so banking and looking
            // around do not move the chart relative to the instruments.
            // These are the two upper edges of the modeled instrument hood.
            var cam=CameraStateManager.i.mainCamera;
            float ring=40*scale;
            float usable=.70f;
            if(cam&&airframe){
                V eye=airframe.InverseTransformPoint(cam.transform.position);
                float slope=Min((eye.y-.474305f)/Max(.1f,1.487707f-eye.z),
                                (eye.y-.456854f)/Max(.1f,1.594694f-eye.z));
                var parent=root.transform.parent;
                float distance=physical?PhysicalHUDRoot.i.CollimationDistance:
                    cam.pixelHeight*.5f/Tan(.5f*cam.fieldOfView*Deg2Rad);
                // Keep room for a diamond sitting on the outer 40 m ring.
                usable=Clamp(slope*distance/(ring*Max(.001f,parent.lossyScale.y))-.13f,-.09f,.92f);
            }
            // Centre on the waterline at normal zoom. With a low seat or
            // wide lens, share the space up to the fixed heading readout.
            float next=Min(Max(.64f,usable),(.92f+usable)*.5f);
            float rise=Max(0,next-usable)*ring;
            if(Abs(fit-next)<.003f&&Abs(lift-rise)<.003f*ring)return;
            fit=next;lift=rise;
            var t=root.transform;
            t.localScale=V.one*fit;
            if(physical)t.localPosition=V.up*lift;
            else ((RectTransform)t).anchoredPosition=Vector2.up*lift;
            // Keep the native type size and separation from the heading.
            // Only the chart and its metres-to-screen mapping change.
            status.rectTransform.anchoredPosition=(statusHome-Vector2.up*lift)/fit;
            detail.rectTransform.anchoredPosition=(detailHome-Vector2.up*lift)/fit;
            status.transform.localScale=statusSize/fit;
            detail.transform.localScale=detailSize/fit;
            for(int i=0;i<labels.Length;i++)labels[i].transform.localScale=labelSizes[i]/fit;
        }
        internal bool Draw(List<Vector2> offsets,int primary,float reach,bool below,bool ready,bool high,string cue,float paid,float offScale){
            if(!Bind())return false;
            if(!root.activeSelf)root.SetActive(true);
            FitWindshield();
            var theme=ThemeManager.Active.ColorTheme;
            Color normal=theme.AllClear;
            status.color=high?theme.Warning:normal;
            if(cue!=lastCue){status.SetText(cue);lastCue=cue;}
            detail.color=normal;
            bool pilot=primary>=0;
            int tenths=RoundToInt((offScale>0?offScale:pilot?offsets[primary].magnitude:paid)*10);
            if(lastPilot!=pilot||lastTenths!=tenths){
                detail.SetText(pilot?"PILOT  {0:1}m":"CABLE  {0:1}m",tenths*.1f);
                lastPilot=pilot;lastTenths=tenths;
            }
            if(radius.gameObject.activeSelf!=below)radius.gameObject.SetActive(below);
            if(physical)radius.localScale=V.one*(2*reach*scale);
            else ((RectTransform)radius).sizeDelta=Vector2.one*(2*reach*scale);
            // Keep the original scale labels, except for the one a pilot
            // would pass under. Leave space for both the glyph and outline.
            foreach(var label in labels){
                Vector2 pos=root.transform.InverseTransformPoint(label.transform.position);
                bool clear=true;
                foreach(var xy in offsets){
                    var delta=(pos/scale-xy)*fit;
                    if(Abs(delta.x)<5&&Abs(delta.y)<3.65f){clear=false;break;}
                }
                if(label.enabled!=clear)label.enabled=clear;
            }
            var template=dots[0].node;
            while(dots.Count<offsets.Count)dots.Add(new Marker(Object.Instantiate(template,template.parent,false)));
            for(int i=0;i<dots.Count;i++){
                var dot=dots[i].node;
                bool show=i<offsets.Count;
                if(dot.gameObject.activeSelf!=show)dot.gameObject.SetActive(show);
                if(!show)continue;
                dots[i].Tint(i==primary&&!ready?theme.Warning:normal);
                dot.localScale=V.one*((i==primary?1.2f:.75f)/fit);
                var uv=offsets[i]*scale;
                if(physical)dot.localPosition=new V(uv.x,uv.y,-.012f);
                else ((RectTransform)dot).anchoredPosition=uv;
            }
            return root.activeInHierarchy;
        }
    }
}
