using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Everything that would be clicked in the editor, done by code so that it can be repeated.</summary>
public static class ProjectSetup
{
    private const string Settings = "Assets/Settings", ScenePath = "Assets/Scenes/Main.unity";

    /// <summary>-executeMethod ProjectSetup.Run: picture pipeline, player settings and the one scene.</summary>
    public static void Run()
    {
        foreach (string d in new[] { Settings, "Assets/Scenes" }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Settings + "/Renderer.asset");
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UniversalRendererData>();
            data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            AssetDatabase.CreateAsset(data, Settings + "/Renderer.asset");
            var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); ao.name = "Contact shade";
            AssetDatabase.AddObjectToAsset(ao, data); data.rendererFeatures.Add(ao);
            var so = new SerializedObject(ao); var set = so.FindProperty("m_Settings");
            void F(string n, float v) { var p = set?.FindPropertyRelative(n); if (p != null) p.floatValue = v; else Debug.LogWarning("Contact shade has no " + n); }
            F("Intensity", 2.2f); F("Radius", 0.28f); F("DirectLightingStrength", 0.35f); F("Falloff", 60f); so.ApplyModifiedPropertiesWithoutUndo();
        }
        data.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(data);

        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Settings + "/Pipeline.asset");
        if (urp == null) { urp = UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(urp, Settings + "/Pipeline.asset"); }
        urp.supportsHDR = true; urp.msaaSampleCount = 4; urp.supportsCameraDepthTexture = true; urp.shadowDistance = 40; urp.colorGradingMode = ColorGradingMode.HighDynamicRange;
        var u = new SerializedObject(urp);
        void Set(string n, object v)
        {
            var p = u.FindProperty(n); if (p == null) { Debug.LogWarning("Pipeline has no " + n); return; }
            if (v is bool b) p.boolValue = b; else if (v is int i) p.intValue = i; else p.floatValue = (float)v;
        }
        // a second, plain renderer without corner shadows: for felts, screens, the mirror of the floor and the room pictures (Stage.Plain)
        var plain = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Settings + "/Plain.asset");
        if (plain == null) { plain = ScriptableObject.CreateInstance<UniversalRendererData>(); plain.postProcessData = data.postProcessData; AssetDatabase.CreateAsset(plain, Settings + "/Plain.asset"); }
        plain.renderingMode = RenderingMode.ForwardPlus; EditorUtility.SetDirty(plain); var list = u.FindProperty("m_RendererDataList"); list.arraySize = 2; list.GetArrayElementAtIndex(0).objectReferenceValue = data; list.GetArrayElementAtIndex(1).objectReferenceValue = plain;
        Set("m_MainLightShadowsSupported", false); Set("m_AdditionalLightsRenderingMode", 1); Set("m_AdditionalLightShadowsSupported", true); Set("m_AdditionalLightsShadowmapResolution", 4096);
        Set("m_AdditionalLightsShadowResolutionTierHigh", 2048); Set("m_AdditionalLightsShadowResolutionTierMedium", 1024); Set("m_AdditionalLightsShadowResolutionTierLow", 512);
        Set("m_SoftShadowsSupported", true); Set("m_SupportsLightLayers", true); Set("m_ReflectionProbeBoxProjection", true); Set("m_ReflectionProbeBlending", true); Set("m_ReflectionProbeAtlas", true);
        u.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(urp);
        GraphicsSettings.defaultRenderPipeline = urp;
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = null; QualitySettings.vSyncCount = 1; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; }

        PlayerSettings.companyName = "Lucky Break"; PlayerSettings.productName = "Lucky Break Casino 3D"; PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.runInBackground = true; PlayerSettings.resizableWindow = true;
        PlayerSettings.SplashScreen.showUnityLogo = true; PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard); PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Disabled);
        PlayerSettings.usePlayerLog = true; var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/icon.png"); if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var type = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Lbc.GameRoot")).FirstOrDefault(t => t != null);
        var root = new GameObject("Game"); if (type != null) root.AddComponent(type); else Debug.LogWarning("SETUP Lbc.GameRoot not there yet");
        RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = false;
        EditorSceneManager.SaveScene(scene, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("SETUP done, pipeline " + (GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "none"));
    }

    /// <summary>-executeMethod ProjectSetup.Build -out folder: the finished Windows game; with -buildTarget Linux64 the one for Linux.</summary>
    public static void Build()
    {
        string[] args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-out");
        string dir = k >= 0 ? args[k + 1] : Path.GetFullPath("../play"); Directory.CreateDirectory(dir);
        bool linux = EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneLinux64;
        if (linux) { PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore }); } // by itself Unity would take OpenGL first
        else if (System.Array.IndexOf(args, "-asLinux") >= 0) { PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore }); } // a Windows test build that draws the way Linux does
        else { PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 }); } // DirectX 12 of this Unity made the graphics card fail now and then, 11 never did: docs\playtest-2.md
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = Path.Combine(dir, linux ? "LuckyBreakCasino3D.x86_64" : "LuckyBreakCasino3D.exe"), target = linux ? BuildTarget.StandaloneLinux64 : BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        Debug.Log($"BUILD {report.summary.result}: {report.summary.totalSize / 1048576} MB, {report.summary.totalTime.TotalSeconds:0} s, {report.summary.totalErrors} errors, to {dir}");
        if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors > 0) EditorApplication.Exit(3); // a shader error still counts as "succeeded" for Unity
    }
}
