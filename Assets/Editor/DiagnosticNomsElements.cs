using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnostic en lecture seule : tous les noms d'éléments utilisés (AtomManager, cases du tableau, prefabs).
/// </summary>
public static class DiagnosticNomsElements
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var am = Object.FindObjectOfType<AtomManager>();
        var log = new StringBuilder("[DiagNoms]\n");
        log.AppendLine($"AtomManager '{am.name}' max={am.maxActiveAtoms} SpawnPoint={am.SpawnPoint?.name}");
        for (int i = 0; i < am.elementNames.Length; i++)
        {
            var p = am.atomPrefabs.ElementAtOrDefault(i);
            var atom = p != null ? p.GetComponent<Atom>() : null;
            var clic = p != null ? p.GetComponent<AtomClickable>() : null;
            log.AppendLine($"N|{i}|{am.elementNames[i]}|{p?.name}|clic={clic?.elementName}|atom={atom?.elementName}/{atom?.symbol}/{atom?.maxBonds}");
        }
        var cases = Resources.FindObjectsOfTypeAll<AtomClickable>()
            .Where(c => c.gameObject.scene.IsValid()).ToList();
        log.AppendLine($"{cases.Count} AtomClickable dans la scène");
        foreach (var c in cases.OrderBy(c => c.elementName))
        {
            string chemin = c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;
            var r = c.elementRenderer != null ? c.elementRenderer : c.GetComponent<Renderer>();
            log.AppendLine($"C|{c.elementName}|{chemin}|actif={c.gameObject.activeInHierarchy}|renderer={(r != null ? r.GetType().Name : "null")}|pos={c.transform.position}|scale={c.transform.lossyScale}|rot={c.transform.rotation.eulerAngles}");
        }
        // Racine du tableau périodique
        var racine = cases.Select(c => c.transform.root).GroupBy(t => t).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
        if (racine != null)
        {
            log.AppendLine($"Racine du tableau : {racine.name} pos={racine.position} rot={racine.rotation.eulerAngles} scale={racine.lossyScale}");
            foreach (Transform t in racine) log.AppendLine($"  enfant {t.name} ({t.childCount} enfants) comps={string.Join(",", t.GetComponents<Component>().Select(x => x?.GetType().Name))}");
        }
        foreach (var n in new[] { "MainMenu", "SubMenu", "Table périodique", "SpawnPoint", "Proximity" })
        {
            var go = GameObject.Find(n);
            if (go != null) log.AppendLine($"Objet {n} pos={go.transform.position} rot={go.transform.rotation.eulerAngles} scale={go.transform.lossyScale}");
        }
        // Composants d'une case type
        var exemple = cases.FirstOrDefault(c => c.elementName == "Oxygen") ?? cases.FirstOrDefault();
        if (exemple != null)
        {
            log.AppendLine($"Case exemple {exemple.name} : {string.Join(",", exemple.GetComponents<Component>().Select(x => x?.GetType().Name))}");
            foreach (Transform t in exemple.transform) log.AppendLine($"   enfant {t.name} : {string.Join(",", t.GetComponents<Component>().Select(x => x?.GetType().Name))}");
        }
        Debug.Log(log.ToString());
    }
}
