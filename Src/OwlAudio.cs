using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using HarmonyLib;
using Object=UnityEngine.Object;

namespace AH16N {
    // Shared mono PCM, loaded only once per sound. The engine still owns the
    // mixer, listener, Doppler, cockpit selection and distance attenuation.
    internal static class OwlAudio {
        static readonly Dictionary<string,AudioClip> library=new Dictionary<string,AudioClip>();
        internal static AudioClip Get(string key){
            if(library.TryGetValue(key,out var clip))return clip;
            try {
                using(var stream=typeof(OwlAudio).Assembly.GetManifestResourceStream("OwlAudio."+key+".pcm")){
                    if(stream==null||stream.Length<512||stream.Length>960000||(stream.Length&1)!=0)
                        throw new InvalidDataException("Missing PCM or invalid size");
                    int count=(int)stream.Length/2;
                    float[] data=new float[count];
                    byte[] bytes=new byte[8192];
                    for(int index=0;index<count;){
                        int got=stream.Read(bytes,0,bytes.Length);
                        if(got<=0||(got&1)!=0)throw new EndOfStreamException();
                        for(int i=0;i<got;i+=2)data[index++]=(short)(bytes[i]|bytes[i+1]<<8)/32768f;
                    }
                    clip=AudioClip.Create("Owl "+key,count,1,32000,false);
                    if(!clip||!clip.SetData(data,0))throw new InvalidDataException("PCM transfer failed");
                }
            } catch(Exception ex){
                LittleOwl.Log.LogWarning("Audio unavailable for "+key+" ("+ex.Message+")");
                if(clip)Object.Destroy(clip);
                clip=null;
            }
            library[key]=clip;
            return clip;
        }
        internal static void Release(){
            foreach(var clip in library.Values)if(clip)Object.Destroy(clip);
            library.Clear();
        }
        internal static AudioSource Mount(Transform parent,string key,AudioSource channel,float near,float far,bool loop=true){
            var clip=Get(key);
            if(!clip||!parent||!channel)return null;
            var anchor=new GameObject("Owl "+key);
            anchor.transform.SetParent(parent,false);
            var voice=anchor.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.loop=loop;voice.volume=0;
            voice.spatialBlend=1;voice.dopplerLevel=0;
            voice.outputAudioMixerGroup=channel.outputAudioMixerGroup;
            voice.minDistance=near;voice.maxDistance=far;voice.clip=clip;
            return voice;
        }
        internal static void Stop(AudioSource voice){
            if(!voice)return;
            if(voice.isPlaying)voice.Stop();
            voice.volume=0;
        }
        internal static void Follow(AudioSource voice,float gain,float pitch,float response){
            if(!voice||!voice.isActiveAndEnabled)return;
            float v=voice.volume;
            if(gain<=0&&v<=0)return;
            float k=1-Mathf.Exp(-response*Mathf.Min(.12f,Time.deltaTime));
            v=Mathf.Lerp(v,gain,k);
            if(gain<=0&&v<.001f){Stop(voice);return;}
            voice.volume=v;
            voice.pitch=Mathf.Lerp(voice.pitch,pitch,voice.isPlaying?k:1);
            if(!voice.isPlaying&&v>0&&Time.timeScale>0&&!AudioListener.pause)voice.Play();
        }
        internal static AudioSource Read(Component c,string name){
            return c?AccessTools.Field(c.GetType(),name)?.GetValue(c) as AudioSource:null;
        }
        internal static void Swap(AudioSource voice,AudioClip clip){
            if(!voice||!clip||voice.clip==clip)return;
            bool running=voice.isPlaying;
            voice.clip=clip;
            if(running&&voice.isActiveAndEnabled)voice.Play();
        }
    }

    internal sealed partial class FlightDeck {
        DuctedFan audioFan;
        AudioSource tailTrack,lightoff,shutdown,shaftTrack;
        internal AudioSource EffectsReference=>shaftTrack;
        AudioClip insideTrack;
        float startLevel;
        bool wasIgnited;
        void FitFlightSound(){
            if(!a||!shaft||!engine)return;
            var motor=engine.GetComponent<AudioSource>();
            var hub=shaft.GetComponent<AudioSource>();
            shaftTrack=OwlAudio.Read(shaft,"rotorSource")??hub;
            var ext=AccessTools.Field(typeof(RotorShaft),"exteriorSound");
            var cab=AccessTools.Field(typeof(RotorShaft),"interiorSound");
            var disc=OwlAudio.Get("Disc");insideTrack=OwlAudio.Get("Headset");
            if(shaftTrack&&disc&&insideTrack&&ext?.FieldType==typeof(AudioClip)&&cab?.FieldType==typeof(AudioClip)){
                var old=cab.GetValue(shaft) as AudioClip;
                bool inCab=old&&shaftTrack.clip==old;
                ext.SetValue(shaft,disc);cab.SetValue(shaft,insideTrack);
                OwlAudio.Swap(shaftTrack,inCab?insideTrack:disc);
            }
            var turbine=OwlAudio.Read(engine,"turbineAudio")??motor;
            OwlAudio.Swap(turbine,OwlAudio.Get("Turbine"));
            lightoff=OwlAudio.Read(engine,"startupAudio");
            if(lightoff){
                startLevel=lightoff.volume;
                OwlAudio.Swap(lightoff,OwlAudio.Get("Lightoff"));
            }
            audioFan=a.GetComponentInChildren<DuctedFan>(true);
            if(audioFan&&!OwlAudio.Read(audioFan,"fanSource")&&!tailTrack)
                tailTrack=OwlAudio.Mount(audioFan.transform,"Tail",shaftTrack,7,165);
            if(!shutdown)shutdown=OwlAudio.Mount(engine.transform,"RunDown",turbine,8,120,false);
            wasIgnited=a.Ignition;
        }
        void QuietFlightSound(){
            OwlAudio.Stop(tailTrack);OwlAudio.Stop(shutdown);
            if(lightoff){if(lightoff.isPlaying)lightoff.Stop();lightoff.volume=startLevel;}
            wasIgnited=false;
        }
        void UpdateFlightSound(){
            if(Time.deltaTime<=0)return;
            bool alive=!a.disabled&&engine&&enginePart&&!enginePart.IsDetached()&&engine.isActiveAndEnabled;
            bool litNow=alive&&a.Ignition;
            if(lightoff){
                if(litNow){
                    if(lightoff.volume!=startLevel)lightoff.volume=startLevel;
                }else if(lightoff.isPlaying){
                    lightoff.volume=Mathf.MoveTowards(lightoff.volume,0,Time.deltaTime*3.5f);
                    if(lightoff.volume<=0)lightoff.Stop();
                }
            }
            if(shutdown){
                if(wasIgnited&&!litNow&&alive&&engine.GetRPMRatio()>.28f&&shutdown.isActiveAndEnabled){
                    shutdown.volume=.24f*Mathf.InverseLerp(.2f,.86f,engine.GetRPMRatio());
                    shutdown.Play();
                }else if((litNow||!alive)&&shutdown.isPlaying){
                    shutdown.volume=Mathf.MoveTowards(shutdown.volume,0,Time.deltaTime*2);
                    if(shutdown.volume<=0)shutdown.Stop();
                }
            }
            wasIgnited=litNow;
            if(!tailTrack)return;
            bool spinning=audioFan&&audioFan.isActiveAndEnabled&&shaftTrack&&shaftTrack.isPlaying&&!a.disabled&&a.displayDetail>=1;
            float rpm=spinning?Mathf.Clamp(audioFan.GetRPM()/3000f,0,1.15f):0;
            float gain=spinning?shaftTrack.volume*(shaftTrack.clip==insideTrack?.083f:.29f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.83f,rpm)):0;
            OwlAudio.Follow(tailTrack,gain,Mathf.Max(.2f,rpm),21);
        }
    }

    internal sealed partial class RescueWinch {
        AudioSource winchAudio,sprayAudio;
        float lastPaid,winchRate;
        void FitWinchSound(){
            var deck=air.GetComponent<FlightDeck>();
            var reference=deck?deck.EffectsReference:null;
            if(!reference){
                var hub=air.GetComponentInChildren<RotorShaft>(true);
                reference=OwlAudio.Read(hub,"rotorSource")??hub?.GetComponent<AudioSource>();
            }
            if(!reference)return;
            winchAudio=OwlAudio.Mount(davit,"Hoist",reference,5,52);
            sprayAudio=OwlAudio.Mount(box,"Spray",reference,6,65);
            lastPaid=cable.Paid;winchRate=0;
        }
        void MeasureTravel(float dt){
            if(dt<=0)return;
            float rate=Mathf.Clamp((cable.Paid-lastPaid)/dt,-5,5);
            lastPaid=cable.Paid;
            winchRate=Lerp(winchRate,rate,1-Exp(-dt*27));
        }
        void UpdateWinchSound(){
            if(!winchAudio&&!sprayAudio&&state!=Phase.Docked&&Time.time>=retryAudio){
                retryAudio=Time.time+1f;
                FitWinchSound();
            }
            bool underway=state!=Phase.Docked&&Live;
            bool motor=underway&&(state==Phase.Raise||state==Phase.Recall||state==Phase.Lowering);
            float move=motor?InverseLerp(.04f,1.2f,Abs(winchRate)):0;
            float wet=underway&&cable.Wet?InverseLerp(.002f,.19f,cable.Draft):0;
            float effort=Clamp01(weight/90);
            OwlAudio.Follow(winchAudio,move*(.27f+.04f*effort),.82f+.22f*move-.10f*effort,34);
            OwlAudio.Follow(sprayAudio,wet*(.28f+.17f*Clamp01(cable.Velocity.magnitude*.8f)+(state==Phase.Board?.09f:0)),.94f+.085f*wet,26);
            if(!underway){lastPaid=RescueCable.Dock;winchRate=0;}
        }
        float retryAudio;
        void QuietWinch(){
            OwlAudio.Stop(winchAudio);OwlAudio.Stop(sprayAudio);
            lastPaid=RescueCable.Dock;winchRate=0;
        }
    }
}
