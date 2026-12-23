using System;
using System.Collections.Generic;
using UnityEngine;

namespace AH16N {
    public sealed partial class LittleOwl {
        static readonly int PaintMap=Shader.PropertyToID("_BaseMap");
        static readonly int BadgeRect=Shader.PropertyToID("_BadgeRect");
        static readonly int BadgeFit=Shader.PropertyToID("_BadgeFit");
        static readonly int BadgeColor=Shader.PropertyToID("_BaseColor");

        // The stock livery loader owns selection, skin lifetime and fallback.
        // URP uses _BaseMap, and a painted slot is not always the first one.
        // Work only on load / replacement and preserve the damage channels.
        static void ApplyFinish(LiveryData __0,Aircraft ___aircraft,LiveryKey ___key){
            var plane=___aircraft;
            if(!IsBird(plane)||!__0||!__0.Texture)return;
            var scheme=__0.Texture;
            if(___key.Type==LiveryKey.KeyType.Builtin && scheme.name=="Coating" &&
                (plane.GetAircraftParameters()?.liveries?.Count??0)<4)return; // legacy blueprint, shared fabric tile
            Sprite badge=null;
            if(___key.Type==LiveryKey.KeyType.Builtin && (uint)___key.Index<2u){
                var list=plane.GetAircraftParameters()?.liveries;
                if(list!=null&&list.Count>=4){
                    var faction=list[___key.Index].faction;
                    if(faction)badge=faction.factionColorLogo;
                }
            }
            var block=new MaterialPropertyBlock();
            var mats=new List<Material>(16);
            var scratch=new List<MeshRenderer>(280);
            plane.GetComponentsInChildren<MeshRenderer>(true,scratch);
            var surfaces=new HashSet<MeshRenderer>(scratch);
            // A custom skin can finish loading after the physics parts have
            // left the hierarchy. Include attached sections without repainting debris.
            if(plane.partLookup!=null)foreach(var part in plane.partLookup){
                if(!part||part.IsDetached()||part.transform.IsChildOf(plane.transform))continue;
                part.GetComponentsInChildren<MeshRenderer>(true,scratch);
                surfaces.UnionWith(scratch);
            }
            foreach(var r in surfaces){
                r.GetSharedMaterials(mats);
                for(int i=0;i<mats.Count;i++){
                    var m=mats[i];if(!m)continue;
                    string id=m.name;
                    if(id.StartsWith("AH16N_AircraftSkin",StringComparison.Ordinal)){
                        r.GetPropertyBlock(block,i);
                        block.SetTexture(PaintMap,scheme);
                        r.SetPropertyBlock(block,i);
                    }else if(id.StartsWith("AH16N_Insignia",StringComparison.Ordinal)){
                        r.GetPropertyBlock(block,i);
                        if(badge&&badge.texture){
                            var tex=badge.texture;
                            var rect=UnityEngine.Sprites.DataUtility.GetOuterUV(badge);
                            block.SetVector(BadgeRect,new Vector4(rect.x,rect.y,rect.z-rect.x,rect.w-rect.y));
                            // Use the opaque emblem footprint. The BDF shield is
                            // significantly wider than the Primevan roundel.
                            float aspect=(rect.z-rect.x)*tex.width/Mathf.Max(1f,(rect.w-rect.y)*tex.height);
                            float height=Mathf.Min(.193f,.284f/aspect);
                            block.SetVector(BadgeFit,new Vector4(.296f/(height*aspect),.228f/height,0,0));
                            block.SetTexture(PaintMap,tex);
                            block.SetColor(BadgeColor,new Color(.89f,.89f,.85f,.76f));
                        }else{
                            block.SetColor(BadgeColor,Color.clear);
                        }
                        r.SetPropertyBlock(block,i);
                    }
                }
            }
        }
    }
}
