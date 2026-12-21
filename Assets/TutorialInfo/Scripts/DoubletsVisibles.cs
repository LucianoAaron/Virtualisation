using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Représentation de Lewis dans l'espace : chaque doublet non liant d'un atome engagé dans une molécule est dessiné
/// par deux petits points roses, placés là où le doublet se trouve vraiment (méthode VSEPR) : à l'opposé des
/// liaisons. On voit ainsi pourquoi l'eau est coudée (2 doublets sur l'oxygène) et l'ammoniac pyramidal (1 doublet).
/// Un seul maillage et un seul matériau pour tous les doublets (peu coûteux sur Quest).
/// </summary>
[DefaultExecutionOrder(100)]   // après la mise en forme des molécules (LateUpdate de CovalentBondSystem)
public class DoubletsVisibles : MonoBehaviour
{
    public static DoubletsVisibles Instance { get; private set; }

    const float Ecart = 0.034f;          // m entre les deux électrons d'un doublet
    const float RayonPoint = 0.0125f;    // m
    static readonly Color Couleur = new Color(1f, 0.35f, 0.75f);

    CovalentBondSystem covalent;
    Mesh maillage;
    Material materiau;
    readonly List<Transform> reserve = new List<Transform>();
    int utilises;

    // Pour les tests : atome -> directions (monde) de ses doublets affichés
    readonly Dictionary<AtomController, List<Vector3>> affiches = new Dictionary<AtomController, List<Vector3>>();
    public IReadOnlyDictionary<AtomController, List<Vector3>> Affiches => affiches;
    public int NombreAffiches => utilises;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        if (Instance != null || Object.FindObjectOfType<CovalentBondSystem>() == null) return;
        new GameObject("DoubletsNonLiants").AddComponent<DoubletsVisibles>();
    }

    void Awake()
    {
        Instance = this;
        maillage = CreerMaillage();
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        materiau = new Material(shader) { name = "Doublet non liant", enableInstancing = true };
        if (materiau.HasProperty("_BaseColor")) materiau.SetColor("_BaseColor", Couleur);
        if (materiau.HasProperty("_Color")) materiau.SetColor("_Color", Couleur);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (maillage != null) Destroy(maillage);
        if (materiau != null) Destroy(materiau);
    }

    readonly List<Vector3> directions = new List<Vector3>(4);

    void LateUpdate()
    {
        utilises = 0;
        foreach (var l in affiches.Values) l.Clear();
        if (covalent == null) covalent = FindObjectOfType<CovalentBondSystem>();
        bool masquer = covalent == null || (MenuManager.Instance != null && MenuManager.Instance.EnPause);
        if (!masquer)
        {
            var cam = Camera.main;
            foreach (var m in covalent.Molecules)
                foreach (var a in m.atoms) Dessiner(m, a, cam);
            foreach (var a in ReactionsChimiques.IonsSeuls) Dessiner(null, a, cam);   // Cl⁻ : 4 doublets autour de l'ion
        }
        for (int i = utilises; i < reserve.Count; i++)
            if (reserve[i].gameObject.activeSelf) reserve[i].gameObject.SetActive(false);
        // Les atomes détruits disparaissent du dictionnaire
        if (affiches.Count > 0 && Time.frameCount % 120 == 0)
        {
            var morts = new List<AtomController>();
            foreach (var kv in affiches) if (kv.Key == null) morts.Add(kv.Key);
            foreach (var x in morts) affiches.Remove(x);
        }
    }

    void Dessiner(Molecule m, AtomController a, Camera cam)
    {
        if (a == null || !a.gameObject.activeInHierarchy) return;
        if (!Directions(m, a, directions)) return;
        if (!affiches.TryGetValue(a, out var liste)) affiches[a] = liste = new List<Vector3>(4);
        float r = a.GetComponent<AtomeVR>() is AtomeVR vr ? vr.RayonVisuel : 0.12f;
        Vector3 noyau = a.GetNoyauPosition();
        foreach (var p in directions)
        {
            liste.Add(p);
            Placer(Suivant(), noyau + p * r, p, cam);
        }
    }

    static readonly List<Vector3> liaisonsTemp = new List<Vector3>(4);

    /// <summary>Nombre de doublets non liants d'un atome, en tenant compte de sa charge (N⁺ de NH₄⁺ : 0 ; Cl⁻ : 4).</summary>
    public static int Nombre(AtomController a) =>
        a == null ? 0 : GeometrieMolecule.DoubletsNonLiants(CovalentBondSystem.ElementDeAtome(a), a.liaisonsActives + ReactionsChimiques.Charge(a));

    /// <summary>Directions (monde) des doublets non liants d'un atome dans sa molécule (null : atome seul). Faux s'il n'en a pas.</summary>
    public static bool Directions(Molecule m, AtomController a, List<Vector3> sortie)
    {
        sortie.Clear();
        liaisonsTemp.Clear();
        Vector3 noyau = a.GetNoyauPosition();
        if (m != null)
            foreach (var b in m.bonds)
            {
                if (!b.estFormee || b.atome1 == null || b.atome2 == null) continue;
                var autre = b.atome1 == a ? b.atome2 : b.atome2 == a ? b.atome1 : null;
                if (autre == null) continue;
                Vector3 d = autre.GetNoyauPosition() - noyau;
                if (d.sqrMagnitude > 1e-6f) liaisonsTemp.Add(d.normalized);
            }
        int k = liaisonsTemp.Count, n = Nombre(a);
        if (n == 0 || k + n > 4 || (k == 0 && ReactionsChimiques.Charge(a) == 0)) return false;
        CalculerDirections(liaisonsTemp, n, m != null ? VoisinDeReference(m, a) : Vector3.up, sortie);
        return sortie.Count > 0;
    }

    static readonly Vector3[] Tetraedre =
    {
        new Vector3(0f, 1f, 0f), new Vector3(0.943f, -0.333f, 0f), new Vector3(-0.471f, -0.333f, 0.816f), new Vector3(-0.471f, -0.333f, -0.816f),
    };

    /// <summary>
    /// Directions des doublets d'un atome selon ses liaisons (vecteurs unitaires) : ils occupent les sommets libres
    /// du tétraèdre (4 directions) ou du triangle (3 directions, un voisin et deux doublets d'un O doublement lié…).
    /// </summary>
    public static void CalculerDirections(List<Vector3> b, int n, Vector3 reference, List<Vector3> sortie)
    {
        sortie.Clear();
        int k = b.Count;
        if (k == 0)
        {
            // Ion seul (Cl⁻) : ses doublets aux sommets d'un tétraèdre
            for (int i = 0; i < n && i < 4; i++) sortie.Add(Tetraedre[i]);
            return;
        }
        Vector3 somme = Vector3.zero;
        foreach (var v in b) somme += v;
        if (n == 1)
        {
            // 1 doublet : à l'opposé de la somme des liaisons (NH₃ : au sommet de la pyramide)
            Vector3 p = -somme;
            if (p.sqrMagnitude < 1e-4f) p = Perpendiculaire(b[0], reference);
            sortie.Add(p.normalized);
            return;
        }
        if (k == 1)
        {
            Vector3 u = Perpendiculaire(b[0], reference);
            Vector3 w = Vector3.Cross(b[0], u);
            if (n == 2)
            {
                // 3 directions (O de C=O) : à 120° de la liaison, dans le plan du voisin
                sortie.Add((-0.5f * b[0] + 0.866f * u).normalized);
                sortie.Add((-0.5f * b[0] - 0.866f * u).normalized);
            }
            else
            {
                // 4 directions (Cl de HCl) : cône à 109,5° autour de la liaison
                float c = Mathf.Cos(109.47f * Mathf.Deg2Rad), s = Mathf.Sin(109.47f * Mathf.Deg2Rad);
                for (int i = 0; i < n; i++)
                {
                    float phi = i * 2f * Mathf.PI / n;
                    sortie.Add((b[0] * c + s * (u * Mathf.Cos(phi) + w * Mathf.Sin(phi))).normalized);
                }
            }
            return;
        }
        // k == 2, n == 2 (H₂O) : dans le plan perpendiculaire à celui des liaisons, demi-angle 54,7°
        Vector3 bis = -somme;
        bis = bis.sqrMagnitude < 1e-4f ? Perpendiculaire(b[0], reference) : bis.normalized;
        Vector3 normale = Vector3.Cross(b[0], b[1]);
        normale = normale.sqrMagnitude < 1e-6f ? Vector3.Cross(bis, b[0]).normalized : normale.normalized;
        float a = 54.74f * Mathf.Deg2Rad;
        sortie.Add((bis * Mathf.Cos(a) + normale * Mathf.Sin(a)).normalized);
        sortie.Add((bis * Mathf.Cos(a) - normale * Mathf.Sin(a)).normalized);
    }

    /// <summary>Vecteur unitaire perpendiculaire à v, choisi du côté de la référence (sinon vers le haut).</summary>
    static Vector3 Perpendiculaire(Vector3 v, Vector3 reference)
    {
        Vector3 u = Vector3.ProjectOnPlane(reference, v);
        if (u.sqrMagnitude < 1e-4f) u = Vector3.ProjectOnPlane(Vector3.up, v);
        if (u.sqrMagnitude < 1e-4f) u = Vector3.ProjectOnPlane(Vector3.forward, v);
        return u.normalized;
    }

    /// <summary>
    /// Pour un atome à une seule liaison : direction vers un autre voisin de son voisin (les doublets de l'O de CO₂
    /// se placent dans un plan cohérent), sinon vers le haut.
    /// </summary>
    static Vector3 VoisinDeReference(Molecule m, AtomController a)
    {
        AtomController voisin = null;
        foreach (var b in m.bonds)
            if (b.estFormee && (b.atome1 == a || b.atome2 == a)) { voisin = b.atome1 == a ? b.atome2 : b.atome1; break; }
        if (voisin == null) return Vector3.up;
        foreach (var b in m.bonds)
        {
            if (!b.estFormee || b.atome1 == null || b.atome2 == null) continue;
            var x = b.atome1 == voisin ? b.atome2 : b.atome2 == voisin ? b.atome1 : null;
            if (x != null && x != a) return x.GetNoyauPosition() - voisin.GetNoyauPosition();
        }
        return Vector3.up;
    }

    Transform Suivant()
    {
        if (utilises == reserve.Count)
        {
            var g = new GameObject("Doublet");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = maillage;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = materiau;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            reserve.Add(g.transform);
        }
        var t = reserve[utilises++];
        if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        return t;
    }

    // Les deux points côte à côte, alignés perpendiculairement au regard (on les distingue toujours)
    static void Placer(Transform t, Vector3 position, Vector3 direction, Camera cam)
    {
        t.position = position;
        Vector3 versCam = cam != null ? cam.transform.position - position : Vector3.back;
        Vector3 x = Vector3.Cross(direction, versCam);
        if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(direction, Vector3.up);
        if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(direction, Vector3.right);
        t.rotation = Quaternion.LookRotation(direction, Vector3.Cross(direction, x.normalized));
        // LookRotation : Z = direction, Y = direction × x, donc X local = x (l'axe des deux points)
    }

    // Deux petites sphères basse résolution sur l'axe X local
    static Mesh CreerMaillage()
    {
        const int anneaux = 5, secteurs = 8;
        var sommets = new List<Vector3>();
        var triangles = new List<int>();
        foreach (float cx in new[] { -Ecart / 2f, Ecart / 2f })
        {
            int base0 = sommets.Count;
            for (int i = 0; i <= anneaux; i++)
            {
                float th = Mathf.PI * i / anneaux;
                for (int j = 0; j <= secteurs; j++)
                {
                    float ph = 2f * Mathf.PI * j / secteurs;
                    sommets.Add(new Vector3(cx, 0f, 0f) + RayonPoint * new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            }
            for (int i = 0; i < anneaux; i++)
                for (int j = 0; j < secteurs; j++)
                {
                    int a = base0 + i * (secteurs + 1) + j, b = a + secteurs + 1;
                    triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
        }
        var m = new Mesh { name = "Doublet" };
        m.SetVertices(sommets);
        m.SetTriangles(triangles, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
