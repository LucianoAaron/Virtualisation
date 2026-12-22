using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Les MeshColliders des objets attrapables doivent être convexes (un objet mobile l'exige). Les passer en convexe au
/// lancement ne marche pas sur le casque : les modèles du labo ne sont pas lisibles (économie de mémoire,
/// NouveauLaboImport), Unity ne peut donc pas recalculer la collision et l'objet en reste privé.
/// On les règle ici, dans la scène : la forme convexe est calculée dans l'éditeur et précalculée au build.
///   Unity.exe -batchmode -projectPath "..." -executeMethod PreparerCollisionsAttrapables.Lancer -quit
/// </summary>
public static class PreparerCollisionsAttrapables
{
    [MenuItem("Virtual Chimie/Préparer les collisions des objets attrapables")]
    public static void Lancer()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var chemin = EditorBuildSettings.scenes.First(s => s.enabled).path;
        var scene = EditorSceneManager.OpenScene(chemin);
        int changes = Appliquer(out int total);
        if (changes > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Debug.Log($"[PreparerCollisionsAttrapables] {changes} MeshCollider(s) passé(s) en convexe sur {total} ({chemin}).");
    }

    /// <summary>Passe en convexe les MeshColliders des pièces attrapables de la scène ouverte. Renvoie le nombre de changements.</summary>
    public static int Appliquer(out int total)
    {
        total = 0;
        int changes = 0;
        foreach (var oa in Object.FindObjectsOfType<ObjetsAttrapables>(true))
            foreach (var g in oa.groupes)
                foreach (var p in g.pieces.Where(p => p != null))
                    foreach (var mc in p.GetComponents<MeshCollider>())
                    {
                        total++;
                        if (mc.convex) continue;
                        Undo.RecordObject(mc, "Collision convexe");
                        mc.convex = true;
                        changes++;
                    }
        return changes;
    }

    /// <summary>Nombre de MeshColliders attrapables encore non convexes dans la scène ouverte (contrôle avant le build).</summary>
    public static int NonConvexes() =>
        Object.FindObjectsOfType<ObjetsAttrapables>(true).SelectMany(oa => oa.groupes)
            .SelectMany(g => g.pieces.Where(p => p != null)).SelectMany(p => p.GetComponents<MeshCollider>()).Count(mc => !mc.convex);
}
