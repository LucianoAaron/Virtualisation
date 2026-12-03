using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Fiche d'identité affichée à côté de l'atome en mode visualisation : symbole, nom, numéro atomique, masse,
/// famille, position dans le tableau, configuration électronique, électrons de valence, électronégativité,
/// liaisons et ions courants, état à 25 °C. Construite au premier usage (aucun objet à placer dans la scène).
/// </summary>
public class FicheElement : MonoBehaviour
{
    static FicheElement instance;
    PanneauFlottant panneau;
    Transform cible;

    /// <summary>Élément actuellement affiché (null si la fiche est masquée).</summary>
    public static ElementChimique Affiche { get; private set; }
    public static Transform Racine => instance != null && instance.gameObject.activeSelf ? instance.transform : null;
    public static float DernierRecouvrement => instance != null ? instance.panneau.DernierRecouvrement : 0f;
    /// <summary>Texte de la fiche affichée (pour les tests).</summary>
    public static string TexteFiche => instance != null ? instance.panneau.TexteCorps : null;

    public static void Afficher(ElementChimique e, Transform atome)
    {
        if (e == null || atome == null) { Masquer(); return; }
        if (instance == null)
        {
            var p = PanneauFlottant.Creer("FicheElement", 0.76f, 0.37f);
            instance = p.gameObject.AddComponent<FicheElement>();
            instance.panneau = p;
        }
        instance.Remplir(e);
        instance.cible = atome;
        var vr = atome.GetComponentInParent<AtomeVR>();
        instance.panneau.Placer(atome.position, vr != null ? vr.RayonVisuel : 0.12f);
        instance.gameObject.SetActive(true);
        Affiche = e;
        MontrerSurTableau(e);
    }

    public static void Masquer()
    {
        Affiche = null;
        if (instance != null) instance.gameObject.SetActive(false);
        CacherSurTableau();
    }

    // ---------- Sur le tableau : case encadrée, partenaires qui clignotent ----------

    public static readonly Color CouleurCovalente = new Color(0.25f, 0.9f, 0.35f);   // vert
    public static readonly Color CouleurIonique = new Color(1f, 0.3f, 0.75f);        // rose vif (l'orange se perdait sur les cases orange des alcalins)
    static readonly Color CouleurCadre = new Color(1f, 0.85f, 0.2f);                 // jaune

    static Transform cadre;
    // Cadres des cases partenaires, réutilisés d'un élément à l'autre : (cadre, case, couleur)
    static readonly List<(Transform cadre, AtomClickable cas, Color couleur)> cadresPartenaires = new List<(Transform, AtomClickable, Color)>();
    static readonly List<Transform> reserve = new List<Transform>();
    static readonly Dictionary<Color, Material> materiaux = new Dictionary<Color, Material>();
    const float PeriodeClignotement = 0.5f;   // s allumé, puis s éteint

    /// <summary>Case encadrée sur le tableau (null si aucune) — pour les tests.</summary>
    public static Transform Cadre => cadre != null && cadre.gameObject.activeSelf ? cadre : null;

    /// <summary>Couleur du cadre clignotant d'une case partenaire (null si elle n'en a pas) — pour les tests.</summary>
    public static Color? CouleurPartenaire(AtomClickable c)
    {
        foreach (var p in cadresPartenaires) if (p.cas == c) return p.couleur;
        return null;
    }
    public static int NombrePartenairesAffiches => cadresPartenaires.Count;

    /// <summary>
    /// Éléments avec qui celui-ci peut se lier dans le jeu (mêmes règles que les liaisons) :
    /// covalente entre éléments qui forment des liaisons covalentes (non-métaux, métalloïdes ; le xénon seulement avec F et O),
    /// ionique entre un ion du programme et un ion de charge opposée assez différent en électronégativité.
    /// </summary>
    public static (List<ElementChimique> covalents, List<ElementChimique> ioniques) Partenaires(ElementChimique e)
    {
        var covalents = new List<ElementChimique>();
        var ioniques = new List<ElementChimique>();
        bool Xe(ElementChimique x) => x.Symbole == "Xe";
        bool FouO(ElementChimique x) => x.Symbole == "F" || x.Symbole == "O";
        if (e.ValenceCovalente > 0)
            covalents = ElementsChimiques.Tous.Where(x => x.ValenceCovalente > 0 && (Xe(e) ? FouO(x) : !Xe(x) || FouO(e))).ToList();
        if (e.IoniqueEnCours)
            ioniques = ElementsChimiques.Tous.Where(x => x.IoniqueEnCours && x.Cation != e.Cation &&
                Mathf.Abs(x.Electronegativite - e.Electronegativite) >= IonAtomController.EcartMinimal).ToList();
        return (covalents, ioniques);
    }

    // Les cadres ne teintent pas la case : sa couleur de famille reste lisible et le vert / l'orange restent nets
    // (un teintage se multipliait avec la couleur de la case et brouillait les deux couleurs).
    static void MontrerSurTableau(ElementChimique e)
    {
        CacherSurTableau();
        var (covalents, ioniques) = Partenaires(e);
        // Les cases du tableau (pas les atomes apparus, rangés sous l'AtomManager)
        foreach (var c in FindObjectsByType<AtomClickable>(FindObjectsSortMode.None))
        {
            if (c.isInScene || c.transform.parent == null || c.transform.parent.GetComponent<AtomManager>() != null) continue;
            var x = ElementsChimiques.Trouver(c.elementName);
            if (x == null) continue;
            if (x == e)
            {
                if (cadre == null) cadre = CreerCadre("CadreSelection", CouleurCadre);
                PlacerCadre(cadre, c, 0.025f);
                cadre.gameObject.SetActive(true);
                continue;
            }
            Color? couleur = covalents.Contains(x) ? CouleurCovalente : ioniques.Contains(x) ? CouleurIonique : (Color?)null;
            if (couleur == null) continue;
            Transform t;
            if (reserve.Count > 0) { t = reserve[reserve.Count - 1]; reserve.RemoveAt(reserve.Count - 1); }
            else t = CreerCadre("CadrePartenaire", couleur.Value);
            Colorer(t, couleur.Value);
            PlacerCadre(t, c, 0.015f);
            t.gameObject.SetActive(true);
            cadresPartenaires.Add((t, c, couleur.Value));
        }
    }

    static void CacherSurTableau()
    {
        foreach (var p in cadresPartenaires)
            if (p.cadre != null) { p.cadre.gameObject.SetActive(false); reserve.Add(p.cadre); }
        cadresPartenaires.Clear();
        if (cadre != null) cadre.gameObject.SetActive(false);
    }

    static Material Materiau(Color couleur)
    {
        if (materiaux.TryGetValue(couleur, out var m) && m != null) return m;
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(lit) { color = couleur };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", couleur);
        return materiaux[couleur] = m;
    }

    static Transform CreerCadre(string nom, Color couleur)
    {
        var t = new GameObject(nom).transform;
        for (int i = 0; i < 4; i++)
        {
            var barre = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barre.name = "Barre";
            DestroyImmediate(barre.GetComponent<Collider>());   // ne doit pas gêner les rayons vers la case
            barre.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            barre.transform.SetParent(t, false);
        }
        Colorer(t, couleur);
        return t;
    }

    static void Colorer(Transform t, Color couleur)
    {
        var m = Materiau(couleur);
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = m;
    }

    /// <summary>Place un cadre autour de la case, juste devant elle (côté joueur).</summary>
    static void PlacerCadre(Transform t, AtomClickable c, float epaisseur)
    {
        var r = c.elementRenderer != null ? c.elementRenderer : c.GetComponent<Renderer>();
        if (r == null) return;
        Bounds b = r.bounds;
        Vector3 taille = b.size;
        // Axe le plus mince = normale de la case ; les deux autres portent le cadre
        int n = taille.x <= taille.y && taille.x <= taille.z ? 0 : taille.y <= taille.z ? 1 : 2;
        int a = (n + 1) % 3, bb = (n + 2) % 3;
        Vector3 Axe(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
        var cam = Camera.main;
        Vector3 normale = Axe(n);
        if (cam != null && Vector3.Dot(cam.transform.position - b.center, normale) < 0f) normale = -normale;
        Vector3 centre = b.center + normale * (taille[n] / 2f + 0.006f);

        float marge = epaisseur * 0.5f;
        float lu = taille[a] + 2f * marge, lv = taille[bb] + 2f * marge;
        Vector3 Echelle(float sa, float sb)
        {
            var e = Vector3.one * epaisseur;
            e[a] = sa; e[bb] = sb;
            return e;
        }
        var barres = t.Cast<Transform>().ToArray();
        barres[0].position = centre + Axe(bb) * (lv / 2f); barres[0].localScale = Echelle(lu + epaisseur, epaisseur);
        barres[1].position = centre - Axe(bb) * (lv / 2f); barres[1].localScale = Echelle(lu + epaisseur, epaisseur);
        barres[2].position = centre + Axe(a) * (lu / 2f);  barres[2].localScale = Echelle(epaisseur, lv + epaisseur);
        barres[3].position = centre - Axe(a) * (lu / 2f);  barres[3].localScale = Echelle(epaisseur, lv + epaisseur);
    }

    void Update()
    {
        // L'atome a disparu (remplacé, nettoyage de la scène…) : la fiche aussi
        if (cible == null) { Masquer(); return; }
        // Les cadres des partenaires clignotent
        bool allume = Mathf.Repeat(Time.time, 2f * PeriodeClignotement) < PeriodeClignotement;
        foreach (var p in cadresPartenaires)
            if (p.cadre != null && p.cadre.gameObject.activeSelf != allume) p.cadre.gameObject.SetActive(allume);
    }

    void Remplir(ElementChimique e)
    {
        // Une information par ligne (pas de colonnes : les intitulés longs chevauchaient les valeurs)
        string Ligne(string titre, string valeur) => $"<color=#9FB0C8>{titre} :</color> {valeur}\n";
        string position = e.Groupe > 0 ? $"groupe {e.Groupe}, période {e.Periode}" : $"bloc f, période {e.Periode}";
        string texte =
            Ligne("Famille", e.LibelleFamille) +
            Ligne("Position", position) +
            Ligne("Configuration", e.ConfigurationRiche + (e.Z >= 104 ? " <size=80%>(prédite)</size>" : "")) +
            (e.ElectronsValence >= 0 ? Ligne("Électrons de valence", e.ElectronsValence.ToString()) : "") +
            Ligne("Électronégativité", e.Electronegativite > 0f ? ElementsChimiques.Nombre(e.Electronegativite) : "non définie") +
            (e.ValenceCovalente > 0 ? Ligne("Liaisons covalentes", e.ValenceCovalente.ToString()) : "") +
            (e.Charges.Length > 0 ? Ligne(e.Charges.Length > 1 ? "Ions courants" : "Ion courant",
                string.Join(", ", e.Charges.Select(q => e.Symbole + ElementsChimiques.ExposantCharge(q))))
                : Ligne("Ion courant", e.Famille == FamilleChimique.GazNoble ? "aucun (gaz noble, très stable)" : "aucun")) +
            Ligne("État à 25 °C", e.Etat) +
            LignePartenaires(e);
        panneau.Remplir(CouleurFamille(e.Famille), e.Symbole, e.Nom,
            $"Z = {e.Z}    ·    {ElementsChimiques.MasseAffichee(e)}", texte.TrimEnd('\n'));
    }

    /// <summary>« Se lie avec » : partenaires covalents (vert) et ioniques (orange), avec la légende du tableau.</summary>
    static string LignePartenaires(ElementChimique e)
    {
        var (covalents, ioniques) = Partenaires(e);
        string Liste(List<ElementChimique> l) =>
            l.Count <= 10 ? string.Join(" ", l.Select(x => x.Symbole)) : string.Join(" ", l.Take(10).Select(x => x.Symbole)) + $" … ({l.Count})";
        string titre = "<color=#9FB0C8>Se lie avec :</color> ";
        if (covalents.Count + ioniques.Count == 0)
            return titre + (e.Famille == FamilleChimique.GazNoble
                ? "aucun élément : sa couche externe est déjà complète."
                : "aucun élément dans ce jeu.");
        return titre +
               (covalents.Count > 0 ? $"<color=#7CFC8A>covalente</color> {Liste(covalents)}" : "") +
               (covalents.Count > 0 && ioniques.Count > 0 ? "  ·  " : "") +
               (ioniques.Count > 0 ? $"<color=#FF6EC7>ionique</color> {Liste(ioniques)}" : "") +
               "\n<size=85%><color=#9FB0C8>Sur le tableau, ses partenaires clignotent : vert = covalente, rose = ionique.</color></size>";
    }

    public static Color CouleurFamille(FamilleChimique f)
    {
        switch (f)
        {
            case FamilleChimique.MetalAlcalin: return new Color(1.00f, 0.42f, 0.42f);
            case FamilleChimique.AlcalinoTerreux: return new Color(1.00f, 0.72f, 0.42f);
            case FamilleChimique.MetalTransition: return new Color(0.91f, 0.63f, 0.75f);
            case FamilleChimique.MetalPauvre: return new Color(0.62f, 0.71f, 0.78f);
            case FamilleChimique.Metalloide: return new Color(0.50f, 0.82f, 0.68f);
            case FamilleChimique.NonMetal: return new Color(0.42f, 0.80f, 0.47f);
            case FamilleChimique.Halogene: return new Color(0.30f, 0.83f, 0.91f);
            case FamilleChimique.GazNoble: return new Color(0.56f, 0.66f, 1.00f);
            case FamilleChimique.Lanthanide: return new Color(0.94f, 0.79f, 0.53f);
            case FamilleChimique.Actinide: return new Color(0.91f, 0.62f, 0.44f);
            default: return new Color(0.73f, 0.73f, 0.73f);
        }
    }
}
