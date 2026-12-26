using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the APK. Batch mode: -buildTarget Android -executeMethod AndroidBuild.Run
/// Add -sdk, -ndk and -jdk with a folder when the tools are not inside the Unity installation.
/// </summary>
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

    static void UseTools()
    {
#if UNITY_ANDROID
        var args = System.Environment.GetCommandLineArgs();
        string Folder(string name)
        {
            int at = System.Array.IndexOf(args, name);
            return at < 0 ? null : args[at + 1];
        }
        if (Folder("-sdk") is string sdk) UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = sdk;
        if (Folder("-ndk") is string ndk) UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = ndk;
        if (Folder("-jdk") is string jdk) UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = jdk;
#endif
    }

    [MenuItem("Midnight Booth/Build the Android APK")]
    public static void Run()
    {
        UseTools();
        ProjectSetup.SetupPlayer();
        // CreatePrimitive needs CapsuleCollider, which no script names, so stripping removed it.
        PlayerSettings.stripEngineCode = false;
        ArtStudio.CheckLayers();
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, "com.midnightbooth.mascotarchive");
        // 64-bit phones reject 32-bit apps, and ARM64 needs IL2CPP.
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.bundleVersionCode = 8;
        // "Highest installed" would also take an unfinished beta SDK.
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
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
        Debug.Log("AndroidBuild " + report.summary.result + ", errors " + report.summary.totalErrors + ", " + report.summary.totalSize / 1048576 + " MB");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
