using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Builds the APK. Batch mode: -buildTarget Android -executeMethod AndroidBuild.Run</summary>
public static class AndroidBuild
{
    static void SetAdaptiveIcon()
    {
#if UNITY_ANDROID
        var back = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/background.png");
        var front = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon/foreground_padded.png");
        var kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive;
        var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
        foreach (var icon in icons) icon.SetTextures(back, front);
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
#endif
    }

    [MenuItem("Midnight Booth/Build the Android APK")]
    public static void Run()
    {
        ProjectSetup.SetupPlayer();
        // CreatePrimitive needs CapsuleCollider, which no script names, so stripping removed it.
        PlayerSettings.stripEngineCode = false;
        ArtStudio.CheckLayers();
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, "com.tamanmaskot.loket0000");
        // 64-bit phones reject 32-bit apps, and ARM64 needs IL2CPP.
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.bundleVersionCode = 7;
        PlayerSettings.Android.renderOutsideSafeArea = false;
        // GameActivity loses touch input while the cursor is locked (Unity bug UUM-90583).
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        SetAdaptiveIcon();
        EditorUserBuildSettings.buildAppBundle = false;
        AssetDatabase.SaveAssets();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity", MapSetup.ScenePath },
            locationPathName = "Build/Android/Midnight-Booth-Android.apk",
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android
        });
        Debug.Log("AndroidBuild " + report.summary.result + ", errors " + report.summary.totalErrors);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
