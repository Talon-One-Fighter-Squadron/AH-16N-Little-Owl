using UnityEngine;
using HarmonyLib;
using System.Reflection;
using V=UnityEngine.Vector3;

namespace AH16N {
    // Bind only to a fresh squad projectile. The game owns flight, contact,
    // target loss and damage. Never edit the shared weapon definition.
    internal sealed class JavelinFlight:MonoBehaviour {
        static readonly FieldInfo motors=AccessTools.Field(typeof(Missile),"motors");
        static readonly FieldInfo delay=motors==null||!motors.FieldType.IsArray?null:AccessTools.Field(motors.FieldType.GetElementType(),"delayTimer");
        static readonly FieldInfo arc=AccessTools.Field(typeof(OpticalSeeker),"loftAmount");
        float oldArc;
        Transform skin,fire,smoke,core;
        JavelinRoundArt.Wings wings;
        MeshRenderer stock;
        V firePos,fireScale,smokePos,smokeScale;
        bool active,hidden,departing;
        float started,initial,oldDelay;
        object first;
        OpticalSeeker seeker;
        Missile carrier;
        internal static Missile Launch(MissileDefinition prefab,Rider person,Unit owner,Unit target,float range){
            var look=person.TubeLook;V forward=look*V.forward,origin=person.TubeEnd;
            var shot=Spawner.i.SpawnMissile(prefab,origin+forward*.34f,look,forward*18.5f,target,owner);
            if(!shot)return null;
            try{
                if(!shot.TryGetComponent(out JavelinFlight flight))flight=shot.gameObject.AddComponent<JavelinFlight>();
                flight.Bind(shot,origin,forward,range);
                flight.TrackTeam(owner,target);
                JavelinPuff.Emit(person.TubeRear,origin,forward);
            }catch(System.Exception ex){
                LittleOwl.Log.LogWarning("Owl squad launch presentation: "+ex.Message);
            }
            return shot;
        }
        void Bind(Missile shot,V origin,V forward,float range){
            Restore();
            active=true;
            carrier=shot;
            var list=motors?.GetValue(shot) as System.Array;
            if(delay!=null&&list!=null&&list.Length>0){
                var stage=list.GetValue(0);
                oldDelay=(float)delay.GetValue(stage);
                first=stage;
                delay.SetValue(stage,.40f);
            }
            if(arc!=null&&TryGetComponent(out OpticalSeeker optic)){
                // The game's native loft is continuous through the dive.
                // Blend into a lower arc at the squad's minimum distance.
                float shortArc=Mathf.SmoothStep(1.12f,2.42f,Mathf.InverseLerp(320f,385f,range));
                float loft=Mathf.SmoothStep(shortArc,3.34f,Mathf.InverseLerp(390f,515f,range));
                oldArc=(float)arc.GetValue(optic);seeker=optic;
                arc.SetValue(optic,loft);
            }
            if(!TryGetComponent(out MeshRenderer renderer))return;
            if(!skin)skin=JavelinRoundArt.Create(transform,out wings);
            if(!skin)return;
            if(!core)core=JavelinPuff.Core(skin);
            stock=renderer;hidden=stock.forceRenderingOff;
            initial=-V.Dot(transform.position-origin,forward)-JavelinRoundArt.Tip+.02f;
            started=Time.time;departing=true;
            fire=transform.Find("FireParticles");
            smoke=transform.Find("smokeParticles");
            if(fire){
                firePos=fire.localPosition;fireScale=fire.localScale;
                fire.localPosition=V.forward*(JavelinRoundArt.Tail-.008f);fire.localScale=fireScale*.83f;
            }
            if(smoke){
                smokePos=smoke.localPosition;smokeScale=smoke.localScale;
                smoke.localPosition=V.forward*(JavelinRoundArt.Tail-.022f);smoke.localScale=smokeScale*.84f;
            }
            Align(0);
            stock.forceRenderingOff=true;
            skin.gameObject.SetActive(stock.enabled);
        }
        void Align(float age){
            skin.localPosition=V.forward*Mathf.SmoothStep(initial,0,age/.145f);
            wings.Set((age-.068f)/.17f);
            if(age>=.24f)departing=false;
        }
        void LateUpdate(){
            if(!active||!stock||!skin)return;
            if(departing)Align(Time.time-started);
            if(core&&carrier){
                bool on=carrier.EngineOn();
                if(core.gameObject.activeSelf!=on)core.gameObject.SetActive(on);
                if(on){
                    float age=Time.time-started;
                    float burn=Mathf.SmoothStep(1,.38f,(age-.78f)/.32f);
                    float pulse=1+.055f*Mathf.Sin(age*71)+.026f*Mathf.Sin(age*117);
                    core.localScale=new V(.68f+.32f*burn,.68f+.32f*burn,burn*pulse);
                }
            }
            if(skin.gameObject.activeSelf!=stock.enabled)skin.gameObject.SetActive(stock.enabled);
        }
        Unit coveredTarget;
        void TrackTeam(Unit owner,Unit target){
            coveredTarget=target;
            Sentry.RegisterFlight(owner,target,carrier);
        }
        void OnDisable()=>Restore();
        void Restore(){
            if(!ReferenceEquals(coveredTarget,null)){
                Sentry.EndFlight(coveredTarget,carrier);
                coveredTarget=null;
            }
            if(!active)return;
            active=departing=false;
            if(core)core.gameObject.SetActive(false);
            if(skin)skin.gameObject.SetActive(false);
            if(stock)stock.forceRenderingOff=hidden;
            if(fire){fire.localPosition=firePos;fire.localScale=fireScale;}
            if(smoke){smoke.localPosition=smokePos;smoke.localScale=smokeScale;}
            if(seeker)arc.SetValue(seeker,oldArc);
            if(first!=null)delay.SetValue(first,oldDelay);
            first=null;seeker=null;stock=null;fire=smoke=null;carrier=null;
        }
    }
}
