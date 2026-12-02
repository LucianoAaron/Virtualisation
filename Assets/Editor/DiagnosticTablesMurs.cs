using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnostic en lecture seule : meshes des tables (meubles bas de 1,2 à 3,5 m) et des murs,
/// avec leurs matériaux et l'étendue de leurs UV (pour choisir l'échelle des textures).
/// </summary>
public static class DiagnosticTablesMurs
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var log = new StringBuilder("[DiagTM]\n");
        var labo = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "NouveauLabo");
        foreach (var r in labo.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name))
        {
            var b = r.bounds;
            float grand = Mathf.Max(b.size.x, b.size.z);
            bool meuble = grand > 1.0f && grand < 3.5f && b.max.y < 1.4f && b.min.y < 0.3f;
            bool mur = r.sharedMaterials.Any(m => m != null && (m.name.Contains("Plaster") || m.name.Contains("Overlay") || m.name.Contains("VarnishedWood")));
            if (!meuble && !mur) continue;
            var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
            string uv = "-";
            if (mesh != null && mesh.uv.Length > 0)
            {
                var u = mesh.uv;
                uv = $"u[{u.Min(p => p.x):0.00};{u.Max(p => p.x):0.00}] v[{u.Min(p => p.y):0.00};{u.Max(p => p.y):0.00}]";
                // densité : surface monde / surface UV (m² par unité UV²)
                var t = mesh.triangles; var v = mesh.vertices; var m = r.transform.localToWorldMatrix;
                double sMonde = 0, sUV = 0;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint(v[t[i]]), bb = m.MultiplyPoint(v[t[i + 1]]), c = m.MultiplyPoint(v[t[i + 2]]);
                    sMonde += Vector3.Cross(bb - a, c - a).magnitude / 2;
                    Vector2 ua = u[t[i]], ub = u[t[i + 1]], uc = u[t[i + 2]];
                    sUV += Mathf.Abs((ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y)) / 2;
                }
                uv += $" metres/UV={System.Math.Sqrt(sMonde / System.Math.Max(sUV, 1e-9)):0.00}";
            }
            log.AppendLine($"{(mur ? "MUR " : "MEUBLE")} '{r.name}' centre={b.center} taille={b.size} sousmeshes={mesh?.subMeshCount} mats=[{string.Join(", ", r.sharedMaterials.Select(m => m ? m.name + (m.GetTexture("_BaseMap") ? "(tex " + m.GetTexture("_BaseMap").name + ")" : "") : "null"))}] uv={uv}");
        }
        Debug.Log(log.ToString());
    }
}
