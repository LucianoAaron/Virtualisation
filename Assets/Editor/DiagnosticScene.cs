using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Diagnostic de la scène principale (lumières, ambiance, joueur, objets proches). Lecture seule.</summary>
public static class DiagnosticScene
{
    [MenuItem("Virtual Chimie/Diagnostic de la scène")]
    public static void Lancer()
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var sb = new StringBuilder("[Diag]\n");
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();

        sb.AppendLine($"Ambiance : mode={RenderSettings.ambientMode} couleur={RenderSettings.ambientLight} ciel={RenderSettings.ambientSkyColor} intensité={RenderSettings.ambientIntensity} skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "aucune")}");
        sb.AppendLine($"Lightmaps : {LightmapSettings.lightmaps.Length}  | brouillard={RenderSettings.fog}");
        foreach (var l in Object.FindObjectsOfType<Light>(true))
            sb.AppendLine($"Lumière '{Chemin(l.transform)}' actif={l.gameObject.activeInHierarchy} type={l.type} mode={l.lightmapBakeType} intensité={l.intensity} couleur={l.color} ombres={l.shadows} pos={l.transform.position} rot={l.transform.eulerAngles}");

        foreach (var g in racines)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true);
            string b = "";
            if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); b = $"bornes centre={bb.center} taille={bb.size}"; }
            sb.AppendLine($"Racine '{g.name}' actif={g.activeSelf} pos={g.transform.position} échelle={g.transform.localScale} {b}");
        }

        var rig = racines.FirstOrDefault(g => g.name.StartsWith("XR Origin"));
        if (rig != null)
        {
            foreach (var t in rig.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("Offset") || t.GetComponent<Camera>() != null))
                sb.AppendLine($"Rig : '{Chemin(t)}' localPos={t.localPosition} worldPos={t.position}");
            foreach (var c in rig.GetComponents<MonoBehaviour>())
            {
                var so = new SerializedObject(c);
                var p = so.FindProperty("m_RequestedTrackingOriginMode"); var h = so.FindProperty("m_CameraYOffset");
                if (p != null) sb.AppendLine($"Rig : {c.GetType().Name} trackingOrigin={p.enumNames[p.enumValueIndex]} cameraYOffset={(h != null ? h.floatValue : -1)}");
            }
            var labo = racines.FirstOrDefault(g => g.name == "NouveauLabo");
            if (labo != null)
            {
                var head = rig.transform.position + Vector3.up * 1.6f;
                if (Physics.Raycast(head, Vector3.down, out var hit, 20f)) sb.AppendLine($"Sol sous le joueur : y={hit.point.y:0.00} ({Chemin(hit.transform)})");
                sb.AppendLine("Renderers à moins de 3 m devant la tête (+Z) :");
                foreach (var r in Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy))
                {
                    var bnd = r.bounds; var d = bnd.ClosestPoint(head) - head;
                    if (d.magnitude < 3f && d.z >= -0.1f && !Chemin(r.transform).StartsWith("XR Origin"))
                        sb.AppendLine($"   '{Chemin(r.transform)}' dist={d.magnitude:0.00} mat={string.Join(",", r.sharedMaterials.Where(m => m).Select(m => $"{m.name}[{m.shader.name}] col={(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "-")}"))}");
                }
            }
        }

        var shaders = Object.FindObjectsOfType<Renderer>(true).Where(r => r.transform.root.name == "NouveauLabo")
            .SelectMany(r => r.sharedMaterials).Where(m => m).Distinct()
            .GroupBy(m => m.shader.name).Select(g => $"{g.Key} x{g.Count()}");
        sb.AppendLine("Shaders du nouveau labo : " + string.Join(" | ", shaders));
        var rouges = Object.FindObjectsOfType<Renderer>(true).Where(r => r.transform.root.name == "NouveauLabo")
            .SelectMany(r => r.sharedMaterials).Where(m => m && m.HasProperty("_BaseColor")).Distinct()
            .Where(m => { var c = m.GetColor("_BaseColor"); return c.r > 0.8f && c.g < 0.2f && c.b < 0.2f; }).Select(m => m.name);
        sb.AppendLine("Matériaux rouges : " + string.Join(", ", rouges));
        Debug.Log(sb.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;
}
