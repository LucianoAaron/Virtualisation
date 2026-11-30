using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnostic en lecture seule : matériaux du labo importé (textures présentes ou non)
/// et réglages de hauteur du rig XR.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod DiagnosticMateriaux.Lancer -logFile diagmat.log
/// </summary>
public static class DiagnosticMateriaux
{
    public static void Lancer()
    {
        string chemin = EditorBuildSettings.scenes.First(s => s.enabled).path;
        EditorSceneManager.OpenScene(chemin);
        var log = new StringBuilder("[DiagMat]\n");
        var labo = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "NouveauLabo");
        var rs = labo.GetComponentsInChildren<Renderer>(true);
        var parMat = rs.SelectMany(r => r.sharedMaterials.Select(m => (m, r)))
                       .Where(p => p.m != null).GroupBy(p => p.m);
        foreach (var g in parMat.OrderBy(g => g.Key.name))
        {
            var m = g.Key;
            string Tex(string p) => m.HasProperty(p) && m.GetTexture(p) != null ? m.GetTexture(p).name : "-";
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.color : Color.magenta);
            log.AppendLine($"{m.name} | {m.shader.name} | base={Tex("_BaseMap")} couleur={c} | normal={Tex("_BumpMap")} | emission={Tex("_EmissionMap")} | renderers={g.Count()} ex='{g.First().r.name}' | chemin={AssetDatabase.GetAssetPath(m)}");
        }

        log.AppendLine("--- Rig XR ---");
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name.StartsWith("XR Origin")))
        {
            log.AppendLine($"{go.name} pos={go.transform.position}");
            foreach (var comp in go.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Name.Contains("Origin")))
            {
                var so = new SerializedObject(comp);
                var it = so.GetIterator();
                it.NextVisible(true);
                while (it.NextVisible(false))
                    log.AppendLine($"   {comp.GetType().Name}.{it.name} = {Valeur(it)}");
            }
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("Offset") || t.GetComponent<Camera>() != null))
                log.AppendLine($"   {t.name} local={t.localPosition} monde={t.position}");
            foreach (var cc in go.GetComponentsInChildren<CharacterController>(true))
                log.AppendLine($"   CharacterController sur {cc.name} : center={cc.center} height={cc.height}");
        }
        // Sol sous le rig
        foreach (var h in Physics.RaycastAll(new Vector3(0, 5, 0), Vector3.down, 20).OrderBy(h => h.distance))
            log.AppendLine($"   rayon vertical en (0,0) touche '{h.collider.name}' à y={h.point.y:0.000}");
        log.AppendLine("--- Surfaces horizontales près du sol (y < 0.3, > 3 m) ---");
        foreach (var r in Object.FindObjectsOfType<Renderer>(true).Where(r => r.bounds.size.y < 0.3f && r.bounds.center.y < 0.3f && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 3f))
            log.AppendLine($"   '{Chemin(r.transform)}' actif={r.gameObject.activeInHierarchy} y={r.bounds.center.y:0.000} taille={r.bounds.size} mat={r.sharedMaterial?.name} base={(r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseMap") && r.sharedMaterial.GetTexture("_BaseMap") ? r.sharedMaterial.GetTexture("_BaseMap").name : "-")}");
        log.AppendLine("--- Composants de Proximity / SpawnPoint ---");
        foreach (var nom in new[] { "Proximity", "SpawnPoint", "Plane" })
        {
            var go = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == nom);
            if (go == null) continue;
            log.AppendLine($"   {nom} pos={go.transform.position} : " + string.Join(", ", go.GetComponentsInChildren<Component>(true).Select(c => c == null ? "null" : c.GetType().Name)));
        }
        Debug.Log(log.ToString());
    }

    static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;

    static string Valeur(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Float: return p.floatValue.ToString("0.###");
            case SerializedPropertyType.Integer: return p.intValue.ToString();
            case SerializedPropertyType.Enum: return p.enumDisplayNames.Length > p.enumValueIndex && p.enumValueIndex >= 0 ? p.enumDisplayNames[p.enumValueIndex] : p.intValue.ToString();
            case SerializedPropertyType.Boolean: return p.boolValue.ToString();
            case SerializedPropertyType.ObjectReference: return p.objectReferenceValue ? p.objectReferenceValue.name : "null";
            default: return p.propertyType.ToString();
        }
    }
}
