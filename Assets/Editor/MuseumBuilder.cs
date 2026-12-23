using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class MuseumBuilder
{
    [MenuItem("Museum/Собрать Windows 64-bit (.exe)")]
    public static void BuildWin64()
    {
        string outPath = GetArg("-buildOutput");
        if (string.IsNullOrEmpty(outPath))
            outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "Virtual_Museum.exe"));

        string outDir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(outDir))
            Directory.CreateDirectory(outDir);

        string[] scenes = { "Assets/Scenes/HallScene.unity" };

        BuildPlayerOptions opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        Debug.Log("[MuseumBuilder] Starting Windows64 build -> " + outPath);
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[MuseumBuilder] BUILD SUCCEEDED: {outPath} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:0.1}s)");
        }
        else
        {
            Debug.LogError($"[MuseumBuilder] BUILD FAILED: {summary.result} ({summary.totalErrors} errors)");
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
        }
    }

    static string GetArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
