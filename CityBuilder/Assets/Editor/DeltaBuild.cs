using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

public static class DeltaBuild
{
    const string ScenePath = "Assets/Scenes/Delta.unity";
    [MenuItem("Flutwerk/Projekt vorbereiten")]
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Assets/Settings");
        Directory.CreateDirectory("Assets/Game/Resources");
        AssetDatabase.Refresh();
        var rp=AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>("Assets/Settings/DeltaHD.asset");
        if (!rp)
        {
            rp=ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
            AssetDatabase.CreateAsset(rp,"Assets/Settings/DeltaHD.asset");
        }
        var settings=rp.currentPlatformRenderPipelineSettings;
        settings.supportWater=true;
        settings.supportWaterExclusion=true;
        settings.supportSSR=true;
        settings.supportSSAO=true;
        settings.supportVolumetrics=true;
        settings.supportVolumetricClouds=true;
        settings.supportRayTracing=false;
        // Kleinere Innenauflösung bei hoher Last, STP rechnet sie zeitlich stabil auf die volle Auflösung hoch.
        var scaling=settings.dynamicResolutionSettings;
        scaling.enabled=true;scaling.minPercentage=50;scaling.maxPercentage=100;scaling.useMipBias=true;
        scaling.dynResType=DynamicResolutionType.Hardware;
        scaling.advancedUpscalerNames=new System.Collections.Generic.List<string>{AdvancedUpscalers.STP.ToString()};
        scaling.lowResVolumetricCloudsMinimumThreshold=0;
        settings.dynamicResolutionSettings=scaling;
        PlayerSettings.enableFrameTimingStats=true; // Grundlage der automatischen Auflösung
        rp.currentPlatformRenderPipelineSettings=settings;
        GraphicsSettings.defaultRenderPipeline=rp;
        QualitySettings.renderPipeline=rp;
        EditorUtility.SetDirty(rp);
        PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D12,GraphicsDeviceType.Direct3D11});
        PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow=true;
        PlayerSettings.runInBackground=false;
        PlayerSettings.bundleVersion="0.4.0";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"de.flutwerk.delta");
        if (!File.Exists(ScenePath)) {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        foreach(var shader in new[]{"Lit","Unlit"}){
            string path="Assets/Game/Resources/"+shader+".mat";
            if(!File.Exists(path)){
                var mat=new Material(Shader.Find("HDRP/"+shader)){enableInstancing=true};
                AssetDatabase.CreateAsset(mat,path);
            }
        }
        const string architecture="Assets/Game/Resources/Architecture.mat";
        var skin=AssetDatabase.LoadAssetAtPath<Material>(architecture);
        if(!skin){
            skin=new Material(Shader.Find("HDRP/Lit")){enableInstancing=true};
            AssetDatabase.CreateAsset(skin,architecture);
        }
        // Erst als HDRP/Lit prüfen lassen, damit Schablonen- und Spiegelwerte stimmen, dann den eigenen Shader einsetzen.
        var city=Shader.Find("Flutwerk/Architecture");
        if(!city||ShaderUtil.ShaderHasError(city))throw new InvalidOperationException("Stadt-Shader fehlerhaft");
        skin.shader=Shader.Find("HDRP/Lit");
        foreach(var map in new[]{"_BaseColorMap","_EmissiveColorMap","_MaskMap"})skin.SetTexture(map,null);
        skin.SetColor("_BaseColor",Color.white);skin.SetColor("_EmissiveColor",Color.black);
        skin.SetFloat("_DoubleSidedEnable",1);skin.SetFloat("_ReceivesSSR",1);
        HDMaterial.ValidateMaterial(skin);
        skin.shader=city;skin.enableInstancing=true;
        EditorUtility.SetDirty(skin);
        const string exclusion="Assets/Game/Resources/FloodExclusion.mat";
        if(!File.Exists(exclusion)){
            var mask=AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/Material/MaterialWaterExclusion.mat");
            if(!mask)throw new InvalidOperationException("HDRP-Material für den Hochwasserschutz fehlt");
            AssetDatabase.CreateAsset(new Material(mask),exclusion);
        }
        const string effects="Assets/Game/Resources/Effects.mat";
        var effectShader=Shader.Find("Flutwerk/Effects");
        if(!effectShader||ShaderUtil.ShaderHasError(effectShader))throw new InvalidOperationException("Effekt-Shader fehlerhaft");
        if(!File.Exists(effects))AssetDatabase.CreateAsset(new Material(effectShader){enableInstancing=true},effects);
        const string uiPath="Assets/Game/Resources/DeltaPanel.asset";
        if (!File.Exists(uiPath)){
            var panel=ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
            panel.themeStyleSheet=AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>("Assets/Game/Resources/DeltaTheme.tss");
            AssetDatabase.CreateAsset(panel,uiPath);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("FLUTWERK_SETUP_OK "+rp.name);
    }

    [MenuItem("Flutwerk/Windows x64 Release")]
    public static void Release()=>Build(true);
    [MenuItem("Flutwerk/Windows x64 Preview")]
    public static void Preview()=>Build(false);
    // Zwei getrennte Programme: Apple-Chip und Intel. Von Windows aus geht nur Mono, kein IL2CPP.
    [MenuItem("Flutwerk/macOS Release")]
    public static void Mac()
    {
        Setup();
        // Die Klasse gibt es nur mit installiertem Mac-Modul, deshalb über Reflexion.
        var type=System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.Select(AppDomain.CurrentDomain.GetAssemblies(),a=>a.GetType("UnityEditor.OSXStandalone.UserBuildSettings")),t=>t!=null);
        var chip=type?.GetProperty("architecture");
        if(chip==null)throw new BuildFailedException("Mac Build Support (Mono) fehlt");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
        foreach(var (name,folder) in new[]{("ARM64","Mac-AppleChip"),("x64","Mac-Intel")}){
            chip.SetValue(null,Enum.Parse(chip.PropertyType,name,true));
            var path="Builds/"+folder+"/Flutwerk.app";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{ScenePath},locationPathName=path,target=BuildTarget.StandaloneOSX,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Fehler beim Mac-Build "+name+": "+report.summary.totalErrors);
            Debug.Log("FLUTWERK_BUILD_OK "+name+" "+report.summary.totalSize);
        }
    }
    static void Build(bool release)
    {
        Setup();
        bool native=release&&Directory.Exists(Path.Combine(EditorApplication.applicationContentsPath,
            "PlaybackEngines","WindowsStandaloneSupport","Variations","win64_player_nondevelopment_il2cpp"));
        if(release&&!native)Debug.Log("Windows IL2CPP module absent. Building standalone Mono release without QA features.");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,native?ScriptingImplementation.IL2CPP:ScriptingImplementation.Mono2x);
        var path="Builds/"+(release?"Windows":"Preview")+"/Flutwerk.exe";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{ScenePath},locationPathName=path,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None,
            extraScriptingDefines=release?System.Array.Empty<string>():new[]{"FLUTWERK_PREVIEW"}
        });
        if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Fehler beim Windows-Build: "+report.summary.totalErrors);
        Debug.Log("FLUTWERK_BUILD_OK "+report.summary.totalSize);
    }
}
