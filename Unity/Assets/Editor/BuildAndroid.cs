using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ChessRogueBuild
{
    private static string PrepareScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        const string scenePath = "Assets/Scenes/Bootstrap.unity";
        var gameObject = new GameObject("Game");
        gameObject.AddComponent<Game>();
        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        return scenePath;
    }

    public static void BuildWindows()
    {
        Directory.CreateDirectory("build/Windows");
        PlayerSettings.productName = "CHESS ROGUE";
        PlayerSettings.companyName = "TPSDx";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.runInBackground = true;

        string scenePath = PrepareScene();
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "build/Windows/CHESS ROGUE.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Windows build failed: " + report.summary.result + " — " + report.summary.totalErrors + " errors");
        Debug.Log("CHESS ROGUE Windows build: " + report.summary.outputPath);
    }

    public static void BuildAndroid()
    {
        Directory.CreateDirectory("build");
        PlayerSettings.productName = "CHESS ROGUE";
        PlayerSettings.applicationIdentifier = "com.tpsdx.chessrogue";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

        string scenePath = PrepareScene();
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "build/ChessRogue.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Android build failed: " + report.summary.result + " — " + report.summary.totalErrors + " errors");
        Debug.Log("CHESS ROGUE APK: " + report.summary.outputPath);
    }
}