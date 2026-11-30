using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Remplace l'ancien bâtiment (Mon_labo) par le laboratoire exporté depuis Blender.
/// L'ancien labo est seulement désactivé : "Revenir à l'ancien laboratoire" annule tout.
/// </summary>
public static class InstallerNouveauLabo
{
    const string CheminFbx = NouveauLaboImport.Dossier + "/NouveauLabo.fbx";
    const string NomAncien = "Mon_labo";
    const string NomNouveau = "NouveauLabo";
    const float TailleMinCollider = 1.5f;   // m : seuls les grands éléments (murs, sol, meubles) reçoivent un MeshCollider

    [MenuItem("Virtual Chimie/Installer le nouveau laboratoire")]
    internal static void Installer()
    {
        if (TrouverRacine(NomNouveau) != null)
        {
            EditorUtility.DisplayDialog("Nouveau laboratoire", "Le nouveau laboratoire est déjà installé dans la scène.", "OK");
            return;
        }

        // Applique les réglages d'import (textures Quest) aux assets déjà importés
        AssetDatabase.ImportAsset(NouveauLaboImport.Dossier, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(CheminFbx);
        if (modele == null)
        {
            EditorUtility.DisplayDialog("Nouveau laboratoire", $"Modèle introuvable : {CheminFbx}", "OK");
            return;
        }

        GameObject ancien = TrouverRacine(NomAncien);
        var labo = (GameObject)PrefabUtility.InstantiatePrefab(modele);
        labo.name = NomNouveau;
        Undo.RegisterCreatedObjectUndo(labo, "Installer le nouveau laboratoire");

        // Placement : l'origine Blender est au niveau du sol ; on la pose sur le sol de l'ancien labo
        // et on centre le nouveau bâtiment sur l'ancien.
        Bounds boitesNouveau = Englober(labo);
        if (ancien != null)
        {
            Bounds boitesAncien = Englober(ancien);
            Transform sol = ancien.transform.Find("Plane");
            float hauteurSol = sol != null && sol.TryGetComponent(out Renderer r) ? r.bounds.max.y : boitesAncien.min.y;

            Vector3 decalage = new Vector3(
                boitesAncien.center.x - boitesNouveau.center.x,
                hauteurSol - labo.transform.position.y,
                boitesAncien.center.z - boitesNouveau.center.z);
            labo.transform.position += decalage;
            boitesNouveau.center += decalage;

            Debug.Log($"[NouveauLabo] Ancien labo : {Format(boitesAncien.size)}  →  nouveau : {Format(boitesNouveau.size)}");

            Undo.RecordObject(ancien, "Installer le nouveau laboratoire");
            ancien.SetActive(false);
        }
        else
        {
            Debug.LogWarning($"[NouveauLabo] '{NomAncien}' introuvable : le nouveau labo est placé à l'origine.");
        }

        int nbColliders = AjouterColliders(labo);
        AjouterSolDeSecurite(labo, boitesNouveau);
        MarquerStatique(labo);
        VerifierElementsDansLaSalle(boitesNouveau);

        EditorSceneManager.MarkSceneDirty(labo.scene);
        Selection.activeGameObject = labo;
        Debug.Log($"[NouveauLabo] Installé : {nbColliders} MeshColliders ajoutés. Pensez à enregistrer la scène (Ctrl+S).");
    }

    [MenuItem("Virtual Chimie/Revenir à l'ancien laboratoire")]
    static void Revenir()
    {
        GameObject nouveau = TrouverRacine(NomNouveau);
        GameObject ancien = TrouverRacine(NomAncien);
        if (nouveau != null) Undo.DestroyObjectImmediate(nouveau);
        if (ancien != null)
        {
            Undo.RecordObject(ancien, "Revenir à l'ancien laboratoire");
            ancien.SetActive(true);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // Recherche aussi parmi les objets désactivés (GameObject.Find les ignore)
    static GameObject TrouverRacine(string nom) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == nom);

    static Bounds Englober(GameObject racine)
    {
        Renderer[] rendus = racine.GetComponentsInChildren<Renderer>(true);
        if (rendus.Length == 0) return new Bounds(racine.transform.position, Vector3.zero);
        Bounds b = rendus[0].bounds;
        foreach (Renderer r in rendus) b.Encapsulate(r.bounds);
        return b;
    }

    // Murs, sol, plafond et gros meubles : nécessaires au CharacterController du XR Origin
    // et pour que les atomes lâchés ne traversent pas le décor.
    static int AjouterColliders(GameObject labo)
    {
        int n = 0;
        foreach (MeshFilter mf in labo.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || !mf.TryGetComponent(out Renderer r)) continue;
            Vector3 taille = r.bounds.size;
            if (Mathf.Max(taille.x, taille.y, taille.z) < TailleMinCollider) continue;
            if (mf.GetComponent<Collider>() != null) continue;
            Undo.AddComponent<MeshCollider>(mf.gameObject).sharedMesh = mf.sharedMesh;
            n++;
        }
        return n;
    }

    // Sol invisible : le joueur ne peut pas tomber même si le mesh du sol a des trous
    static void AjouterSolDeSecurite(GameObject labo, Bounds boites)
    {
        var sol = new GameObject("SolDeSecurite");
        Undo.RegisterCreatedObjectUndo(sol, "Installer le nouveau laboratoire");
        sol.transform.SetParent(labo.transform, false);
        sol.transform.position = new Vector3(boites.center.x, labo.transform.position.y - 0.05f, boites.center.z);
        var box = sol.AddComponent<BoxCollider>();
        box.size = new Vector3(boites.size.x, 0.1f, boites.size.z);
    }

    // Static batching + occlusion : indispensable sur Quest avec ~800 meshes
    static void MarquerStatique(GameObject labo)
    {
        const StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                                        StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (Transform t in labo.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
    }

    static void VerifierElementsDansLaSalle(Bounds salle)
    {
        string[] noms = { "XR Origin Hands (XR Rig)", "Table périodique", "MainMenu", "SubMenu", "SpawnPoint" };
        foreach (GameObject racine in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!noms.Contains(racine.name)) continue;
            Vector3 p = racine.transform.position;
            bool dedans = p.x > salle.min.x && p.x < salle.max.x && p.z > salle.min.z && p.z < salle.max.z;
            if (dedans) Debug.Log($"[NouveauLabo] '{racine.name}' est bien dans la salle ({Format(p)}).");
            else Debug.LogWarning($"[NouveauLabo] '{racine.name}' est HORS de la salle ({Format(p)}) : à repositionner.", racine);
        }
    }

    static string Format(Vector3 v) => $"{v.x:0.0} × {v.y:0.0} × {v.z:0.0} m";
}
