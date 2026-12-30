#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using BaseballDynasty;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BaseballDynastyAlphaBuild
{
    private const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("Baseball Dynasty/Release/Check Alpha Settings")]
    public static void CheckSettings()
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            throw new InvalidOperationException("Stop play mode and wait for compilation before validating the release.");
        if (PlayerSettings.bundleVersion != GameVersion.Number ||
            PlayerSettings.Android.bundleVersionCode != GameVersion.AndroidCode)
            throw new InvalidOperationException("PlayerSettings release version does not match GameVersion.");
        var scenes = EditorBuildSettings.scenes.Where(x => x.enabled).ToArray();
        if (scenes.Length == 0 || scenes[0].path != MainScene ||
            scenes.Any(s => AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) == null))
            throw new InvalidOperationException("Enable Main.unity as the first build scene and repair any missing scene assets.");
        if (PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown ||
            !PlayerSettings.allowedAutorotateToLandscapeLeft || !PlayerSettings.allowedAutorotateToLandscapeRight)
            throw new InvalidOperationException("Alpha is a landscape UI. Enable both landscape rotations only.");
        if (!File.Exists("Assets/link.xml"))
            throw new InvalidOperationException("Missing reflection-preservation link.xml required by the save graph.");
        BaseballDynastyAlphaSmokeTest.Run();
        if (Application.unityVersion != "6000.3.5f2")
            Debug.LogWarning("This project targets Unity 6000.3.5f2; current editor is " + Application.unityVersion);
        Debug.Log("Baseball Dynasty " + GameVersion.Display + " settings verified. Run Release Gate and device checks before distributing.");
    }

    [MenuItem("Baseball Dynasty/Release/Run Release Gate")]
    public static void RunReleaseGate()
    {
        CheckSettings();
        BaseballDynastyIntegrationSuite.RunForRelease();
        Debug.Log("Alpha automated release gate passed. Complete the manual device checklist before distribution.");
    }

    [MenuItem("Baseball Dynasty/Release/Build Windows Alpha")]
    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, "windows", "BaseballDynasty.exe");

    [MenuItem("Baseball Dynasty/Release/Build Android Alpha APK")]
    public static void BuildAndroid() => Build(BuildTarget.Android, BuildTargetGroup.Android, "android", "BaseballDynasty.apk");

    [MenuItem("Baseball Dynasty/Release/Build Windows DEV")]
    public static void BuildWindowsDev() => Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, "windows", "BaseballDynasty.exe", true);

    [MenuItem("Baseball Dynasty/Release/Build Android DEV APK")]
    public static void BuildAndroidDev() => Build(BuildTarget.Android, BuildTargetGroup.Android, "android", "BaseballDynasty.apk", true);

    private static void Build(BuildTarget target, BuildTargetGroup group, string folder, string filename, bool development = false)
    {
        CheckSettings();
        if (!BuildPipeline.IsBuildTargetSupported(group, target))
            throw new InvalidOperationException("Install the Unity Hub build support module for " + target + ".");
        if (EditorUserBuildSettings.activeBuildTarget != target)
            throw new InvalidOperationException("Switch the active platform to " + target + " in Build Profiles and wait for script reimport before building.");

        string dir = Path.Combine("Builds", (development ? "DEV-" : "Alpha-") + GameVersion.Number, folder + "-" +
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        string output = Path.Combine(dir, filename);
        bool oldBundle = EditorUserBuildSettings.buildAppBundle;
        try
        {
            if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = false; // installable APK
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),
                locationPathName = output,
                target = target,
                options = development ? BuildOptions.Development : BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException((development ? "DEV" : "Alpha") + " build did not succeed: " + report.summary.result +
                    " (" + report.summary.totalErrors + " errors). Inspect the Unity Console.");
            File.Copy("Assets/Resources/BaseballDynastyUI-LICENSE.txt", Path.Combine(dir, "FONT-LICENSE.txt"), true);
            Debug.Log((development ? "DEV" : "Alpha") + " build completed: " + Path.GetFullPath(output) +
                ". Manual play/device validation remains required.");
        }
        finally
        {
            if (target == BuildTarget.Android) EditorUserBuildSettings.buildAppBundle = oldBundle;
        }
    }
}
#endif
