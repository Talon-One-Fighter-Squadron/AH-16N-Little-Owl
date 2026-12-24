using System;
using HarmonyLib;
using UnityEngine;

namespace AH16N {
    // HeloControlsFilter omits the fixed-wing assist call. Use the same
    // AimAssist object that just calculated this aircraft's HUD solution.
    internal struct GauAssist {
        ControlsFilter filter;
        Action<Aircraft> assist;
        AccessTools.FieldRef<object,float> targetDistance;
        ControlInputs inputs;
        PID pitch,yaw,roll;
        WeaponStation station;
        Unit target;
        GlobalPosition sight;
        float drift;
        int previousAmmo;
        float recoilTrim,previousResponse;

        void Bind(ControlsFilter source){
            filter=source;
            assist=null;
            try {
                // GetAim has already populated the three runtime PIDs. Apply
                // the CAS1 gains to those instances, never to flight control PIDs.
                var native=AccessTools.Field(typeof(ControlsFilter),"aimAssist").GetValue(source);
                var type=native.GetType();
                targetDistance=AccessTools.FieldRefAccess<float>(type,"targetDist");
                pitch=(PID)AccessTools.Field(type,"xPID").GetValue(native);
                yaw=(PID)AccessTools.Field(type,"yPID").GetValue(native);
                roll=(PID)AccessTools.Field(type,"zPID").GetValue(native);
                inputs=(ControlInputs)AccessTools.Field(type,"inputs").GetValue(native);
                var method=AccessTools.Method(type,"Assist",new[]{typeof(Aircraft)});
                var call=(Action<Aircraft>)Delegate.CreateDelegate(typeof(Action<Aircraft>),native,method);
                pitch.SetValues(.10f,.04f,.01f);
                yaw.SetValues(.20f,.03f,.01f);
                roll.SetValues(.01f,0,.005f);
                assist=call;
            }catch(Exception ex){
                LittleOwl.Log.LogWarning("Brawler aim assist unavailable, using manual guns. "+ex.Message);
            }
        }
        internal void Clear(){
            if(station==null)return;
            station=null;
            target=null;
            previousAmmo=-1;
            recoilTrim=previousResponse=0;
            drift=0;
            pitch.Reseti();yaw.Reseti();roll.Reseti();
        }
        internal void Observe(ControlsFilter source,WeaponStation weapon,Unit observed,GlobalPosition lead){
            if(filter!=source){
                Clear();
                Bind(source);
            }
            if(assist==null)return;
            if(station!=weapon||target!=observed)Clear();
            station=weapon;
            target=observed;
            sight=lead;
        }
        internal void Step(Aircraft a,ControlInputs c){
            if(station==null)return;
            if(!filter||!ReferenceEquals(c,inputs)||!a.weaponManager||a.weaponManager.currentWeaponStation!=station||
               !target||target.disabled||station.Ammo<=0||station.SafetyIsOn(a)||a.radarAlt<0||
               (filter.HasFlightAssist()&&!a.flightAssist)){
                Clear();
                return;
            }
            var selected=a.weaponManager.GetTargetList();
            if(selected.Count==0||selected[0]!=target){
                Clear();
                return;
            }
            // Native tracking and engagement, then damp only its contribution.
            // The jet's pitch/yaw changes arrive late relative to a light
            // helicopter's rates. Avoid a time filter that adds even more lag.
            float x=c.pitch,y=c.yaw,z=c.roll;
            // The stock controller only uses distance for its gain and
            // near cutoff. Give it a close-range operating band here, after
            // CalcAim has finished with the real ballistic distance. Restore
            // it before returning to the sight and the rest of the game.
            ref float range=ref targetDistance(assist.Target);
            float actual=range;
            float fade=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(300f,500f,actual));
            if(actual>300f&&actual<1300f){
                try{
                    range=1000f+300f*fade;
                    assist(a);
                }finally{range=actual;}
            }else assist(a);
            int ammo=station.GetAmmoTotal();
            int spent=previousAmmo-ammo;
            previousAmmo=ammo;
            if((x==c.pitch&&y==c.yaw&&z==c.roll)||!a.rb){
                recoilTrim=previousResponse=0;
                drift=0;
                return;
            }
            var rate=a.transform.InverseTransformDirection(a.rb.angularVelocity)*(Mathf.Rad2Deg*fade);
            float stick=Mathf.Max(Mathf.Abs(x),Mathf.Max(Mathf.Abs(y),Mathf.Abs(z)));
            float blend=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.23f,stick));
            // Taper only the assist beyond the close band. Use the actual
            // HUD distance, not the short-range value supplied to the PID.
            blend*=Mathf.SmoothStep(1f,.80f,Mathf.InverseLerp(.39f*1852f,1300f,actual));
            // Retain the native gates and limits. At full override, hand back
            // the exact shaped axes. Never write thrust or rigidbody state.
            // The fixed mounts pull the nose down before the next CCIP update.
            // Smooth actual discharges over roughly one firing interval. A
            // single gun contributes half as much. Ignore rearming and jettison.
            float dt=Time.fixedDeltaTime;
            float response=.011f*rate.x;
            if(blend>0f&&fade>0f&&(recoilTrim>0f||(spent>0&&spent<=2))){
                float impulse=spent>0&&spent<=2?spent*.00036f:0f;
                bool continuing=recoilTrim>0f;
                float alpha=1f-Mathf.Exp(-dt/.044f);
                recoilTrim=Mathf.Min(.020f,Mathf.Lerp(recoilTrim,impulse/dt,alpha));
                if(recoilTrim<.00005f)recoilTrim=0;
                // Paired discharges and measured pitch rate spike on the
                // same step. Average only this response, keeping the first
                // shot, native cue, and all pilot input immediate.
                float sample=response+fade*recoilTrim;
                response=continuing?.5f*(sample+previousResponse):sample;
                previousResponse=sample;
            }else recoilTrim=previousResponse=0;
            // Only settle a persistent drift at the existing lead cue. Never
            // accumulate trim during a sweep, outside the gate or on override.
            float near=fade*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(850f,720f,actual));
            float vertical=0f;
            if(near>0f&&blend>0f){
                var cue=a.transform.InverseTransformDirection(sight.ToLocalPosition()-a.transform.position);
                if(cue.z>1f){
                    float h=cue.x*(Mathf.Rad2Deg/cue.z),v=cue.y*(Mathf.Rad2Deg/cue.z);
                    float hold=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.5f,.9f,Mathf.Max(Mathf.Abs(h),Mathf.Abs(v))));
                    hold*=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.7f,1.7f,Mathf.Abs(rate.y)));
                    hold*=blend;
                    drift=Mathf.Clamp(drift+dt*(.18f*h*hold-Mathf.Lerp(9f,.25f,hold)*drift),-.042f,.042f);
                    vertical=hold*Mathf.Clamp(.033f*v,-.012f,.012f);
                }else drift=0;
            }else drift=0;
            c.pitch=x+blend*Mathf.Clamp(.85f*(c.pitch-x)-response-near*vertical,-.10f,.10f);
            c.yaw=y+blend*Mathf.Clamp(.74f*(c.yaw-y)-.014f*rate.y+near*drift,-.10f,.10f);
            c.roll=z+blend*Mathf.Clamp(.40f*(c.roll-z)+.003f*rate.z,-.05f,.05f);
        }
    }
}
