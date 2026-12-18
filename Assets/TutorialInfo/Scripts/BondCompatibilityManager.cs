using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Quels éléments peuvent former quel type de liaison, et clignotement des cases correspondantes du tableau.
/// Les règles sont déduites de la fiche des éléments (ElementsChimiques) au lieu d'une liste écrite à la main
/// dont les noms ne correspondaient pas toujours aux cases du tableau :
///  - covalente : non-métaux et métalloïdes (simple dès 1 liaison possible, double dès 2, triple dès 3) ;
///  - ionique : ions du programme (ElementsChimiques.IonsDuProgramme) qui trouvent un partenaire de charge
///    opposée avec Δχ ≥ 1,7 (même seuil que IonAtomController) ;
///  - hydrogène : H, N, O, F — on construit H₂O, NH₃ ou HF, puis on approche deux molécules (voir LiaisonsHydrogene).
/// </summary>
public class BondCompatibilityManager : MonoBehaviour
{
    public static BondCompatibilityManager Instance;

    const float SeuilIonique = 1.7f;
    // Mode liaison hydrogène : on construit des molécules avec H et un atome très électronégatif (H₂O, NH₃, HF)
    static readonly HashSet<string> LiaisonHydrogene = new HashSet<string> { "H", "N", "O", "F" };

    private Dictionary<int, List<BondSelectionUI.BondType>> compatibilites;

    void Awake()
    {
        Instance = this;
        Initialiser();
    }

    void Initialiser()
    {
        compatibilites = new Dictionary<int, List<BondSelectionUI.BondType>>();
        var ioniques = ElementsChimiques.Tous.Where(e => e.IoniqueEnCours).ToList();
        foreach (var e in ElementsChimiques.Tous)
        {
            var types = new List<BondSelectionUI.BondType>();
            if (e.ValenceCovalente >= 1) types.Add(BondSelectionUI.BondType.Simple);
            if (e.ValenceCovalente >= 2) types.Add(BondSelectionUI.BondType.Double);
            if (e.ValenceCovalente >= 3) types.Add(BondSelectionUI.BondType.Triple);
            if (e.IoniqueEnCours && ioniques.Any(p => p.Cation != e.Cation &&
                                               Mathf.Abs(p.Electronegativite - e.Electronegativite) >= SeuilIonique))
                types.Add(BondSelectionUI.BondType.Ionic);
            if (LiaisonHydrogene.Contains(e.Symbole)) types.Add(BondSelectionUI.BondType.Hydrogen);
            compatibilites[e.Z] = types;
        }
        Debug.Log($"Compatibilités de liaisons déduites de la fiche des éléments : " +
                  $"{compatibilites.Count(k => k.Value.Contains(BondSelectionUI.BondType.Simple))} covalents, " +
                  $"{compatibilites.Count(k => k.Value.Contains(BondSelectionUI.BondType.Ionic))} ioniques");
    }

    /// <summary>Types de liaisons possibles pour un élément (nom de case, nom français/anglais ou symbole).</summary>
    public List<BondSelectionUI.BondType> GetCompatibleBonds(string elementName)
    {
        if (compatibilites == null) Initialiser();
        var e = ElementsChimiques.Trouver(elementName);
        if (e != null && compatibilites.TryGetValue(e.Z, out var types)) return types;
        return new List<BondSelectionUI.BondType>();
    }

    /// <summary>Noms français des éléments compatibles avec un type de liaison.</summary>
    public List<string> GetElementsForBondType(BondSelectionUI.BondType bondType)
    {
        if (compatibilites == null) Initialiser();
        return compatibilites.Where(k => k.Value.Contains(bondType)).Select(k => ElementsChimiques.ParZ(k.Key).Nom).ToList();
    }

    public bool IsCompatible(string elementName, BondSelectionUI.BondType bondType) =>
        GetCompatibleBonds(elementName).Contains(bondType);

    /// <summary>Fait clignoter les cases du tableau compatibles avec une liaison.</summary>
    public void HighlightCompatibleAtoms(BondSelectionUI.BondType bondType) =>
        FaireClignoter(nom => IsCompatible(nom, bondType), bondType.ToString());

    /// <summary>Liaison covalente : cases compatibles avec une liaison simple, double ou triple.</summary>
    public void HighlightCovalentCompatibleAtoms() =>
        FaireClignoter(nom => IsCompatible(nom, BondSelectionUI.BondType.Simple), "covalente");

    /// <summary>Fait clignoter seulement ces éléments (symboles ou noms) : utilisé par les défis.</summary>
    public void HighlightElements(IEnumerable<string> elements)
    {
        var voulus = new HashSet<int>(elements.Select(ElementsChimiques.Trouver).Where(e => e != null).Select(e => e.Z));
        FaireClignoter(nom => ElementsChimiques.Trouver(nom) is ElementChimique e && voulus.Contains(e.Z), "défi");
    }

    void FaireClignoter(System.Func<string, bool> compatible, string libelle)
    {
        var cases = FindObjectsByType<AtomClickable>(FindObjectsSortMode.None);
        if (ElementHighlighter.Instance != null)
            ElementHighlighter.Instance.StopAllBlinking(cases.ToList());

        int n = 0;
        foreach (AtomClickable c in cases)
        {
            if (c.isInScene) continue;   // seulement les cases du tableau, pas les atomes déjà apparus
            if (!compatible(c.elementName)) continue;
            if (!Defis.Actif && !Enseignant.ElementAutorise(c.elementName)) continue;   // case retirée par l'enseignant
            c.StartHighlight();
            n++;
        }
        Debug.Log($"Liaison {libelle} : {n} case(s) du tableau clignotent.");
    }

    /// <summary>Arrête tous les clignotements.</summary>
    public void StopAllHighlighting()
    {
        if (ElementHighlighter.Instance != null)
            ElementHighlighter.Instance.StopAllBlinking(FindObjectsByType<AtomClickable>(FindObjectsSortMode.None).ToList());
        Debug.Log("Tous les clignotements arrêtés");
    }
}
