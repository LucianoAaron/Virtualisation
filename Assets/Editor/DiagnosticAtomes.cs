using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Mesure les prefabs d'atomes (taille, collider, physique, grab). Lecture seule.</summary>
public static class DiagnosticAtomes
{
    [MenuItem("Virtual Chimie/Diagnostic des atomes")]
    public static void Lancer()
    {
        var sb = new StringBuilder("[DiagAtomes]\n");
        string[] noms = { "Hydrogen", "Oxygen", "Carbone", "Azote", "Chlore", "Sodium", "Fer", "Helium" };
        foreach (string nom in noms)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Atomes/{nom}.prefab");
            if (prefab == null) { sb.AppendLine($"{nom}: introuvable"); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var col = go.GetComponent<Collider>();
            string c = col is SphereCollider s ? $"Sphere r={s.radius * go.transform.lossyScale.x:0.00} centre={s.center}" : col != null ? col.GetType().Name : "aucun";
            var rb = go.GetComponent<Rigidbody>();
            var comps = string.Join(",", go.GetComponents<MonoBehaviour>().Select(m => m.GetType().Name));
            var clic = go.GetComponent<AtomClickable>();
            var atom = go.GetComponent<Atom>();
            sb.AppendLine($"{nom}: taille={b.size} centreDecale={(b.center - go.transform.position)} collider={c} rb(mass={rb?.mass} drag={rb?.drag} grav={rb?.useGravity}) " +
                          $"elementName='{clic?.elementName}' Atom(maxBonds={atom?.maxBonds}, symbol={atom?.symbol}) composants=[{comps}] enfants={go.transform.childCount}");
            if (b.size.magnitude > 1f)
                foreach (var r in rs)
                    sb.AppendLine($"    renderer '{r.name}' ({r.GetType().Name}) centre={r.bounds.center - go.transform.position} taille={r.bounds.size} actif={r.gameObject.activeSelf}");
            Object.DestroyImmediate(go);
        }
        Debug.Log(sb.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
