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
    // Identité de l'application, appliquée à chaque build (ProjectSettings.asset n'est pas commité)
    public const string Nom = "Atomia";
    public const string Identifiant = "com.virtualchimie.labo";
    public const string Version = "1.0.0";
    public const int CodeVersion = 1;            // à augmenter à chaque version distribuée
    public const string Icone = "Assets/Icone/Atomia.png";
    const string Sortie = "Builds/Android/Atomia.apk";

    /// <summary>Nom affiché dans la bibliothèque du casque, identifiant Android (dossier Android/data/…), version et icône.</summary>
    public static void AppliquerIdentite()
    {
        PlayerSettings.productName = Nom;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, Identifiant);
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.Android.bundleVersionCode = CodeVersion;
        PlayerSettings.Android.forceInternetPermission = false;
        PlayerSettings.bakeCollisionMeshes = true;   // collisions convexes des objets attrapables calculées au build
        var icone = AssetDatabase.LoadAssetAtPath<Texture2D>(Icone);
        if (icone != null) PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icone });
        else Debug.LogWarning("[BuildAndroid] Icône introuvable : " + Icone);
        AssetDatabase.SaveAssets();
    }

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

        AppliquerIdentite();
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
