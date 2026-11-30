using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Points d'entrée en ligne de commande (mode batch) pour le laboratoire.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod LaboEnLigneDeCommande.Installer -logFile install.log
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod LaboEnLigneDeCommande.Apercu -logFile apercu.log
/// </summary>
public static class LaboEnLigneDeCommande
{
    const string DossierApercus = "Builds/Apercus";

    /// Ouvre la scène principale, installe le nouveau labo, enregistre la scène et produit des aperçus.
    public static void Installer()
    {
        OuvrirScenePrincipale();
        InstallerNouveauLabo.Installer();
        bool ok = EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log($"[LaboCLI] Scène enregistrée : {ok}");
        Apercus();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    /// Aperçus seuls (scène déjà installée).
    public static void Apercu()
    {
        OuvrirScenePrincipale();
        Apercus();
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void OuvrirScenePrincipale()
    {
        string chemin = EditorBuildSettings.scenes.First(s => s.enabled).path;
        EditorSceneManager.OpenScene(chemin, OpenSceneMode.Single);
        Debug.Log($"[LaboCLI] Scène ouverte : {chemin}");
    }

    /// Rendus depuis la tête du joueur (XR Origin), dans 4 directions.
    static void Apercus()
    {
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        GameObject rig = racines.FirstOrDefault(g => g.name.StartsWith("XR Origin"));
        Vector3 tete = rig != null ? rig.transform.position + Vector3.up * 1.6f : Vector3.up * 1.6f;
        float cap = rig != null ? rig.transform.eulerAngles.y : 0f;
        Debug.Log($"[LaboCLI] Tête du joueur : {tete}  cap {cap:0}°  (rig : {(rig != null ? rig.name : "introuvable")})");

        Directory.CreateDirectory(DossierApercus);
        var go = new GameObject("__ApercuCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 90f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        string[] noms = { "face", "droite", "dos", "gauche" };
        for (int i = 0; i < 4; i++)
        {
            go.transform.SetPositionAndRotation(tete, Quaternion.Euler(10f, cap + 90f * i, 0f));
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(DossierApercus, $"joueur_{noms[i]}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        Debug.Log($"[LaboCLI] Aperçus écrits dans {Path.GetFullPath(DossierApercus)}");
    }
}
