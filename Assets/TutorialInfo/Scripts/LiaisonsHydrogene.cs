using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Mode « liaison hydrogène ». L'élève fait apparaître des atomes (H, O, N, F) et construit lui-même ses molécules
/// (liaisons covalentes, comme dans le mode covalent) ; une molécule complète se déplace d'un bloc.
/// Une liaison hydrogène apparaît en pointillés quand un H lié à O, N ou F (charge partielle δ+) s'approche
/// d'un O, N ou F d'une AUTRE molécule (δ−, doublets non liants) : c'est une attraction entre molécules.
/// </summary>
public class LiaisonsHydrogene : MonoBehaviour
{
    const float DistanceFormation = 0.65f;   // m entre le H et l'atome accepteur (une liaison covalente se forme à 0,5 m)
    const float DistanceRupture = 0.95f;
    const int PointsParLiaison = 7;

    static LiaisonsHydrogene instance;

    class LiaisonH
    {
        public AtomController h, porteur, accepteur;
        public readonly List<Transform> points = new List<Transform>();
    }

    readonly List<LiaisonH> liaisons = new List<LiaisonH>();
    CovalentBondSystem covalent;
    Material matPoints;

    public static int NombreLiaisons => instance != null ? instance.liaisons.Count : 0;

    /// <summary>Vrai si le jeu est en mode liaison hydrogène.</summary>
    public static bool ModeActif =>
        MenuManager.Instance != null &&
        MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.Bonding_AtomSelection &&
        MenuManager.Instance.GetCurrentBondType() == MenuManager.EBondType.Hydrogen;

    /// <summary>Met en route la détection (appelé quand on choisit le mode liaison hydrogène).</summary>
    public static void Activer()
    {
        if (instance != null) return;
        instance = new GameObject("LiaisonsHydrogene").AddComponent<LiaisonsHydrogene>();
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        instance.matPoints = new Material(lit) { color = new Color(0.3f, 0.85f, 1f) };
        instance.matPoints.SetColor("_BaseColor", instance.matPoints.color);
    }

    /// <summary>Efface les liaisons hydrogène (nettoyage de la scène).</summary>
    public static void ToutEffacer()
    {
        if (instance == null || instance.liaisons.Count == 0) return;
        foreach (var l in instance.liaisons.ToList()) instance.Rompre(l, false);
    }

    static int Capacite(ElementChimique x) => x.Symbole == "O" ? 2 : x.Symbole == "N" ? 1 : 3;   // doublets non liants disponibles

    void Update()
    {
        if (!ModeActif) { ToutEffacer(); return; }
        if (covalent == null) covalent = FindObjectOfType<CovalentBondSystem>();
        if (covalent == null) return;

        var donneurs = covalent.HydrogenesPolarises();
        var accepteurs = covalent.AtomesAccepteurs();

        // Rupture : molécules éloignées, ou structure changée (H détaché, même molécule…)
        foreach (var l in liaisons.ToList())
        {
            bool valide = l.h != null && l.accepteur != null && donneurs.Any(d => d.h == l.h && d.porteur == l.porteur) &&
                          covalent.MoleculeDe(l.h) != covalent.MoleculeDe(l.accepteur);
            if (!valide || Vector3.Distance(l.h.GetNoyauPosition(), l.accepteur.GetNoyauPosition()) > DistanceRupture)
                Rompre(l, valide);
        }

        // Formation : un H δ+ libre près d'un O/N/F d'une autre molécule
        foreach (var (h, porteur) in donneurs)
        {
            if (liaisons.Any(l => l.h == h)) continue;
            var molH = covalent.MoleculeDe(h);
            foreach (var x in accepteurs)
            {
                if (covalent.MoleculeDe(x) == molH) continue;
                if (liaisons.Count(l => l.accepteur == x) >= Capacite(CovalentBondSystem.ElementDeAtome(x))) continue;
                if (Vector3.Distance(h.GetNoyauPosition(), x.GetNoyauPosition()) > DistanceFormation) continue;
                Former(h, porteur, x);
                break;
            }
        }

        foreach (var l in liaisons) PlacerPoints(l);
    }

    void Former(AtomController h, AtomController porteur, AtomController accepteur)
    {
        var l = new LiaisonH { h = h, porteur = porteur, accepteur = accepteur };
        for (int i = 0; i < PointsParLiaison; i++)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            p.name = "PointLiaisonH";
            DestroyImmediate(p.GetComponent<Collider>());
            p.GetComponent<Renderer>().sharedMaterial = matPoints;
            p.transform.localScale = Vector3.one * 0.022f;
            l.points.Add(p.transform);
        }
        liaisons.Add(l);
        PlacerPoints(l);

        Vector3 milieu = (h.GetNoyauPosition() + accepteur.GetNoyauPosition()) / 2f;
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.LiaisonHydrogene, milieu, h.gameObject, accepteur.gameObject);
        var (formuleA, _) = CovalentBondSystem.FormuleDe(covalent.MoleculeDe(h));
        var (formuleB, _) = CovalentBondSystem.FormuleDe(covalent.MoleculeDe(accepteur));
        ExplicationLiaison.Afficher(ExplicationsChimie.Hydrogene(
            CovalentBondSystem.ElementDeAtome(porteur), formuleA, CovalentBondSystem.ElementDeAtome(accepteur), formuleB), milieu);
    }

    void Rompre(LiaisonH l, bool avecSon)
    {
        if (avecSon && l.h != null && l.accepteur != null)
            RetourSensoriel.Jouer(RetourSensoriel.Evenement.Rupture, (l.h.GetNoyauPosition() + l.accepteur.GetNoyauPosition()) / 2f,
                l.h.gameObject, l.accepteur.gameObject);
        foreach (var p in l.points) if (p != null) Destroy(p.gameObject);
        liaisons.Remove(l);
    }

    // Pointillés entre le H et l'atome accepteur, en laissant libre la surface des atomes
    void PlacerPoints(LiaisonH l)
    {
        if (l.h == null || l.accepteur == null) return;
        Vector3 a = l.h.GetNoyauPosition(), b = l.accepteur.GetNoyauPosition();
        for (int i = 0; i < l.points.Count; i++)
            l.points[i].position = Vector3.Lerp(a, b, 0.2f + 0.6f * i / (l.points.Count - 1));
    }
}
