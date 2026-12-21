using TMPro;
using UnityEngine;

/// <summary>
/// Petit indicateur sous un atome, en mode liaison : ce qu'il peut encore faire.
///  covalente : « 2 liaisons possibles », puis « complet » ;
///  ionique : « peut céder 1 e⁻ », « peut recevoir 2 e⁻ », « ion stable ».
/// Ajouté par AtomeVR quand l'atome reçoit son script de chimie.
/// </summary>
public class IndicateurValence : MonoBehaviour
{
    const float Taille = 0.3f;     // ≈ 3 cm de hauteur de ligne
    const float Ecart = 0.04f;     // m sous l'atome

    TextMeshPro texte;
    AtomController covalent;
    IonAtomController ionique;
    AtomeVR vr;
    CovalentBondSystem systeme;
    ElementChimique element;

    /// <summary>Texte affiché (pour les tests).</summary>
    public string Texte => texte != null && texte.gameObject.activeSelf ? texte.text : null;

    void Start()
    {
        vr = GetComponent<AtomeVR>();
        systeme = FindObjectOfType<CovalentBondSystem>();
        var clic = GetComponent<AtomClickable>();
        element = ElementsChimiques.Trouver(clic != null ? clic.elementName : name);
        texte = EtiquetteChimie.CreerAvecFond("IndicateurValence", 0);
        texte.fontSize = Taille;
        texte.alignment = TextAlignmentOptions.Top;
        texte.rectTransform.pivot = new Vector2(0.5f, 1f);
    }

    void LateUpdate()
    {
        if (texte == null) return;
        if (covalent == null) covalent = GetComponent<AtomController>();
        if (ionique == null) ionique = GetComponent<IonAtomController>();

        // Le texte n'est reconstruit que si l'état de l'atome change (avant : une chaîne neuve par atome et par image)
        int etat = Etat();
        if (etat != etatAffiche) { etatAffiche = etat; texteCalcule = Calculer(); }
        string t = texteCalcule;
        if (t == null) { if (texte.gameObject.activeSelf) texte.gameObject.SetActive(false); return; }
        if (!texte.gameObject.activeSelf) texte.gameObject.SetActive(true);
        if (texte.text != t) texte.text = t;

        float rayon = vr != null ? vr.RayonVisuel : 0.12f;
        texte.transform.position = transform.position + Vector3.down * (rayon + Ecart);
        EtiquetteChimie.TournerVersJoueur(texte.transform);
    }

    int etatAffiche = int.MinValue;
    string texteCalcule;

    int Etat()
    {
        if (covalent != null && covalent.enabled)
        {
            int libres = Mathf.Max(0, covalent.valence - covalent.liaisonsActives);
            bool complete = libres == 0 && systeme != null && systeme.MoleculeDe(covalent) is Molecule m && CovalentBondSystem.EstComplete(m);
            return 1 + libres * 2 + (complete ? 1 : 0);
        }
        if (ionique != null && ionique.enabled)
            return -1000 - ((ionique.chargeFormelle + 20) * 4 + (ionique.PeutDonner ? 1 : 0) + (ionique.PeutRecevoir ? 2 : 0));
        return 0;
    }

    string Calculer()
    {
        if (covalent != null && covalent.enabled)
        {
            int libres = Mathf.Max(0, covalent.valence - covalent.liaisonsActives);
            // Molécule terminée : son nom suffit, les « complet » sous chaque atome ne feraient que l'encombrer
            if (libres == 0 && systeme != null && systeme.MoleculeDe(covalent) is Molecule m && CovalentBondSystem.EstComplete(m)) return null;
            return libres > 0
                ? $"<color=#FFC857>{libres} liaison{(libres > 1 ? "s" : "")} possible{(libres > 1 ? "s" : "")}</color>"
                : "<color=#7CFC8A>complet</color>";
        }
        if (ionique != null && ionique.enabled)
        {
            int q = ionique.chargeFormelle;
            string ion = element != null ? element.Symbole + ElementsChimiques.ExposantCharge(q) : "";
            if (ionique.PeutDonner)
                return $"<color=#FFC857>{(q != 0 ? ion + " · " : "")}peut céder {ionique.ChargeMax - q} e<sup>-</sup></color>";
            if (ionique.PeutRecevoir)
                return $"<color=#FFC857>{(q != 0 ? ion + " · " : "")}peut recevoir {q - ionique.ChargeMin} e<sup>-</sup></color>";
            return q != 0 ? $"<color=#7CFC8A>{ion} · ion stable</color>" : null;
        }
        return null;
    }

    void OnDestroy()
    {
        if (texte != null) Destroy(texte.gameObject);
    }
}
