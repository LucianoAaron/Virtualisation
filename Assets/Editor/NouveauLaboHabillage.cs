using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Habillage du labo à l'import de NouveauLabo.fbx (rien à refaire après une réexportation Blender) :
///  - décor de la salle (matériaux "MI_…") : faces doublées. Dans le modèle d'origine ces matériaux sont
///    visibles des deux côtés et plusieurs pans (lambris des piliers, encadrements de porte, morceaux de mur)
///    ont leur face tournée vers l'extérieur ; Unity masque l'arrière des faces, ce qui laissait des trous ;
///  - murs et plafond : plâtre peint (texture + relief) projeté en "boîte", à l'échelle réelle ;
///  - bureaux élèves : plateau en bois clair et corps blanc (matériau dédié BureauLabo).
/// Les UV d'origine des murs ne sont pas faites pour une texture répétée (densités très variables),
/// d'où la projection recalculée ici, en mètres.
/// Les textures sont générées par TexturerTablesEtMurs (menu Virtual Chimie).
/// </summary>
public class NouveauLaboHabillage : AssetPostprocessor
{
    public const string Dossier = "Assets/Materials/Labo";
    public const string TexPlatre = Dossier + "/PlatreMur.png";
    public const string TexPlatreRelief = Dossier + "/PlatreMur_Relief.png";
    public const string TexBureau = Dossier + "/BureauLabo.png";
    public const string MatBureau = Dossier + "/BureauLabo.mat";

    public const float MotifMur = 2.0f;          // m couverts par la texture de plâtre
    const float LargeurMinBureau = 1.2f;         // m : distingue les bureaux des autres objets du même matériau
    const string PrefixeDoubleFace = "MI_";      // matériaux du décor de salle, sans "backface culling" dans Blender

    // Matériau -> teinte appliquée sur la texture de plâtre. Même teinte partout : le mesh des murs
    // contient aussi une partie du plafond, une teinte différente au plafond ferait une démarcation.
    static readonly Color Creme = new Color(0.98f, 0.955f, 0.89f);
    static readonly Dictionary<string, Color> Platres = new Dictionary<string, Color>
    {
        { "MI_PlasterWall", Creme },
        { "MI_PlasterWallClean", Creme },
        { "MI_PlasterWorldAlign", Creme },
        { "MI_PlasterWallClean.001", Creme },
    };
    static readonly string[] MateriauxBureau = { "BASE", "METAL" };

    public override uint GetVersion() => 5;
    public override int GetPostprocessOrder() => 110;   // après NouveauLaboMateriaux

    bool EstLabo => assetPath.StartsWith(NouveauLaboImport.Dossier) && assetPath.EndsWith(".fbx");

    void OnPreprocessMaterialDescription(MaterialDescription description, Material m, AnimationClip[] clips)
    {
        if (!EstLabo || !Platres.TryGetValue(description.materialName, out Color teinte)) return;
        var albedo = Charger<Texture2D>(TexPlatre);
        var relief = Charger<Texture2D>(TexPlatreRelief);
        if (albedo == null || relief == null) return;
        m.SetTexture("_BaseMap", albedo);
        m.SetColor("_BaseColor", teinte);
        m.SetTexture("_BumpMap", relief);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", 0.15f);
    }

    void OnPostprocessModel(GameObject racine)
    {
        if (!EstLabo) return;
        var bureau = Charger<Material>(MatBureau);
        bool texturesPlatre = AssetDatabase.AssetPathToGUID(TexPlatre) != "";
        int murs = 0, bureaux = 0, doubles = 0, trianglesAjoutes = 0;
        var dejaTraites = new HashSet<Mesh>();

        foreach (var mr in racine.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mr.sharedMaterial == null || !dejaTraites.Add(mf.sharedMesh)) continue;
            string nom = mr.sharedMaterial.name;
            Matrix4x4 monde = mf.transform.localToWorldMatrix;
            bool doubleFace = mr.sharedMaterials.Any(m => m != null && m.name.StartsWith(PrefixeDoubleFace));
            bool platre = texturesPlatre && Platres.ContainsKey(nom);
            bool estBureau = false;
            Bounds bb = default;
            if (bureau != null && MateriauxBureau.Contains(nom))
            {
                bb = BornesMonde(mf.sharedMesh, monde);
                estBureau = Mathf.Max(bb.size.x, bb.size.z) >= LargeurMinBureau;
            }
            if (!doubleFace && !platre && !estBureau) continue;

            var d = Lire(mf.sharedMesh);
            if (d == null) continue;
            if (platre) { d = Reprojeter(d, monde, (p, n) => Boite(p, n) / MotifMur); murs++; }
            else if (estBureau) { d = Reprojeter(d, monde, (p, n) => UVBureau(p, n, bb)); bureaux++; }
            if (doubleFace)
            {
                int avant = d.NbTriangles;
                d = DoublerFaces(d);
                trianglesAjoutes += d.NbTriangles - avant;
                doubles++;
            }
            Ecrire(mf.sharedMesh, d);
            if (estBureau) mr.sharedMaterials = Enumerable.Repeat(bureau, mr.sharedMaterials.Length).ToArray();
        }
        Debug.Log($"[NouveauLaboHabillage] {murs} meshes de murs/plafond, {bureaux} bureaux habillés ; " +
                  $"{doubles} meshes du décor en double face (+{trianglesAjoutes} triangles).");
    }

    // ---------------------------------------------------------------- projections

    // Projection "boîte" : on projette chaque face sur le plan perpendiculaire à l'axe dominant de sa normale
    static Vector2 Boite(Vector3 p, Vector3 n)
    {
        Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
        if (a.x >= a.y && a.x >= a.z) return new Vector2(n.x > 0 ? -p.z : p.z, p.y);
        if (a.z >= a.y) return new Vector2(n.z > 0 ? p.x : -p.x, p.y);
        return new Vector2(p.x, p.z);
    }

    // Atlas du bureau : moitié gauche = plateau en bois (fil dans le sens de la longueur), moitié droite = corps blanc
    static Vector2 UVBureau(Vector3 p, Vector3 n, Bounds b)
    {
        bool xLong = b.size.x > b.size.z;
        float largeur01 = Mathf.InverseLerp(xLong ? b.min.z : b.min.x, xLong ? b.max.z : b.max.x, xLong ? p.z : p.x);
        float longueur01 = Mathf.InverseLerp(xLong ? b.min.x : b.min.z, xLong ? b.max.x : b.max.z, xLong ? p.x : p.z);
        bool plateau = n.y > 0.7f && p.y > b.max.y - 0.04f;
        if (plateau) return new Vector2(0.01f + 0.48f * largeur01, 0.01f + 0.98f * longueur01);
        Vector2 q = Boite(p, n);   // corps : légère variation de peinture, sans répétition
        float u = Mathf.Repeat(q.x * 0.5f, 1f), v = Mathf.Repeat(q.y * 0.5f, 1f);
        return new Vector2(0.53f + 0.44f * u, 0.02f + 0.96f * v);
    }

    // Boîte locale du mesh (toujours disponible) transformée dans le repère du modèle
    static Bounds BornesMonde(Mesh mesh, Matrix4x4 monde)
    {
        Bounds l = mesh.bounds;
        var b = new Bounds(monde.MultiplyPoint3x4(l.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(monde.MultiplyPoint3x4(l.center + Vector3.Scale(l.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one)));
        return b;
    }

    // ---------------------------------------------------------------- données de mesh

    class Donnees
    {
        public Vector3[] v, n;
        public Vector4[] t;
        public Vector2[] uv;
        public Color32[] c;
        public int[][] tri;
        public Bounds bornes;
        public int NbTriangles => tri.Sum(x => x.Length) / 3;
    }

    /// <summary>Recalcule les UV par face (sommets dédoublés : chaque face peut avoir sa propre projection).</summary>
    static Donnees Reprojeter(Donnees d, Matrix4x4 monde, Func<Vector3, Vector3, Vector2> uvDe)
    {
        int total = d.tri.Sum(t => t.Length);
        var r = new Donnees
        {
            v = new Vector3[total], n = new Vector3[total], t = new Vector4[total], uv = new Vector2[total],
            c = d.c != null ? new Color32[total] : null, tri = new int[d.tri.Length][], bornes = d.bornes,
        };
        int k = 0;
        for (int s = 0; s < d.tri.Length; s++)
        {
            var t = d.tri[s];
            r.tri[s] = new int[t.Length];
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 la = d.v[t[i]], lb = d.v[t[i + 1]], ld = d.v[t[i + 2]];
                Vector3 a = monde.MultiplyPoint3x4(la), b = monde.MultiplyPoint3x4(lb), e = monde.MultiplyPoint3x4(ld);
                Vector3 normaleMonde = Vector3.Cross(b - a, e - a).normalized;
                Vector3 normaleLocale = Vector3.Cross(lb - la, ld - la).normalized;
                Vector2[] uvs = { uvDe(a, normaleMonde), uvDe(b, normaleMonde), uvDe(e, normaleMonde) };
                Vector4 tangente = Tangente(la, lb, ld, uvs[0], uvs[1], uvs[2]);
                for (int j = 0; j < 3; j++, k++)
                {
                    int src = t[i + j];
                    r.v[k] = d.v[src];
                    r.n[k] = d.n != null ? d.n[src] : normaleLocale;
                    if (r.c != null) r.c[k] = d.c[src];
                    r.uv[k] = uvs[j];
                    Vector3 tg = (Vector3)tangente;
                    tg = (tg - r.n[k] * Vector3.Dot(r.n[k], tg)).normalized;   // orthogonale à la normale du sommet
                    r.t[k] = new Vector4(tg.x, tg.y, tg.z, tangente.w);
                    r.tri[s][i + j] = k;
                }
            }
        }
        return r;
    }

    /// <summary>
    /// Ajoute à chaque face sa jumelle retournée (ordre inversé, normale opposée) : la face est visible et
    /// correctement éclairée des deux côtés. La tangente garde sa direction, son sens (w) s'inverse.
    /// </summary>
    static Donnees DoublerFaces(Donnees d)
    {
        int nv = d.v.Length;
        var r = new Donnees
        {
            v = d.v.Concat(d.v).ToArray(),
            n = d.n.Concat(d.n.Select(x => -x)).ToArray(),
            t = d.t?.Concat(d.t.Select(x => new Vector4(x.x, x.y, x.z, -x.w))).ToArray(),
            uv = d.uv?.Concat(d.uv).ToArray(),
            c = d.c?.Concat(d.c).ToArray(),
            tri = new int[d.tri.Length][],
            bornes = d.bornes,
        };
        for (int s = 0; s < d.tri.Length; s++)
        {
            var t = d.tri[s];
            var dbl = new int[t.Length * 2];
            Array.Copy(t, dbl, t.Length);
            for (int i = 0; i < t.Length; i += 3)
            {
                dbl[t.Length + i] = t[i] + nv;
                dbl[t.Length + i + 1] = t[i + 2] + nv;
                dbl[t.Length + i + 2] = t[i + 1] + nv;
            }
            r.tri[s] = dbl;
        }
        return r;
    }

    // Tangente d'un triangle (direction des u croissants), w = sens de la bitangente
    static Vector4 Tangente(Vector3 a, Vector3 b, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud)
    {
        Vector3 e1 = b - a, e2 = d - a;
        Vector2 t1 = ub - ua, t2 = ud - ua;
        float det = t1.x * t2.y - t2.x * t1.y;
        if (Mathf.Abs(det) < 1e-12f) return new Vector4(1, 0, 0, 1);
        float r = 1f / det;
        Vector3 tg = (e1 * t2.y - e2 * t1.y) * r;
        Vector3 bt = (e2 * t1.x - e1 * t2.x) * r;
        Vector3 nf = Vector3.Cross(e1, e2);
        float wSens = Vector3.Dot(Vector3.Cross(nf, tg), bt) < 0f ? -1f : 1f;
        return new Vector4(tg.x, tg.y, tg.z, wSens);
    }

    // Lecture via MeshData : les meshes importés sans Read/Write refusent mesh.triangles pendant l'import
    static Donnees Lire(Mesh mesh)
    {
        try
        {
            using (var tableau = Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var m = tableau[0];
                int nb = m.vertexCount;
                var d = new Donnees { bornes = mesh.bounds, tri = new int[m.subMeshCount][] };
                using (var a = new NativeArray<Vector3>(nb, Allocator.Temp)) { m.GetVertices(a); d.v = a.ToArray(); }
                if (m.HasVertexAttribute(VertexAttribute.Normal))
                    using (var a = new NativeArray<Vector3>(nb, Allocator.Temp)) { m.GetNormals(a); d.n = a.ToArray(); }
                if (m.HasVertexAttribute(VertexAttribute.Tangent))
                    using (var a = new NativeArray<Vector4>(nb, Allocator.Temp)) { m.GetTangents(a); d.t = a.ToArray(); }
                if (m.HasVertexAttribute(VertexAttribute.TexCoord0))
                    using (var a = new NativeArray<Vector2>(nb, Allocator.Temp)) { m.GetUVs(0, a); d.uv = a.ToArray(); }
                if (m.HasVertexAttribute(VertexAttribute.Color))
                    using (var a = new NativeArray<Color32>(nb, Allocator.Temp)) { m.GetColors(a); d.c = a.ToArray(); }
                for (int s = 0; s < m.subMeshCount; s++)
                    using (var a = new NativeArray<int>(m.GetSubMesh(s).indexCount, Allocator.Temp)) { m.GetIndices(a, s); d.tri[s] = a.ToArray(); }
                if (nb == 0 || d.n == null || d.tri.Sum(x => x.Length) == 0) return null;   // jamais de mesh vide
                return d;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[NouveauLaboHabillage] Lecture impossible de '{mesh.name}' : {e.Message}");
            return null;
        }
    }

    // Écriture via MeshData (mesh.SetTriangles est refusé lui aussi sans Read/Write)
    static void Ecrire(Mesh mesh, Donnees d)
    {
        int nb = d.v.Length;
        var tableau = Mesh.AllocateWritableMeshData(1);
        var w = tableau[0];
        var attributs = new List<VertexAttributeDescriptor>
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 1),
        };
        int flux = 2;
        int fluxT = d.t != null ? flux++ : -1, fluxUV = d.uv != null ? flux++ : -1, fluxC = d.c != null ? flux++ : -1;
        if (fluxT >= 0) attributs.Add(new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4, fluxT));
        if (fluxUV >= 0) attributs.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, fluxUV));
        if (fluxC >= 0) attributs.Add(new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, fluxC));
        w.SetVertexBufferParams(nb, attributs.ToArray());
        w.GetVertexData<Vector3>(0).CopyFrom(d.v);
        w.GetVertexData<Vector3>(1).CopyFrom(d.n);
        if (fluxT >= 0) w.GetVertexData<Vector4>(fluxT).CopyFrom(d.t);
        if (fluxUV >= 0) w.GetVertexData<Vector2>(fluxUV).CopyFrom(d.uv);
        if (fluxC >= 0) w.GetVertexData<Color32>(fluxC).CopyFrom(d.c);

        int totalIndices = d.tri.Sum(t => t.Length);
        bool grand = nb > 65535;
        w.SetIndexBufferParams(totalIndices, grand ? IndexFormat.UInt32 : IndexFormat.UInt16);
        int k = 0;
        if (grand) { var idx = w.GetIndexData<int>(); foreach (var t in d.tri) foreach (int i in t) idx[k++] = i; }
        else { var idx = w.GetIndexData<ushort>(); foreach (var t in d.tri) foreach (int i in t) idx[k++] = (ushort)i; }

        w.subMeshCount = d.tri.Length;
        int debut = 0;
        for (int s = 0; s < d.tri.Length; s++)
        {
            int nbIdx = d.tri[s].Length;
            int min = nbIdx > 0 ? d.tri[s].Min() : 0, max = nbIdx > 0 ? d.tri[s].Max() : 0;
            w.SetSubMesh(s, new SubMeshDescriptor(debut, nbIdx) { bounds = d.bornes, firstVertex = min, vertexCount = max - min + 1 },
                MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            debut += nbIdx;
        }
        Mesh.ApplyAndDisposeWritableMeshData(tableau, mesh, MeshUpdateFlags.DontRecalculateBounds);
        mesh.bounds = d.bornes;               // positions inchangées : mêmes bornes
    }

    T Charger<T>(string chemin) where T : UnityEngine.Object
    {
        if (AssetDatabase.AssetPathToGUID(chemin) == "") return null;
        context.DependsOnArtifact(chemin);
        return AssetDatabase.LoadAssetAtPath<T>(chemin);
    }
}
