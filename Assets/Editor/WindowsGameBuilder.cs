using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class WindowsGameBuilder
{
    [MenuItem("Tools/Build Windows Game")]
    public static void Build()
    {
        string output = Path.GetFullPath("Builds/UnityF/UnityF.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/PlaygroundScene.unity" },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Windows build failed: " + report.summary.result);
    }
}
