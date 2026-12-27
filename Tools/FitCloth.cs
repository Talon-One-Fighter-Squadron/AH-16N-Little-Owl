using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Rendering;
using System.Collections.Generic;
public sealed class CheckCloth : IPreprocessShaders {
    public int callbackOrder=>int.MaxValue;
    internal static readonly HashSet<string> instanced=new HashSet<string>();
    public void OnProcessShader(Shader shader,ShaderSnippetData pass,IList<ShaderCompilerData> variants){
        if(shader.name!="LittleOwl/Formation"||pass.shaderType!=ShaderType.Vertex)return;
        if(variants.Any(v=>v.shaderKeywordSet.GetShaderKeywords().Any(k=>k.name=="INSTANCING_ON"))){
            instanced.Add(pass.passName);
            Debug.Log("OWL_INSTANCED "+pass.passName);
        }
    }
}
public static class FitCloth {
    public static void Package(){
        const string source="Assets/Formation.shader";
        AssetDatabase.ImportAsset(source,ImportAssetOptions.ForceSynchronousImport);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(source);
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new System.Exception("Check formation shader");
        var m=new Material(shader){enableInstancing=true};
        const string path="Assets/Formation.mat";
        AssetDatabase.CreateAsset(m,path);AssetDatabase.SaveAssets();
        var def=new AssetBundleBuild{assetBundleName="owlformation.bundle",assetNames=new[]{source,path}};
        Directory.CreateDirectory("Packed");
        var manifest=BuildPipeline.BuildAssetBundles("Packed",new[]{def},
            BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.StrictMode|BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        if(!manifest||ShaderUtil.ShaderHasError(shader)||manifest.GetAllAssetBundles().Length!=1)
            throw new System.Exception("Rendering asset failed");
        foreach(var pass in new[]{"Forward","ShadowCaster","DepthNormals","DepthOnly"})
            if(!CheckCloth.instanced.Contains(pass))throw new System.Exception("Lost instancing variant in "+pass);
        Debug.Log("OWL_FORMATION_READY "+shader.name);
    }
}
