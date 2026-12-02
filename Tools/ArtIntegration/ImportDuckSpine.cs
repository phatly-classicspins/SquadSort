using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Spine.Unity;

// Executed through Unity-MCP. Authors Unity assets using Editor APIs only.
public static class ImportDuckSpine
{
    const string Folder="Assets/SqadSort/Content/Art/DuckSpine2D";
    public static string Main()
    {
        if(EditorApplication.isPlaying)throw new Exception("Requires Edit Mode");
        Directory.CreateDirectory(Folder);
        File.Copy("docs/art/duck-spine-prototype-20261130/duck.png",Folder+"/duck.png",true);
        File.Copy("docs/art/duck-spine-prototype-20261130/duck.json",Folder+"/duck.json",true);
        File.Copy("docs/art/duck-spine-prototype-20261130/duck.atlas",Folder+"/duck.atlas.txt",true);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(Folder+"/duck.png");
        importer.textureType=TextureImporterType.Default;importer.alphaIsTransparency=true;
        importer.mipmapEnabled=false;importer.npotScale=TextureImporterNPOTScale.None;
        importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;importer.SaveAndReimport();
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/duck.png");
        string materialPath=Folder+"/duck_Material.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null){material=new Material(Shader.Find("Spine/Skeleton"));AssetDatabase.CreateAsset(material,materialPath);}
        material.mainTexture=texture;material.SetFloat("_StraightAlphaInput",1);material.EnableKeyword("_STRAIGHT_ALPHA_INPUT");EditorUtility.SetDirty(material);
        string atlasPath=Folder+"/duck_Atlas.asset";
        var atlas=AssetDatabase.LoadAssetAtPath<SpineAtlasAsset>(atlasPath);
        var atlasText=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/duck.atlas.txt");
        if(atlas==null){atlas=SpineAtlasAsset.CreateRuntimeInstance(atlasText,new[]{material},true);AssetDatabase.CreateAsset(atlas,atlasPath);}
        atlas.atlasFile=atlasText;atlas.materials=new[]{material};atlas.Clear();EditorUtility.SetDirty(atlas);
        string dataPath=Folder+"/duck_SkeletonData.asset";
        var data=AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(dataPath);
        var json=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/duck.json");
        if(data==null){data=SkeletonDataAsset.CreateRuntimeInstance(json,atlas,true,1f);AssetDatabase.CreateAsset(data,dataPath);}
        data.skeletonJSON=json;data.atlasAssets=new AtlasAssetBase[]{atlas};data.scale=1f;data.Clear();
        var skeleton=data.GetSkeletonData(false);if(skeleton==null)throw new Exception("Spine skeleton failed to load");
        foreach(string clip in new[]{"idle","blink","walk","celebrate"})if(skeleton.FindAnimation(clip)==null)throw new Exception("Missing animation: "+clip);
        EditorUtility.SetDirty(data);
        string boardPath="Assets/SqadSort/Views/Board/Prefabs/Board.prefab";
        var board=PrefabUtility.LoadPrefabContents(boardPath);
        try
        {
            var so=new SerializedObject(board.GetComponent<Game.Views.BoardView>());
            so.FindProperty("_duckSpine").objectReferenceValue=data;
            so.FindProperty("_duckSpineColorId").intValue=6;
            so.FindProperty("_duckSpineScale").floatValue=.42f;
            so.FindProperty("_duckSpineDepth").floatValue=16f;
            so.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(board,boardPath);
        }
        finally{PrefabUtility.UnloadPrefabContents(board);}
        AssetDatabase.SaveAssets();
        return "Imported Spine duck: "+skeleton.Bones.Count+" bones, "+skeleton.Animations.Count+" animations; Board color 6 uses 2D duck, scale .42, data scale 1";
    }
}
