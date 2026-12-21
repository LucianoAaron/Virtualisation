using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Répartition des rendus de la scène (sans mode Play) et vues du labo avec et sans ombres, en qualité Quest.</summary>
public static class AuditScene
{
    static int Tris(Renderer r) { var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) return 0; long n = 0; for (int i = 0; i < f.sharedMesh.subMeshCount; i++) n += f.sharedMesh.GetIndexCount(i) / 3; return (int)n; }

    /// <summary>Allège la scène puis compare les vues à la série « avant », en un seul lancement d'Unity.</summary>
    public static void AllegerEtComparer() { if (AllegerScene.Alleger()) Lancer(); else EditorApplication.Exit(1); }

    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        QualitySettings.SetQualityLevel(0, true);
        var log = new StringBuilder();
        var rendus = Object.FindObjectsOfType<Renderer>();
        foreach (var g in rendus.GroupBy(r => r.transform.root.name).OrderByDescending(g => g.Count()))
        {
            log.AppendLine($"{g.Key} : {g.Count()} rendus, {g.Sum(Tris)} triangles, {g.Count(r => r.gameObject.isStatic)} statiques, {g.SelectMany(r => r.sharedMaterials).Distinct().Count()} matériaux");
            if (g.Count() < 20) continue;
            foreach (var m in g.GroupBy(r => r.sharedMaterial).OrderByDescending(m => m.Count()).Take(14))
                log.AppendLine($"     {m.Count(),4} × mat {(m.Key != null ? m.Key.name : "-")} ({m.Sum(Tris)} tris, {m.Count(r => GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic))} lot statique, {m.Count(r => r.GetComponentInParent<Rigidbody>() != null)} avec rigidbody) ex. {m.First().name}");
        }
        var caseH = Object.FindObjectsOfType<AtomClickable>().First(c => c.elementName == "Hydrogen");
        log.AppendLine("Case H : parents " + string.Join(" < ", caseH.GetComponentsInParent<Transform>().Select(t => t.name)));
        foreach (var t in caseH.GetComponentsInChildren<Transform>(true))
            log.AppendLine($"     {t.name} [{string.Join(", ", t.GetComponents<Component>().Select(c => c.GetType().Name))}] {(t.GetComponent<Renderer>() is Renderer r ? $"{Tris(r)} tris mat {string.Join("+", r.sharedMaterials.Select(m => m != null ? m.name : "-"))}" : "")}");
        foreach (var f in caseH.transform.parent.GetComponentsInChildren<Transform>(true).Where(t => t.parent == caseH.transform.parent).GroupBy(t => t.childCount))
            log.AppendLine($"  enfants du tableau avec {f.Key} enfants : {f.Count()} (ex. {string.Join(", ", f.Take(6).Select(t => t.name))})");

        // Vues de contrôle : la série « avant » est gardée, les suivantes y sont comparées pixel à pixel
        Directory.CreateDirectory("Builds/Apercus/Perf");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.75f);
        var rig = Object.FindObjectsOfType<Transform>().First(t => t.name.StartsWith("XR Origin")).position;
        string serie = Directory.GetFiles("Builds/Apercus/Perf", "avant_*.png").Length == 0 ? "avant" : "apres";
        var vues = Enumerable.Range(0, 8).Select(a => ($"tour{a * 45}", rig + Vector3.up * 1.6f, Quaternion.Euler(12f, a * 45f, 0f))).ToList();
        var labo = GameObject.Find("NouveauLabo").GetComponent<ObjetsAttrapables>();
        foreach (var nom in new[] { "Squelette", "MontageVerrerie", "Microscope", "Chaise", "Tabouret", "Cahiers" })
        {
            var g = labo.groupes.FirstOrDefault(x => x.nom.StartsWith(nom));
            if (g == null) continue;
            var b = g.pieces[0].GetComponent<Renderer>().bounds;
            foreach (var r in g.pieces.Where(x => x != null).Select(x => x.GetComponent<Renderer>())) b.Encapsulate(r.bounds);
            Vector3 vers = rig - b.center; vers.y = 0f;
            Vector3 oeil = b.center + vers.normalized * Mathf.Max(0.5f, b.size.magnitude) + Vector3.up * 0.25f;
            vues.Add((nom, oeil, Quaternion.LookRotation(b.center - oeil)));
        }
        var caseC = Object.FindObjectsOfType<AtomClickable>().First(c => c.elementName == "Carbone").transform.GetComponent<Renderer>().bounds.center;
        Vector3 face = rig + Vector3.up * 1.6f - caseC; face.y = 0f;
        vues.Add(("tableau_pres", caseC + face.normalized * 0.7f, Quaternion.LookRotation(-face)));
        vues.Add(("tableau_biais", caseC + Quaternion.Euler(0f, 65f, 0f) * face.normalized * 0.7f, Quaternion.LookRotation(Quaternion.Euler(0f, 65f, 0f) * -face)));
        foreach (var (nom, pos, rot) in vues)
        {
            Vue($"{serie}_{nom}", pos, rot);
            if (serie != "avant") log.AppendLine($"  vue {nom,-16} {Ecart($"avant_{nom}", $"apres_{nom}")}");
        }
        Debug.Log("[AuditScene]\n" + log + "[FinAudit]");
        EditorApplication.Exit(0);
    }

    static string Ecart(string a, string b)
    {
        Texture2D Lire(string n) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes($"Builds/Apercus/Perf/{n}.png")); return t; }
        var x = Lire(a).GetPixels32(); var y = Lire(b).GetPixels32();
        double somme = 0; int forts = 0;
        for (int i = 0; i < x.Length; i++)
        {
            int e = Mathf.Max(Mathf.Abs(x[i].r - y[i].r), Mathf.Abs(x[i].g - y[i].g), Mathf.Abs(x[i].b - y[i].b));
            somme += e; if (e > 24) forts++;
        }
        return $"écart moyen {somme / x.Length:0.00}/255, {100.0 * forts / x.Length:0.00} % de pixels nettement différents";
    }

    public static void Vue(string nom, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject("__Vue"); var c = go.AddComponent<Camera>();
        c.fieldOfView = 75f; c.nearClipPlane = 0.02f; c.stereoTargetEye = StereoTargetEyeMask.None;
        go.transform.SetPositionAndRotation(pos, rot);
        var rt = new RenderTexture(960, 720, 24); c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); tex.Apply();
        File.WriteAllBytes($"Builds/Apercus/Perf/{nom}.png", tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
    }
}
