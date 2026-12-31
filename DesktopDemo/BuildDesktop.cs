using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using FirstResponse.Workshop;

public static class BuildDesktop
{
    public static void Export()
    {
        if (!Application.dataPath.EndsWith("/Builds/DesktopProject/Assets")) throw new Exception("Use the desktop copy");
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/WorkshopIncident.unity");
        var player=new GameObject("Desktop").AddComponent<DesktopPlayer>();
        var cam=player.gameObject.AddComponent<Camera>();
        cam.CopyFrom(Camera.main);
        cam.stereoTargetEye=StereoTargetEyeMask.None;
        cam.fieldOfView=62; cam.nearClipPlane=.025f; cam.farClipPlane=40;
        player.gameObject.tag="MainCamera";
        player.gameObject.AddComponent<AudioListener>();
        foreach(var go in scene.GetRootGameObjects())
            if(go.name.StartsWith("XR ")) UnityEngine.Object.DestroyImmediate(go);
        var panel=UnityEngine.Object.FindAnyObjectByType<WorkshopPanel>();
        panel.eyes=cam.transform;
        panel.panel.gameObject.SetActive(false);
        foreach(var canvas in UnityEngine.Object.FindObjectsByType<Canvas>())canvas.worldCamera=cam;
        foreach(var grab in UnityEngine.Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(FindObjectsInactive.Include))grab.enabled=false;
        const string level="Assets/Scenes/StationDesktop.unity";
        EditorSceneManager.SaveScene(scene,level);
        const string path="Assets/Settings/Build Profiles/Station Web.asset";
        var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
        if(!profile)profile=BuildProfile.CreateBuildProfile(BuildProfile.GetInstalledPlatformModules().First(p=>p.displayName=="Web").platformGuid,"Station Web",null);
        profile.overrideGlobalScenes=true;
        profile.scenes=new[]{new EditorBuildSettingsScene(level,true)};
        EditorUtility.SetDirty(profile);
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.debugSymbolMode=WebGLDebugSymbolMode.Off;
        PlayerSettings.productName="First Response | Station 17";
        QualitySettings.SetQualityLevel(0);
        var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        pipeline.renderScale=1;pipeline.msaaSampleCount=2;pipeline.shadowDistance=12;
        EditorUtility.SetDirty(pipeline);
        AssetDatabase.SaveAssets();
        var report=BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions {buildProfile=profile,locationPathName="../Web",options=BuildOptions.None});
        if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new Exception(report.summary.result.ToString());
    }
}
