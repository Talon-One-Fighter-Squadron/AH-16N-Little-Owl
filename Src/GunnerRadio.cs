using System;
using System.IO;
using UnityEngine;

namespace AH16N {
    internal sealed partial class Transport {
        static AudioClip portLock,starboardLock;
        static bool clipWarning;
        AudioSource guardVoice;

        static AudioClip Voice(string side){
            using(var source=typeof(Transport).Assembly.GetManifestResourceStream("OwlLock"+side+".pcm")){
                if(source==null||source.Length<4800||source.Length>96000||source.Length%2!=0)
                    throw new InvalidDataException("Missing or invalid voice clip for "+side);
                var data=new float[source.Length/2];
                using(var reader=new BinaryReader(source)){
                    for(int i=0;i<data.Length;i++)data[i]=reader.ReadInt16()/32768f;
                }
                var clip=AudioClip.Create("Owl "+side+" gunner",data.Length,1,24000,false);
                if(clip.SetData(data,0))return clip;
                UnityEngine.Object.Destroy(clip);
                throw new InvalidDataException("Could not load voice for "+side);
            }
        }
        internal static void ReleaseRadio(){
            if(portLock)UnityEngine.Object.Destroy(portLock);
            if(starboardLock)UnityEngine.Object.Destroy(starboardLock);
            portLock=starboardLock=null;
            clipWarning=false;
        }
        static void PrepareRadio(){
            if(clipWarning||portLock&&starboardLock)return;
            try{
                if(!portLock)portLock=Voice("Port");
                if(!starboardLock)starboardLock=Voice("Starboard");
            }catch(Exception e){
                clipWarning=true;
                LittleOwl.Log.LogWarning("Gunner intercom unavailable. "+e.Message);
            }
        }

        float ReportLock(int seat){
            if(!this||radio==null||!Active||air.disabled||air.HasEjected()||!GameManager.IsLocalAircraft(air))return 0;
            var line=seat==2?portLock:starboardLock;
            if(!line)return 0;
            if(!guardVoice){
                var speaker=new GameObject("Little Owl crew intercom");
                speaker.transform.SetParent(transform,false);
                guardVoice=speaker.AddComponent<AudioSource>();
                guardVoice.playOnAwake=false;
                guardVoice.spatialBlend=0;
                guardVoice.dopplerLevel=0;
                guardVoice.priority=48;
                guardVoice.volume=.56f;
                if(SoundManager.i)guardVoice.outputAudioMixerGroup=SoundManager.i.InterfaceMixer;
            }
            if(guardVoice.isPlaying)return 0;
            guardVoice.panStereo=seat==2?-.14f:.14f;
            guardVoice.clip=line;
            guardVoice.Play();
            // Leave time for the game's audio buffers, including slow frames.
            return (line.length+.14f)*Mathf.Clamp(Time.timeScale,.1f,4);
        }
        void EndRadio(){
            radio?.Disconnect();radio=null;
            if(guardVoice)Destroy(guardVoice.gameObject);
            guardVoice=null;
        }
    }
}
