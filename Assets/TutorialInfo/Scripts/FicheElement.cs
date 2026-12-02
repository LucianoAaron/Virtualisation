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
    }

    public static void Masquer()
    {
        Affiche = null;
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void Update()
    {
        // L'atome a disparu (remplacé, nettoyage de la scène…) : la fiche aussi
        if (cible == null) Masquer();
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
            Ligne("État à 25 °C", e.Etat);
        panneau.Remplir(CouleurFamille(e.Famille), e.Symbole, e.Nom,
            $"Z = {e.Z}    ·    {ElementsChimiques.MasseAffichee(e)}", texte.TrimEnd('\n'));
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
