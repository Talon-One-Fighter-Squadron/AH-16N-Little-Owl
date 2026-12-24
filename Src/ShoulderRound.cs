using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N {
    // The game mounts the IRM mesh on its physics root. Leave that transform,
    // collider and flight model alone. Use a single visible renderer sharing
    // the game's mesh and material only on this squad's instance.
    internal sealed class ShoulderRound : MonoBehaviour {
        const float Length=1.16f, Width=.064f;
        MeshRenderer stock,skin;
        Transform fire,smoke,trail;
        V firePos,smokePos,fireSize,smokeSize,trailSize;
        V muzzle,carrier;
        float tail,initial,started;
        bool oldHide,active,departing;
        internal static void Show(Missile missile,V origin,V velocity){
            var root=missile.transform;
            if(!root.TryGetComponent(out MeshFilter filter)||!filter.sharedMesh||
               !root.TryGetComponent(out MeshRenderer renderer))return;
            var bounds=filter.sharedMesh.bounds;
            if(bounds.size.z<Length||bounds.size.x<=.001f||bounds.size.y<=.001f)return;
            if(!root.TryGetComponent(out ShoulderRound round))round=root.gameObject.AddComponent<ShoulderRound>();
            round.Bind(renderer,filter.sharedMesh,bounds,origin,velocity);
        }
        void Bind(MeshRenderer source,Mesh mesh,Bounds bounds,V origin,V velocity){
            Restore();
            stock=source;
            if(!skin){
                var child=new GameObject("Owl shoulder round");
                child.SetActive(false);
                child.transform.SetParent(transform,false);
                child.AddComponent<MeshFilter>().sharedMesh=mesh;
                skin=child.AddComponent<MeshRenderer>();
                fire=transform.Find("FireParticles");
                smoke=transform.Find("smokeParticles");
                if(smoke)trail=smoke.Find("smokeTrail");
            }
            skin.gameObject.layer=gameObject.layer;
            skin.sharedMaterial=stock.sharedMaterial;
            skin.shadowCastingMode=stock.shadowCastingMode;
            skin.receiveShadows=stock.receiveShadows;
            skin.renderingLayerMask=stock.renderingLayerMask;
            skin.enabled=stock.enabled;
            float width=Width/Mathf.Max(bounds.size.x,bounds.size.y),length=Length/bounds.size.z;
            skin.transform.localScale=new V(width,width,length);
            tail=bounds.min.z*length;
            // Show the nose crossing the lip first. The visual rejoins the
            // native projectile smoothly once the whole body has cleared.
            initial=-V.Dot(transform.position-origin,transform.forward)-bounds.max.z*length+.16f;
            muzzle=origin;carrier=velocity;started=Time.time;
            if(fire){firePos=fire.localPosition;fireSize=fire.localScale;fire.localScale=fireSize*width;}
            if(smoke){smokePos=smoke.localPosition;smokeSize=smoke.localScale;smoke.localScale=smokeSize*length;}
            if(trail){trailSize=trail.localScale;trail.localScale=trailSize*length;}
            oldHide=stock.forceRenderingOff;
            active=departing=true;
            Align(0);
            stock.forceRenderingOff=true;
            skin.gameObject.SetActive(true);
        }
        void Align(float age){
            float f=Mathf.Clamp01(age/.138f);
            float z=initial*(1-f*f*(3-2*f));
            skin.transform.localPosition=new V(0,0,z);
            // Keep exhaust at the mouth until the tail has exited.
            float aft=tail+z;
            if(f<1)aft=Mathf.Max(aft,V.Dot(muzzle+carrier*age-transform.position,transform.forward)+.036f);
            if(fire)fire.localPosition=new V(firePos.x,firePos.y,aft-.006f);
            if(smoke)smoke.localPosition=new V(smokePos.x,smokePos.y,aft-.023f);
            if(f>=1)departing=false;
        }
        void LateUpdate(){
            if(!active)return;
            if(departing)Align(Time.time-started);
            if(skin.enabled!=stock.enabled)skin.enabled=stock.enabled;
        }
        void OnDisable()=>Restore();
        void Restore(){
            if(!active)return;
            active=departing=false;
            if(skin)skin.gameObject.SetActive(false);
            if(stock)stock.forceRenderingOff=oldHide;
            if(fire){fire.localPosition=firePos;fire.localScale=fireSize;}
            if(smoke){smoke.localPosition=smokePos;smoke.localScale=smokeSize;}
            if(trail)trail.localScale=trailSize;
        }
    }
}
