using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Allège la scène pour le Quest sans changer son aspect. Le casque dessinait plus de 800 morceaux par image :
///  - décor fixe (murs, bureaux, armoires…) : un seul mesh par matériau ;
///  - objets attrapables : les pièces d'un même objet qui partagent un matériau deviennent un seul mesh, commun à tous
///    les exemplaires identiques (l'objet reste attrapable) ;
///  - tableau périodique : les 482 lettres et chiffres deviennent un mesh par matériau, sans leur dos (contre le mur) ;
///  - ombres : seule l'architecture en projette (les atomes n'en projettent plus, voir AtomeVR). Le toit met déjà la salle à l'ombre, celles des petits objets ne se voyaient pas.
/// Les pièces d'origine restent dans la scène (colliders), seul leur rendu est coupé. À relancer après
/// RendreObjetsAttrapables ou une réexportation du labo ; Retablir annule tout.
///   Unity.exe -batchmode -projectPath "..." -executeMethod AllegerScene.Lancer -logFile alleger.log
/// </summary>
public static class AllegerScene
{
    const string Asset = "Assets/Meshes/SceneAllegee.asset";
    const float TailleOmbre = 1.5f;   // m : en dessous, une pièce du décor fixe ne projette pas d'ombre

    static readonly StringBuilder log = new StringBuilder();

    [MenuItem("Virtual Chimie/Alléger la scène pour le Quest")]
    public static void Lancer() => Fermer(Alleger());

    /// <summary>Fait l'allègement et enregistre la scène, sans quitter Unity.</summary>
    public static bool Alleger()
    {
        var scene = Ouvrir();
        NommerCalque();
        var labo = scene.GetRootGameObjects().First(g => g.name == "NouveauLabo");
        var tableau = scene.GetRootGameObjects().First(g => g.name == "Table périodique");
        RemettreOriginaux(labo);

        var memo = labo.AddComponent<DecorAllege>();
        AssetDatabase.DeleteAsset(Asset);
        if (!AssetDatabase.IsValidFolder("Assets/Meshes")) AssetDatabase.CreateFolder("Assets", "Meshes");
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MeshesFusionnes>(), Asset);

        var mobiles = new HashSet<Transform>(labo.GetComponent<ObjetsAttrapables>().groupes.SelectMany(g => g.pieces).Where(p => p != null));
        FusionnerDecor(labo, memo, mobiles);
        FusionnerObjets(labo, memo);
        FusionnerLettres(tableau, memo);
        foreach (var r in tableau.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

        AssetDatabase.SaveAssets();
        return Enregistrer(scene);
    }

    /// <summary>Annule l'allègement : pièces d'origine affichées, meshes fusionnés supprimés.</summary>
    [MenuItem("Virtual Chimie/Rétablir la scène d'origine")]
    public static void Retablir()
    {
        var scene = Ouvrir();
        RemettreOriginaux(scene.GetRootGameObjects().First(g => g.name == "NouveauLabo"));
        Fermer(Enregistrer(scene));
    }

    static UnityEngine.SceneManagement.Scene Ouvrir()
    {
        log.Clear();
        if (Application.isBatchMode) EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        return EditorSceneManager.GetActiveScene();
    }

    static bool Enregistrer(UnityEngine.SceneManagement.Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        Debug.Log($"[AllegerScene]\n{log}Scène enregistrée : {ok}\n[FinAllegerScene]");
        return ok;
    }

    static void Fermer(bool ok) { if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1); }

    static void RemettreOriginaux(GameObject labo)
    {
        foreach (var memo in labo.GetComponents<DecorAllege>())
        {
            foreach (var r in memo.originaux) if (r != null) { r.enabled = true; r.shadowCastingMode = ShadowCastingMode.On; }
            foreach (var g in memo.fusions) if (g != null) Object.DestroyImmediate(g);
            Object.DestroyImmediate(memo);
        }
        foreach (var g in labo.GetComponent<ObjetsAttrapables>().groupes) g.pieces = g.pieces.Where(p => p != null).ToArray();
    }

    static void NommerCalque()
    {
        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var calque = tags.FindProperty("layers").GetArrayElementAtIndex(DecorAllege.Calque);
        if (calque.stringValue == "DecorFixe") return;
        if (calque.stringValue.Length > 0) throw new System.Exception($"Le calque {DecorAllege.Calque} est déjà pris : {calque.stringValue}");
        calque.stringValue = "DecorFixe";
        tags.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- Les trois fusions ----------

    static void FusionnerDecor(GameObject labo, DecorAllege memo, HashSet<Transform> mobiles)
    {
        var pieces = Pieces(labo.GetComponentsInChildren<MeshRenderer>()).Where(p => !mobiles.Contains(p.rendu.transform)).ToList();
        int n = 0;
        foreach (var g in pieces.GroupBy(p => (Cle(p.materiau), Grande(p.rendu))))
        {
            var mesh = Fusionner($"Decor_{g.First().materiau.name}", g.Select(p => (p, p.rendu.transform.localToWorldMatrix)), g.First().materiau, null);
            var go = Creer(mesh, g.First().materiau, labo.transform, null, memo);
            go.layer = DecorAllege.Calque;
            go.GetComponent<MeshRenderer>().shadowCastingMode = g.Key.Item2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            n++;
        }
        Couper(pieces, memo);
        var b = pieces[0].rendu.bounds;
        foreach (var p in pieces) b.Encapsulate(p.rendu.bounds);
        log.AppendLine($"Décor fixe : {pieces.Count} pièces -> {n} meshes ; salle de {b.size} m, centre {b.center}");
    }

    static bool Grande(Renderer r) { var s = r.bounds.size; return Mathf.Max(s.x, s.y, s.z) >= TailleOmbre; }

    static void FusionnerObjets(GameObject labo, DecorAllege memo)
    {
        var connus = new Dictionary<string, Mesh>();
        int avant = 0, apres = 0, seuls = 0;
        foreach (var groupe in labo.GetComponent<ObjetsAttrapables>().groupes)
        {
            var ajouts = new List<Transform>();
            var pieces = Pieces(groupe.pieces.Where(p => p != null).SelectMany(p => p.GetComponents<MeshRenderer>())).ToList();
            foreach (var p in pieces) p.rendu.shadowCastingMode = ShadowCastingMode.Off;
            avant += pieces.Count;
            foreach (var g in pieces.GroupBy(p => Cle(p.materiau)))
            {
                var liste = g.OrderBy(p => p.mesh.name).ThenBy(p => p.mesh.GetInstanceID()).ToList();
                if (liste.Count == 1) { seuls++; continue; }
                // Repère : une pièce dont le mesh est unique dans le groupe, pour que deux exemplaires se reconnaissent
                var repere = (liste.GroupBy(p => p.mesh).Where(x => x.Count() == 1).Select(x => x.First()).Cast<Piece?>().FirstOrDefault() ?? liste[0]).rendu.transform;
                var relatives = liste.Select(p => (p, m: repere.worldToLocalMatrix * p.rendu.transform.localToWorldMatrix)).ToList();
                string cle = g.Key + "|" + string.Join(";", relatives.Select(x => x.p.mesh.GetInstanceID() + ":" + Empreinte(x.p.mesh, x.m)).OrderBy(s => s, System.StringComparer.Ordinal));
                if (!connus.TryGetValue(cle, out var mesh))
                    connus[cle] = mesh = Fusionner($"{groupe.nom}_{liste[0].materiau.name}", relatives, liste[0].materiau, null);
                var go = Creer(mesh, liste[0].materiau, labo.transform, repere, memo);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                ajouts.Add(go.transform);
                Couper(liste, memo);
                apres++;
            }
            groupe.pieces = groupe.pieces.Concat(ajouts).ToArray();
        }
        EditorUtility.SetDirty(labo.GetComponent<ObjetsAttrapables>());
        log.AppendLine($"Objets attrapables : {avant} pièces -> {apres + seuls} rendus ({connus.Count} meshes fusionnés différents)");
    }

    // Position des coins de la pièce dans le repère du groupe, au demi-centimètre (réel) près
    static string Empreinte(Mesh m, Matrix4x4 rel)
    {
        float pas = 0.005f * Mathf.Max(1e-6f, m.bounds.size.magnitude);
        string P(Vector3 v) { v = rel.MultiplyPoint3x4(v) / Mathf.Max(1e-6f, pas * rel.lossyScale.magnitude); return $"{Mathf.RoundToInt(v.x)},{Mathf.RoundToInt(v.y)},{Mathf.RoundToInt(v.z)}"; }
        var b = m.bounds;
        return P(b.min) + "/" + P(new Vector3(b.max.x, b.min.y, b.min.z)) + "/" + P(new Vector3(b.min.x, b.max.y, b.min.z)) + "/" + P(b.max);
    }

    static void FusionnerLettres(GameObject tableau, DecorAllege memo)
    {
        var joueur = Object.FindObjectsOfType<Transform>().First(t => t.name.StartsWith("XR Origin")).position;
        var pieces = Pieces(tableau.GetComponentsInChildren<MeshRenderer>())
            .Where(p => p.rendu.GetComponent<AtomClickable>() == null && p.rendu.GetComponent<Collider>() == null && Tris(p.mesh) > 12).ToList();
        // Le tableau est contre un mur : sa normale est l'axe horizontal le plus fin, côté joueur
        var b = pieces[0].rendu.bounds;
        foreach (var p in pieces) b.Encapsulate(p.rendu.bounds);
        Vector3 avant = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(joueur - b.center, avant) < 0f) avant = -avant;
        int n = 0, t0 = pieces.Sum(p => Tris(p.mesh)), t1 = 0;
        foreach (var g in pieces.GroupBy(p => Cle(p.materiau)))
        {
            var mesh = Fusionner($"Tableau_{g.First().materiau.name}", g.Select(p => (p, p.rendu.transform.localToWorldMatrix)), g.First().materiau, avant);
            Creer(mesh, g.First().materiau, tableau.transform, null, memo).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            t1 += Tris(mesh);
            n++;
        }
        Couper(pieces, memo);
        log.AppendLine($"Tableau périodique : {pieces.Count} lettres -> {n} meshes, {t0} triangles -> {t1} (dos retirés, face vers {avant})");
    }

    // ---------- Outils ----------

    struct Piece { public MeshRenderer rendu; public Mesh mesh; public Material materiau; }

    // Rendus actifs à un seul matériau, opaques ou non ; les autres restent tels quels
    static IEnumerable<Piece> Pieces(IEnumerable<MeshRenderer> rendus)
    {
        foreach (var r in rendus)
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r.sharedMaterials.Length != 1 || r.sharedMaterial == null) continue;
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null || f.sharedMesh.subMeshCount != 1 || f.sharedMesh.GetTopology(0) != MeshTopology.Triangles) continue;
            if (f.sharedMesh.vertexCount == 0 || f.sharedMesh.GetIndexCount(0) == 0) continue;   // points et lumières vides de l'export
            yield return new Piece { rendu = r, mesh = f.sharedMesh, materiau = r.sharedMaterial };
        }
    }

    static int Tris(Mesh m) => (int)(m.GetIndexCount(0) / 3);

    static readonly Dictionary<Material, string> cles = new Dictionary<Material, string>();
    /// <summary>Deux matériaux réglés pareil (copies de Blender « .001 ») ont la même clé.</summary>
    static string Cle(Material m)
    {
        if (cles.TryGetValue(m, out var cle)) return cle;
        var sb = new StringBuilder(m.shader.name).Append(m.renderQueue).Append(string.Join(",", m.shaderKeywords.OrderBy(k => k, System.StringComparer.Ordinal)));
        for (int i = 0; i < m.shader.GetPropertyCount(); i++)
        {
            string p = m.shader.GetPropertyName(i);
            switch (m.shader.GetPropertyType(i))
            {
                case ShaderPropertyType.Color: sb.Append('|').Append(m.GetColor(p).ToString("F3")); break;
                case ShaderPropertyType.Vector: sb.Append('|').Append(m.GetVector(p).ToString("F3")); break;
                case ShaderPropertyType.Texture:
                    var t = m.GetTexture(p);
                    sb.Append('|').Append(t != null ? t.GetInstanceID() : 0).Append(m.GetTextureScale(p).ToString("F3")).Append(m.GetTextureOffset(p).ToString("F3"));
                    break;
                case ShaderPropertyType.Int: sb.Append('|').Append(m.GetInteger(p)); break;
                default: sb.Append('|').Append(m.GetFloat(p).ToString("F3")); break;
            }
        }
        return cles[m] = sb.ToString();
    }

    static GameObject Creer(Mesh mesh, Material mat, Transform parent, Transform repere, DecorAllege memo)
    {
        var go = new GameObject("Fusion_" + mesh.name);
        go.transform.SetParent(parent, false);
        if (repere != null)
        {
            // Même parent que la pièce de repère, donc exactement la même transformation (échelles comprises)
            go.transform.SetParent(repere.parent, false);
            go.transform.localPosition = repere.localPosition;
            go.transform.localRotation = repere.localRotation;
            go.transform.localScale = repere.localScale;
        }
        else
        {
            // Mesh en coordonnées du monde : on annule la transformation du parent
            go.transform.SetParent(null, false);
            go.transform.SetParent(parent, true);
        }
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        memo.fusions.Add(go);
        return go;
    }

    static void Couper(IEnumerable<Piece> pieces, DecorAllege memo)
    {
        foreach (var p in pieces)
        {
            p.rendu.enabled = false;
            memo.originaux.Add(p.rendu);
            GameObjectUtility.SetStaticEditorFlags(p.rendu.gameObject, 0);   // plus affiché : inutile dans un lot statique
        }
    }

    /// <summary>Assemble des meshes. face : si donnée, les triangles tournés à l'opposé sont retirés.</summary>
    static Mesh Fusionner(string nom, IEnumerable<(Piece p, Matrix4x4 m)> pieces, Material mat, Vector3? face)
    {
        bool uv = mat.GetTexturePropertyNames().Any(t => mat.GetTexture(t) != null);
        bool relief = mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null;
        var sommets = new List<Vector3>(); var normales = new List<Vector3>(); var tangentes = new List<Vector4>(); var uvs = new List<Vector2>(); var indices = new List<int>();
        foreach (var (p, m) in pieces)
        {
            using var donnees = MeshUtility.AcquireReadOnlyMeshData(p.mesh);   // fonctionne aussi sur les meshes non lisibles
            var d = donnees[0];
            int n = d.vertexCount, debut = sommets.Count;
            using var v = new NativeArray<Vector3>(n, Allocator.Temp); d.GetVertices(v);
            using var no = new NativeArray<Vector3>(n, Allocator.Temp); d.GetNormals(no);
            using var ta = new NativeArray<Vector4>(n, Allocator.Temp); if (relief && d.HasVertexAttribute(VertexAttribute.Tangent)) d.GetTangents(ta);
            using var u = new NativeArray<Vector2>(n, Allocator.Temp); if (uv && d.HasVertexAttribute(VertexAttribute.TexCoord0)) d.GetUVs(0, u);
            using var id = new NativeArray<int>((int)p.mesh.GetIndexCount(0), Allocator.Temp); d.GetIndices(id, 0);
            var mn = m.inverse.transpose;
            bool miroir = m.determinant < 0f;

            var nouveau = Enumerable.Repeat(-1, n).ToArray();   // seuls les sommets utilisés sont gardés
            for (int i = 0; i + 2 < id.Length; i += 3)
            {
                int a = id[i], b = id[miroir ? i + 2 : i + 1], c = id[miroir ? i + 1 : i + 2];
                if (face.HasValue)
                {
                    Vector3 pa = m.MultiplyPoint3x4(v[a]);
                    Vector3 nf = Vector3.Cross(m.MultiplyPoint3x4(v[b]) - pa, m.MultiplyPoint3x4(v[c]) - pa).normalized;
                    if (Vector3.Dot(nf, face.Value) < -0.5f) continue;
                }
                foreach (int k in new[] { a, b, c })
                {
                    if (nouveau[k] < 0)
                    {
                        nouveau[k] = sommets.Count;
                        sommets.Add(m.MultiplyPoint3x4(v[k]));
                        normales.Add(mn.MultiplyVector(no[k]).normalized);
                        if (relief) { Vector3 t = m.MultiplyVector(ta[k]).normalized; tangentes.Add(new Vector4(t.x, t.y, t.z, miroir ? -ta[k].w : ta[k].w)); }
                        if (uv) uvs.Add(u[k]);
                    }
                    indices.Add(nouveau[k]);
                }
            }
        }
        var mesh = new Mesh { name = nom, indexFormat = sommets.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(sommets);
        mesh.SetNormals(normales);
        if (relief) mesh.SetTangents(tangentes);
        if (uv) mesh.SetUVs(0, uvs);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        MeshUtility.Optimize(mesh);
        var so = new SerializedObject(mesh);
        so.FindProperty("m_IsReadable").boolValue = false;   // pas de copie en mémoire vive sur le casque
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.AddObjectToAsset(mesh, Asset);
        return mesh;
    }
}
