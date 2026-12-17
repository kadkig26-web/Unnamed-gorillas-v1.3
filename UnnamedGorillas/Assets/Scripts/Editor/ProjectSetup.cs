#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ProjectSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    static ProjectSetup()
    {
        Step("photon symbols", EnsurePhotonSymbols);
        Step("player settings", ConfigurePlayer);
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Unnamed Gorillas/Run Project Setup")]
    public static void Run()
    {
        // Never touch EditorBuildSettings / XR settings while a player build is running.
        if (BuildPipeline.isBuildingPlayer) return;

        Step("scene", EnsureScene);
        Step("player settings", ConfigurePlayer);
        Step("layers", ConfigureLayers);
        Step("shaders", ConfigureShaders);
        Step("xr", ConfigureXR);
        Step("photon symbols", EnsurePhotonSymbols);
        Step("photon", ConfigurePhoton);
        AssetDatabase.SaveAssets();
    }

    static void Step(string name, Action action)
    {
        try { action(); }
        catch (Exception e) { Debug.LogWarning("Project setup step '" + name + "' skipped: " + e.Message); }
    }

    static void EnsureScene()
    {
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "UnnamedGorillas";
        PlayerSettings.productName = "Unnamed Gorillas";
        PlayerSettings.colorSpace = ColorSpace.Linear;

        NamedBuildTarget android = NamedBuildTarget.Android;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetApplicationIdentifier(android, AntiCheat.ExpectedPackage);
        PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });   // no OpenGL (same as the Cloud-proven Gtag project)
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.androidIsGame = true;
        PlayerSettings.gpuSkinning = true;
        PlayerSettings.Android.splitApplicationBinary = false;
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
        PlayerSettings.Android.bundleVersionCode = Mathf.Max(PlayerSettings.Android.bundleVersionCode, 1);

        // Photon creates its settings file with "Development Build" switched on; a debuggable APK is blocked by the anti-cheat.
        EditorUserBuildSettings.development = false;

        // VR-friendly quality: MSAA on, no vsync (the headset compositor controls the frame rate).
        QualitySettings.antiAliasing = 4;
        QualitySettings.vSyncCount = 0;

        PropertyInfo entry = typeof(PlayerSettings.Android).GetProperty("applicationEntry", BindingFlags.Public | BindingFlags.Static);
        if (entry != null) entry.SetValue(null, Enum.Parse(entry.PropertyType, "Activity"));
    }

    static void ConfigureLayers()
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return;
        SerializedObject tagManager = new SerializedObject(assets[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        SetLayer(layers, 8, "PlayerBody");
        SetLayer(layers, 10, "PressTarget");
        tagManager.ApplyModifiedProperties();
    }

    static void SetLayer(SerializedProperty layers, int index, string name)
    {
        SerializedProperty slot = layers.GetArrayElementAtIndex(index);
        if (string.IsNullOrEmpty(slot.stringValue)) slot.stringValue = name;
    }

    static void ConfigureShaders()
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (assets == null || assets.Length == 0) return;
        SerializedObject graphics = new SerializedObject(assets[0]);
        SerializedProperty always = graphics.FindProperty("m_AlwaysIncludedShaders");

        foreach (string shaderName in new[] { "Standard", "Unlit/Color", "Unlit/Texture", "Sprites/Default", "UI/Default" })
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) continue;

            bool exists = false;
            for (int i = 0; i < always.arraySize; i++)
                if (always.GetArrayElementAtIndex(i).objectReferenceValue == shader) { exists = true; break; }

            if (!exists)
            {
                always.arraySize++;
                always.GetArrayElementAtIndex(always.arraySize - 1).objectReferenceValue = shader;
            }
        }
        graphics.ApplyModifiedProperties();
    }

    // ---- XR: Oculus XR Plugin (the setup that already builds on Unity Cloud in the Gtag project) ----
    const string OculusLoader = "Unity.XR.Oculus.OculusLoader";
    const string XRSettingsKey = "com.unity.xr.management.loader_settings";

    static void ConfigureXR()
    {
        XRGeneralSettingsPerBuildTarget perTarget = null;
        EditorBuildSettings.TryGetConfigObject(XRSettingsKey, out perTarget);
        if (perTarget == null)
        {
            Directory.CreateDirectory("Assets/XR");
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRSettingsKey, perTarget, true);
        }

        if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
            perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
        if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
            perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

        XRGeneralSettings general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
        general.InitManagerOnStart = true;
        XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);

        if (!XRPackageMetadataStore.AssignLoader(manager, OculusLoader, BuildTargetGroup.Android))
            Debug.LogError("[ProjectSetup] Could not assign the Oculus loader. Is com.unity.xr.oculus installed?");

        EditorUtility.SetDirty(perTarget);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(manager);

        // Oculus plugin settings (target devices). By reflection, so a different plugin version can never break compilation.
        try { ConfigureOculusSettings(); }
        catch (Exception e) { Debug.LogWarning("[ProjectSetup] Oculus settings left at defaults: " + e.Message); }
    }

    static void ConfigureOculusSettings()
    {
        Type t = Type.GetType("Unity.XR.Oculus.OculusSettings, Unity.XR.Oculus");
        if (t == null) { Debug.LogWarning("[ProjectSetup] OculusSettings type not found."); return; }

        Object settings = null;
        EditorBuildSettings.TryGetConfigObject("Unity.XR.Oculus.Settings", out settings);
        if (settings == null)
        {
            Directory.CreateDirectory("Assets/XR/Settings");
            settings = ScriptableObject.CreateInstance(t);
            AssetDatabase.CreateAsset(settings, "Assets/XR/Settings/OculusSettings.asset");
            EditorBuildSettings.AddConfigObject("Unity.XR.Oculus.Settings", settings, true);
        }

        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (string name in new[] { "TargetQuest", "TargetQuest2", "TargetQuestPro", "TargetQuest3", "TargetQuest3S", "FocusAware" })
            SetBool(settings, t, name, true, F);
        EditorUtility.SetDirty(settings);
    }

    static void SetBool(object o, Type t, string name, bool value, BindingFlags f)
    {
        FieldInfo fi = t.GetField(name, f);
        if (fi != null && fi.FieldType == typeof(bool)) { fi.SetValue(o, value); return; }
        PropertyInfo pi = t.GetProperty(name, f);
        if (pi != null && pi.CanWrite && pi.PropertyType == typeof(bool)) pi.SetValue(o, value, null);
        // not present in this plugin version -> skip
    }

    // The game code is wrapped in #if PHOTON_UNITY_NETWORKING / PHOTON_VOICE_DEFINED. PUN adds its own symbol when the
    // editor opens; this makes sure all of them (and the voice one, which nothing else sets) are always there.
    static void EnsurePhotonSymbols()
    {
        if (!Directory.Exists("Assets/Photon/PhotonUnityNetworking")) return;
        List<string> wanted = new List<string> { "PHOTON_UNITY_NETWORKING", "PUN_2_0_OR_NEWER", "PUN_2_OR_NEWER", "PUN_2_19_OR_NEWER" };
        if (Directory.Exists("Assets/Photon/PhotonVoice")) wanted.Add("PHOTON_VOICE_DEFINED");

        foreach (NamedBuildTarget target in new[] { NamedBuildTarget.Android, NamedBuildTarget.Standalone })
        {
            List<string> symbols = PlayerSettings.GetScriptingDefineSymbols(target)
                .Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            bool changed = false;
            foreach (string symbol in wanted)
                if (!symbols.Contains(symbol)) { symbols.Add(symbol); changed = true; }
            if (changed) PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
        }
    }

    // Creates Resources/PhotonServerSettings.asset with your App IDs (Photon would create it itself, but it also
    // flips "Development Build" on when it does). The game also fills the IDs in at runtime (NetManager.Connect).
    static void ConfigurePhoton()
    {
#if PHOTON_UNITY_NETWORKING
        const string path = "Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset";
        Photon.Pun.ServerSettings settings = AssetDatabase.LoadAssetAtPath<Photon.Pun.ServerSettings>(path);
        if (settings == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            settings = ScriptableObject.CreateInstance<Photon.Pun.ServerSettings>();
            AssetDatabase.CreateAsset(settings, path);
        }
        if (settings.AppSettings == null) settings.AppSettings = new Photon.Realtime.AppSettings();
        settings.AppSettings.AppIdRealtime = GameConfig.PunAppId;
        settings.AppSettings.AppIdVoice = GameConfig.VoiceAppId;
        settings.AppSettings.AppVersion = GameConfig.GameVersion;
        settings.DisableAutoOpenWizard = true;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        EditorUserBuildSettings.development = false;
#endif
    }
}
#endif
