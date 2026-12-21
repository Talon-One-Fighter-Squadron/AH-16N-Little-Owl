using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using System.Linq;
using System.IO;
using Obj=UnityEngine.Object;
public static partial class LB {
    static Sprite Planform(string piece){
        var source=files+"/Model/Maps/Status/"+piece+".png";var target=folder+"Display/"+piece+".png";
        if(!File.Exists(target)||File.GetLastWriteTimeUtc(source)>File.GetLastWriteTimeUtc(target)){
            File.Copy(source,target,true);AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
        }
        var cfg=(TextureImporter)AssetImporter.GetAtPath(target);
        cfg.textureType=TextureImporterType.Sprite;cfg.spriteImportMode=SpriteImportMode.Single;
        cfg.spritePixelsPerUnit=100;cfg.mipmapEnabled=true;cfg.wrapMode=TextureWrapMode.Clamp;
        cfg.alphaIsTransparency=true;cfg.textureCompression=TextureImporterCompression.Uncompressed;
        var settings=new TextureImporterSettings();
        cfg.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;cfg.SetTextureSettings(settings);
        if(AssetDatabase.WriteImportSettingsIfDirty(target))AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(target);
        Assert(sprite,"No planform "+piece);
        return sprite;
    }
    static void Schematic(){
        var view=new GameObject("AH16N status",typeof(RectTransform));view.layer=5;
        var r=(RectTransform)view.transform;
        r.pivot=new Vector2(1f,0f);r.sizeDelta=new Vector2(118,236);r.localScale=Vector3.one;
        Image Layer(string name,string label,Color color){
            var obj=new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            obj.layer=5;
            var p=(RectTransform)obj.transform;p.SetParent(r,false);
            p.anchorMin=Vector2.zero;p.anchorMax=Vector2.one;p.offsetMin=p.offsetMax=Vector2.zero;
            var image=obj.GetComponent<Image>();image.sprite=Planform(name);image.raycastTarget=false;image.color=color;
            return image;
        }
        var screen=view.AddComponent<StatusDisplay>();screen.enabled=true;
        var paper=Layer("Airframe","Aircraft",Color.white);
        using(var s=new Edit(screen)){
            s.Vals("aircraftBackground",paper);s.N("failureIndicators",0);
            s.N("statusDisplays",zones.Count);
            int i=0;
            foreach(var entry in zones){
                var im=Layer(entry.Key,entry.Value.gameObject.name,new Color(1,1,.03f,0));
                s.Vals($"statusDisplays[{i}].partImage",im,$"statusDisplays[{i}].redStatusThreshold",30);i++;
            }
        }
        cfg.StatusDisplay=SaveModel(view,"Display","AH16N_Status");
        Obj.DestroyImmediate(view);
    }
}
