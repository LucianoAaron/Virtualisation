using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Diagnostic en lecture seule : étiquettes de nom et lumières des prefabs d'atomes.</summary>
public static class DiagnosticEtiquettesAtomes
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var am = Object.FindObjectOfType<AtomManager>();
        var log = new StringBuilder("[DiagEtiq]\n");
        var resume = new System.Collections.Generic.Dictionary<string, int>();
        int lumieres = 0;
        foreach (var p in am.atomPrefabs)
        {
            foreach (var l in p.GetComponentsInChildren<Light>(true))
            {
                lumieres++;
                if (lumieres <= 5) log.AppendLine($"Lumière {p.name}/{l.name} type={l.type} range={l.range} int={l.intensity}");
            }
            var textes = p.GetComponentsInChildren<Component>(true)
                .Where(c => c != null && (c is TextMesh || c.GetType().Name.Contains("TextMeshPro"))).ToList();
            foreach (var c in textes)
            {
                var t = c.transform;
                string chemin = t.name; for (var x = t.parent; x != null && x != p.transform; x = x.parent) chemin = x.name + "/" + chemin;
                string cle = $"{c.GetType().Name} '{t.name}' rotLocale={Arrondi(t.localEulerAngles)} echelle={Arrondi(t.localScale)} rotPrefab={Arrondi(t.rotation.eulerAngles)} echelleMonde={Arrondi(t.lossyScale)}";
                resume[cle] = resume.TryGetValue(cle, out int n) ? n + 1 : 1;
                if (p.name == "Chlore" || p.name == "Hydrogen" || p.name == "Fer")
                {
                    string texte = c is TextMesh tm ? tm.text : (string)c.GetType().GetProperty("text").GetValue(c);
                    log.AppendLine($"{p.name} : {chemin} {c.GetType().Name} texte='{texte}' rotLocale={t.localEulerAngles} echelle={t.localScale} rotMonde={t.rotation.eulerAngles} echelleMonde={t.lossyScale} parent={t.parent.name} rotParent={t.parent.localEulerAngles}");
                }
            }
        }
        foreach (string nom in new[] { "Chlore", "Hydrogen", "Fer", "Oxygen" })
        {
            var p = am.atomPrefabs.First(x => x.name == nom);
            log.AppendLine($"--- {nom} rot={p.transform.eulerAngles} echelle={p.transform.localScale}");
            foreach (var t in p.GetComponentsInChildren<Transform>(true))
            {
                int prof = 0; for (var x = t; x != p.transform; x = x.parent) prof++;
                var mf = t.GetComponent<MeshFilter>();
                var r = t.GetComponent<Renderer>();
                log.AppendLine($"{new string(' ', prof * 2)}{t.name} rotLocale={Arrondi(t.localEulerAngles)} echelle={t.localScale} " +
                               $"comps={string.Join(",", t.GetComponents<Component>().Select(c => c == null ? "?" : c.GetType().Name))}" +
                               (mf != null && mf.sharedMesh != null ? $" mesh={mf.sharedMesh.name} bornes={mf.sharedMesh.bounds.size}" : "") +
                               (r != null ? $" mat={r.sharedMaterial?.name}" : ""));
            }
        }
        // Noms des enfants qui ressemblent à des étiquettes, sur tous les prefabs
        var noms = new System.Collections.Generic.Dictionary<string, int>();
        foreach (var p in am.atomPrefabs)
            foreach (var t in p.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("nom") || n.Contains("name") || n.Contains("label") || n.Contains("text") || n.Contains("texte"))
                {
                    string cle = $"{t.name} rotMonde={Arrondi(t.rotation.eulerAngles)} signeEchelle={Mathf.Sign(t.lossyScale.x)}{Mathf.Sign(t.lossyScale.y)}{Mathf.Sign(t.lossyScale.z)}";
                    noms[cle] = noms.TryGetValue(cle, out int k) ? k + 1 : 1;
                }
            }
        foreach (var kv in noms.OrderByDescending(k => k.Value)) log.AppendLine($"étiquette ? {kv.Value}× {kv.Key}");
        log.AppendLine($"Lumières dans les prefabs : {lumieres}");
        foreach (var kv in resume.OrderByDescending(k => k.Value)) log.AppendLine($"{kv.Value}× {kv.Key}");
        Debug.Log(log.ToString());
    }

    static string Arrondi(Vector3 v) => $"({Mathf.Round(v.x)},{Mathf.Round(v.y)},{Mathf.Round(v.z)})";
}
