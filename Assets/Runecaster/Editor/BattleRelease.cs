using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BattleRelease
{
    public const string Scene = "Assets/Scenes/BattleScene.unity";
    [MenuItem("Tools/Runecaster/Build Windows Game")]
    public static void Build()
    {
        var path = Path.GetFullPath("Builds/Windows/Runecaster.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[]{Scene}, target=BuildTarget.StandaloneWindows64,
            locationPathName=path, options=BuildOptions.None
        });
        if(report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Windows build: {report.summary.result}, errors {report.summary.totalErrors}");
        Debug.Log("RUNE_BUILD_OK "+report.summary.totalSize+" "+path);
    }
}