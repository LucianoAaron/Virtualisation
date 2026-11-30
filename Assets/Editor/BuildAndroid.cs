using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build Android (Quest) en ligne de commande ou depuis le menu.
/// Ligne de commande :
///   Unity.exe -batchmode -quit -projectPath "..." -buildTarget Android -executeMethod BuildAndroid.Build -logFile build.log
/// </summary>
public static class BuildAndroid
{
    const string Sortie = "Builds/Android/VirtualChimie.apk";

    [MenuItem("Virtual Chimie/Build Android (Quest)")]
    public static void Build()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[BuildAndroid] Aucune scène active dans les Build Settings.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Sortie,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        };

        BuildReport rapport = BuildPipeline.BuildPlayer(options);
        BuildSummary r = rapport.summary;

        Debug.Log($"[BuildAndroid] Résultat : {r.result} | Taille : {r.totalSize / (1024f * 1024f):F1} Mo | " +
                  $"Durée : {r.totalTime} | Erreurs : {r.totalErrors} | Warnings : {r.totalWarnings} | Sortie : {r.outputPath}");

        foreach (var etape in rapport.steps)
            foreach (var msg in etape.messages)
                if (msg.type == LogType.Error || msg.type == LogType.Exception)
                    Debug.Log($"[BuildAndroid][{etape.name}] {msg.content}");

        if (Application.isBatchMode)
            EditorApplication.Exit(r.result == BuildResult.Succeeded ? 0 : 1);
    }
}
