using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Diagnostic en lecture seule : ce que touche un rayon de manette visant chaque bouton des menus.</summary>
public static class DiagnosticRayonsMenu
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        var rig = racines.First(g => g.name.StartsWith("XR Origin"));
        Physics.SyncTransforms();
        var log = new StringBuilder("[RayonsMenu]\n");
        var mains = new[] { ("main droite", new Vector3(0.25f, 1.2f, 0.3f)), ("main gauche", new Vector3(-0.25f, 1.2f, 0.3f)), ("oeil", new Vector3(0f, 1.6f, 0f)) };
        foreach (string menu in new[] { "MainMenu", "SubMenu" })
            foreach (var bouton in racines.First(g => g.name == menu).GetComponentsInChildren<BoxCollider>(true))
                foreach (var (nom, decalage) in mains)
                {
                    Vector3 o = rig.transform.position + decalage;
                    var hits = Physics.RaycastAll(o, bouton.bounds.center - o, 20f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Take(3).ToList();
                    string premier = hits.Count > 0 ? hits[0].collider.name : "rien";
                    log.AppendLine($"{menu}/{bouton.name} depuis {nom} : 1er = {premier}" + (premier != bouton.name ?
                        $"   <-- BLOQUÉ ({string.Join(" | ", hits.Select(h => $"{Chemin(h.collider.transform)} à {h.distance:0.00} m, bornes {h.collider.bounds.center:F2}/{h.collider.bounds.size:F2}"))})" : ""));
                }
        Debug.Log(log.ToString());
    }

    static string Chemin(Transform t) { string c = t.name; for (var x = t.parent; x != null; x = x.parent) c = x.name + "/" + c; return c; }
}
