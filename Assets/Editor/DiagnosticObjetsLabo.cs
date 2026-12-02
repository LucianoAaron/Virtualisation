using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnostic en lecture seule des objets du labo (pour les rendre attrapables) : hiérarchie, tailles, matériaux,
/// drapeaux statiques, colliders, éclairage précalculé. Écrit Builds/diag_objets_labo.txt.
/// </summary>
public static class DiagnosticObjetsLabo
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        var labo = racines.First(g => g.name == "NouveauLabo");
        var sb = new StringBuilder();
        sb.AppendLine($"Racines de la scène : {string.Join(" | ", racines.Select(r => $"{r.name}({r.GetComponentsInChildren<Renderer>(true).Length} rendus)"))}");
        sb.AppendLine($"Labo : {labo.transform.childCount} enfants directs, prefab={PrefabUtility.IsPartOfPrefabInstance(labo)}, pos={labo.transform.position} rot={labo.transform.eulerAngles} echelle={labo.transform.localScale}");
        sb.AppendLine($"Lightmaps : {LightmapSettings.lightmaps.Length}, mode GI {Lightmapping.giWorkflowMode}");
        int profMax = labo.GetComponentsInChildren<Transform>(true).Max(t => { int p = 0; for (var x = t; x != labo.transform; x = x.parent) p++; return p; });
        sb.AppendLine($"Profondeur max : {profMax}");
        foreach (Transform enfant in labo.transform)
        {
            var rs = enfant.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(enfant.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var flags = GameObjectUtility.GetStaticEditorFlags(enfant.gameObject);
            var mats = rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct();
            var cols = enfant.GetComponentsInChildren<Collider>(true).GroupBy(c => c.GetType().Name).Select(g => $"{g.Key}×{g.Count()}");
            sb.AppendLine($"{enfant.name}\tenfants={enfant.childCount}\trendus={rs.Length}\tcentre={b.center:F2}\ttaille={b.size:F2}\tstatique={(int)flags}\tlightmap={(rs.Length > 0 ? rs[0].lightmapIndex : -9)}\tcolliders={string.Join(",", cols)}\tmats={string.Join(",", mats)}");
        }
        foreach (string groupe in new[] { "Bureau élève", "Bureau Prof", "Scene Collection" })
        {
            sb.AppendLine($"=== {groupe}");
            foreach (Transform t in labo.transform.Find(groupe))
            {
                var r = t.GetComponent<Renderer>();
                var col = t.GetComponent<Collider>();
                sb.AppendLine($"  {t.name}	mat={(r != null ? string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name)) : "-")}	centre={(r != null ? r.bounds.center.ToString("F2") : "-")}	taille={(r != null ? r.bounds.size.ToString("F2") : "-")}	col={col?.GetType().Name}	stat={(int)GameObjectUtility.GetStaticEditorFlags(t.gameObject)}");
            }
        }
        Directory.CreateDirectory("Builds");
        File.WriteAllText("Builds/diag_objets_labo.txt", sb.ToString());
        Debug.Log("[DiagObjets] écrit Builds/diag_objets_labo.txt");
    }
}
