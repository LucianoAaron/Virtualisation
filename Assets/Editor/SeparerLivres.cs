using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Les livres de la salle ont été fusionnés en deux gros meshes à l'import (MI_BookBlue, MI_BookRed) : impossible
/// de les attraper un par un. Ce script découpe ces meshes en morceaux connexes (un livre = un morceau, ou quelques
/// morceaux qui se touchent), enregistre chaque livre comme mesh dans Assets/Models/NouveauLabo/Livres et le place
/// dans la scène à la place du mesh fusionné (désactivé). RendreObjetsAttrapables les rend ensuite attrapables.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod SeparerLivres.Lancer -logFile livres.log
/// (option -analyser : n'écrit rien, affiche seulement ce qui serait fait)
/// </summary>
public static class SeparerLivres
{
    const string Dossier = "Assets/Models/NouveauLabo/Livres";
    static readonly string[] Fusionnes =
        { "SM_Classroom_MI_BookBlue_0", "SM_Classroom_MI_BookRed_0", "SM_Classroom_MI_BookGrey_0", "SM_Classroom_MI_BookLightBlue_0" };

    [MenuItem("Virtual Chimie/Séparer les livres fusionnés")]
    public static void Lancer()
    {
        bool analyser = System.Environment.GetCommandLineArgs().Contains("-analyser");
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var scene = EditorSceneManager.GetActiveScene();
        var labo = scene.GetRootGameObjects().First(g => g.name == "NouveauLabo");
        var log = new StringBuilder("[SeparerLivres]\n");
        if (!analyser) Directory.CreateDirectory(Dossier);

        foreach (string nom in Fusionnes)
        {
            var source = labo.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == nom);
            if (source == null || source.sharedMesh == null) { log.AppendLine($"{nom} introuvable"); continue; }
            if (!source.gameObject.activeSelf) { log.AppendLine($"{nom} : déjà séparé"); continue; }
            var mesh = source.sharedMesh;
            var rendu = source.GetComponent<MeshRenderer>();
            var morceaux = Morceaux(mesh);
            log.AppendLine($"{nom} : {mesh.vertexCount} sommets, {mesh.triangles.Length / 3} triangles -> {morceaux.Count} morceaux");
            var tailles = morceaux.Select(m => Bornes(mesh, m, source.transform).size).ToList();
            foreach (var g in tailles.GroupBy(t => $"{Mathf.Round(Mathf.Max(t.x, t.y, t.z) * 20f) / 20f:0.00} m").OrderBy(g => g.Key))
                log.AppendLine($"   {g.Count()} morceau(x) de plus grande dimension ~{g.Key}");
            if (analyser) continue;

            var parent = source.transform.parent;
            int i = 0;
            foreach (var morceau in morceaux)
            {
                i++;
                var (sousMesh, centre) = Extraire(mesh, morceau, source.transform);
                sousMesh.name = $"{nom.Replace("SM_Classroom_MI_", "").Replace("_0", "")}_{i}";
                string chemin = $"{Dossier}/{sousMesh.name}.asset";
                AssetDatabase.CreateAsset(sousMesh, chemin);
                var go = new GameObject($"Livre_{sousMesh.name}");
                go.transform.SetParent(parent, false);
                go.transform.position = centre;
                go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(chemin);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = rendu.sharedMaterials;
                go.AddComponent<BoxCollider>();
                GameObjectUtility.SetStaticEditorFlags(go, 0);
            }
            source.gameObject.SetActive(false);   // le mesh fusionné reste dans le labo, désactivé
            log.AppendLine($"   {morceaux.Count} livres créés dans la scène, mesh fusionné désactivé");
        }

        if (!analyser)
        {
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            log.AppendLine($"Scène enregistrée : {EditorSceneManager.SaveScene(scene)}");
        }
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    /// <summary>Morceaux connexes du mesh : triangles reliés par des sommets à la même position.</summary>
    static List<List<int>> Morceaux(Mesh mesh)
    {
        var v = mesh.vertices;
        var tri = mesh.triangles;
        // Sommets soudés par position (les arêtes vives dupliquent les sommets)
        var cle = new Dictionary<Vector3Int, int>();
        var soude = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000f), Mathf.RoundToInt(v[i].y * 10000f), Mathf.RoundToInt(v[i].z * 10000f));
            if (!cle.TryGetValue(k, out int id)) { id = cle.Count; cle[k] = id; }
            soude[i] = id;
        }
        var parent = Enumerable.Range(0, cle.Count).ToArray();
        int Racine(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        for (int t = 0; t < tri.Length; t += 3)
        {
            int a = Racine(soude[tri[t]]), b = Racine(soude[tri[t + 1]]), c = Racine(soude[tri[t + 2]]);
            parent[b] = a; parent[Racine(c)] = Racine(a);
        }
        var groupes = new Dictionary<int, List<int>>();
        for (int t = 0; t < tri.Length; t += 3)
        {
            int r = Racine(soude[tri[t]]);
            if (!groupes.TryGetValue(r, out var l)) groupes[r] = l = new List<int>();
            l.Add(t / 3);
        }
        return groupes.Values.ToList();
    }

    static Bounds Bornes(Mesh mesh, List<int> triangles, Transform t)
    {
        var v = mesh.vertices; var tri = mesh.triangles;
        var b = new Bounds(t.TransformPoint(v[tri[triangles[0] * 3]]), Vector3.zero);
        foreach (int i in triangles) for (int k = 0; k < 3; k++) b.Encapsulate(t.TransformPoint(v[tri[i * 3 + k]]));
        return b;
    }

    /// <summary>Copie les triangles du morceau dans un nouveau mesh, centré sur lui (positions en espace monde, sans rotation).</summary>
    static (Mesh, Vector3) Extraire(Mesh mesh, List<int> triangles, Transform t)
    {
        var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var tri = mesh.triangles;
        var b = Bornes(mesh, triangles, t);
        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var ntri = new List<int>();
        foreach (int i in triangles)
            for (int k = 0; k < 3; k++)
            {
                int s = tri[i * 3 + k];
                if (!map.TryGetValue(s, out int ns))
                {
                    ns = nv.Count; map[s] = ns;
                    nv.Add(t.TransformPoint(v[s]) - b.center);
                    if (n.Length == v.Length) nn.Add(t.TransformDirection(n[s]).normalized);
                    if (uv.Length == v.Length) nuv.Add(uv[s]);
                }
                ntri.Add(ns);
            }
        var m = new Mesh();
        m.SetVertices(nv);
        if (nn.Count == nv.Count) m.SetNormals(nn);
        if (nuv.Count == nv.Count) m.SetUVs(0, nuv);
        m.SetTriangles(ntri, 0);
        m.RecalculateBounds();
        if (nuv.Count == nv.Count) m.RecalculateTangents();
        return (m, b.center);
    }
}
