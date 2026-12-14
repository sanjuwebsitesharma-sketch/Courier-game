#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Build;
using UnityEngine;

public static class AndroidBuildMenu
{
    [MenuItem("Tools/Courier Game/Build Android APK")]
    public static void BuildAndroidApk()
    {
        // Ensure the generated game scene exists before building.
        string scenePath = "Assets/CourierGame/Scenes/CourierCity.unity";
        if (!File.Exists(scenePath))
        {
            CourierGameBuilder.Build();
            if (!File.Exists(scenePath))
            {
                Debug.LogError("Scene generation did not complete. Import TMP Essentials if prompted, then run Build Android APK again.");
                return;
            }
        }

        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.productName = "Courier Delivery 3D";
        PlayerSettings.companyName = "Sanju Games";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.sanju.courierdelivery3d");
        PlayerSettings.bundleVersion = "1.1.0";
        PlayerSettings.Android.bundleVersionCode = 2;

        string output = "Build/CourierDelivery3D.apk";
        Directory.CreateDirectory("Build");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
            Debug.Log("APK created: " + Path.GetFullPath(output));
        else
            Debug.LogError("Android build failed: " + report.summary.result + ". Check Console for compiler/build errors.");
    }
}
#endif
