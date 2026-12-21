using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Mode enseignant, protégé par un code à 4 chiffres (1234 au départ, modifiable). Il s'ouvre depuis le choix du
/// niveau des défis (bouton « Enseignant »). Réglages gardés dans le casque :
///  - niveau des défis imposé (au choix de l'élève, Collège ou Lycée) ;
///  - défis proposés (chaque défi peut être retiré, il en reste au moins un par niveau) ;
///  - éléments du tableau utilisables en visualisation et en liaison libre (tous, sélection collège, sélection lycée) ;
///  - liste des élèves et leurs étoiles (pages dans EnseignantEleves.cs) ;
///  - effacement des scores de tout le monde.
/// </summary>
public partial class Enseignant : MonoBehaviour
{
    const string Prefixe = "VirtualChimie.Enseignant.";
    const string CodeParDefaut = "1234";

    /// <summary>Niveau imposé : index 0 = au choix (-1), 1 = Collège (0), 2 = Lycée (1).</summary>
    public static readonly string[] NomsNiveau = { "Au choix", "Collège", "Lycée", "Expert" };
    public static readonly string[] NomsElements = { "Tous (118)", "Collège", "Lycée" };
    public static readonly string[] NomsTutoriel = { "1re fois seulement", "À chaque lancement", "Jamais" };

    // Sélections d'éléments (numéros atomiques)
    static readonly HashSet<int> ElementsCollege = new HashSet<int>(Enumerable.Range(1, 20).Concat(new[] { 26, 29, 30, 47, 79 }));
    static readonly HashSet<int> ElementsLycee = new HashSet<int>(Enumerable.Range(1, 36).Concat(new[] { 47, 50, 53, 56, 79, 80, 82 }));
    public static string DescriptionElements(int choix) =>
        choix == 1 ? "les 20 premiers éléments (H à Ca), plus Fe, Cu, Zn, Ag et Au" :
        choix == 2 ? "les 36 premiers éléments (H à Kr), plus Ag, Sn, I, Ba, Au, Hg et Pb" :
        "tout le tableau périodique";

    // ---------- Réglages ----------

    public static string Code
    {
        get => PlayerPrefs.GetString(Prefixe + "Code", CodeParDefaut);
        set { PlayerPrefs.SetString(Prefixe + "Code", value); PlayerPrefs.Save(); }
    }

    /// <summary>-1 : au choix de l'élève ; 0 : Collège ; 1 : Lycée.</summary>
    public static int NiveauImpose
    {
        get => PlayerPrefs.GetInt(Prefixe + "Niveau", -1);
        set { PlayerPrefs.SetInt(Prefixe + "Niveau", value); PlayerPrefs.Save(); }
    }

    /// <summary>0 : tous les éléments ; 1 : sélection collège ; 2 : sélection lycée.</summary>
    public static int Elements
    {
        get => PlayerPrefs.GetInt(Prefixe + "Elements", 0);
        set { PlayerPrefs.SetInt(Prefixe + "Elements", value); PlayerPrefs.Save(); }
    }

    /// <summary>Tutoriel au lancement : 0 = la première fois seulement, 1 = à chaque lancement, 2 = jamais.</summary>
    public static int TutorielAuLancement
    {
        get => PlayerPrefs.GetInt(Prefixe + "Tutoriel", 0);
        set { PlayerPrefs.SetInt(Prefixe + "Tutoriel", value); PlayerPrefs.Save(); }
    }

    static HashSet<string> retires;
    static HashSet<string> DefisRetires
    {
        get
        {
            if (retires == null)
                retires = new HashSet<string>(PlayerPrefs.GetString(Prefixe + "DefisRetires", "").Split(',').Where(x => x.Length > 0));
            return retires;
        }
    }

    public static bool DefiPropose(string id) => !DefisRetires.Contains(id);

    /// <summary>Retire ou remet un défi. Refusé s'il est le dernier proposé de son niveau.</summary>
    public static bool BasculerDefi(string id)
    {
        if (DefisRetires.Contains(id)) DefisRetires.Remove(id);
        else
        {
            var niveau = Defis.Niveaux.FirstOrDefault(n => n.defis.Any(d => d.id == id));
            if (niveau == null || niveau.defis.Count(d => DefiPropose(d.id)) <= 1) return false;
            DefisRetires.Add(id);
        }
        PlayerPrefs.SetString(Prefixe + "DefisRetires", string.Join(",", DefisRetires));
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>Élément utilisable sur le tableau (visualisation, liaison libre) selon le choix de l'enseignant.</summary>
    public static bool ElementAutorise(string nom)
    {
        int choix = Elements;
        if (choix == 0) return true;
        var e = ElementsChimiques.Trouver(nom);
        return e == null || (choix == 1 ? ElementsCollege : ElementsLycee).Contains(e.Z);
    }

    /// <summary>Remet tous les réglages d'origine (code compris).</summary>
    public static void ToutRemettre()
    {
        foreach (var k in new[] { "Code", "Niveau", "Elements", "DefisRetires", "Tutoriel" }) PlayerPrefs.DeleteKey(Prefixe + k);
        PlayerPrefs.Save();
        retires = null;
    }

    // ---------- Case non disponible ----------

    static TextMeshPro avisIndisponible;

    /// <summary>Clic sur une case retirée par l'enseignant : petit avis au-dessus de la case et son de refus.</summary>
    public static void SignalerIndisponible(AtomClickable c)
    {
        var e = ElementsChimiques.Trouver(c.elementName);
        if (avisIndisponible == null)
        {
            avisIndisponible = EtiquetteChimie.CreerAvecFond("AvisIndisponible", 3);
            avisIndisponible.fontSize = 0.35f;
            avisIndisponible.rectTransform.sizeDelta = new Vector2(1.4f, 0.2f);
        }
        avisIndisponible.text = $"<b>{e?.Nom ?? c.elementName}</b> : pas au programme de cette séance\n<size=75%><color=#9FB0C8>choix de l'enseignant</color></size>";
        avisIndisponible.transform.position = c.transform.position + Vector3.up * 0.12f;
        EtiquetteChimie.TournerVersJoueur(avisIndisponible.transform);
        avisIndisponible.gameObject.SetActive(true);
        Creer();
        instance.CancelInvoke(nameof(MasquerAvis));
        instance.Invoke(nameof(MasquerAvis), 2.5f);
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Refus, c.transform.position);
        Debug.Log($"[Enseignant] {c.elementName} n'est pas disponible (sélection {NomsElements[Elements]}).");
    }

    public static string TexteAvis => avisIndisponible != null && avisIndisponible.gameObject.activeSelf ? avisIndisponible.text : null;

    void MasquerAvis() { if (avisIndisponible != null) avisIndisponible.gameObject.SetActive(false); }

    // ---------- Panneau ----------

    enum Etape { Code, NouveauCode, Reglages, Eleves, NomEleve, DetailEleve }

    static Enseignant instance;
    GameObject panneau;
    Etape etape;
    string saisie = "";
    string message = "";
    bool confirmerEffacement;
    System.Action auRetour;

    public static bool Ouvert => instance != null && instance.panneau != null && instance.panneau.activeSelf;
    /// <summary>Le bon code a été tapé : les réglages sont affichés.</summary>
    public static bool Deverrouille => Ouvert && instance.etape != Etape.Code;
    public static string Message => instance != null ? instance.message : "";

    static void Creer()
    {
        if (instance == null) instance = new GameObject("Enseignant").AddComponent<Enseignant>();
    }

    /// <summary>Ouvre le panneau (clavier du code) ; auRetour est appelé quand l'enseignant le ferme.</summary>
    public static void Ouvrir(Vector3 position, System.Action auRetour)
    {
        Creer();
        instance.auRetour = auRetour;
        instance.etape = Etape.Code;
        instance.saisie = "";
        instance.message = "";
        instance.confirmerEffacement = false;
        if (instance.panneau == null) instance.panneau = new GameObject("PanneauEnseignant");
        instance.panneau.transform.position = position;
        EtiquetteChimie.TournerVersJoueur(instance.panneau.transform);
        instance.panneau.SetActive(true);
        instance.Construire();
    }

    /// <summary>Ferme le panneau. retour : revient au choix du niveau (bouton Fermer).</summary>
    public static void Fermer(bool retour = false)
    {
        if (!Ouvert) return;
        instance.panneau.SetActive(false);
        var r = instance.auRetour;
        instance.auRetour = null;
        if (retour) r?.Invoke();
    }

    /// <summary>Une touche du clavier : chiffre, « C » pour corriger. Le code est vérifié au 4e chiffre.</summary>
    public static void Taper(char touche)
    {
        if (!Ouvert || (instance.etape != Etape.Code && instance.etape != Etape.NouveauCode)) return;
        var i = instance;
        if (touche == 'C') { if (i.saisie.Length > 0) i.saisie = i.saisie.Substring(0, i.saisie.Length - 1); }
        else if (char.IsDigit(touche) && i.saisie.Length < 4) i.saisie += touche;
        i.message = "";
        if (i.saisie.Length == 4)
        {
            if (i.etape == Etape.NouveauCode)
            {
                Code = i.saisie;
                i.message = "Nouveau code enregistré.";
                i.etape = Etape.Reglages;
            }
            else if (i.saisie == Code) { i.etape = Etape.Reglages; Debug.Log("[Enseignant] Code correct."); }
            else { i.message = "Code incorrect."; Debug.Log("[Enseignant] Code incorrect."); }
            i.saisie = "";
        }
        i.Construire();
    }

    void Construire()
    {
        foreach (Transform t in panneau.transform) Destroy(t.gameObject);
        if (etape == Etape.Reglages) ConstruireReglages();
        else if (etape == Etape.Eleves) ConstruireEleves();
        else if (etape == Etape.NomEleve) ConstruireNom();
        else if (etape == Etape.DetailEleve) ConstruireDetail();
        else ConstruireClavier();
    }

    TextMeshPro Texte(string nom, string texte, Vector3 position, float taille, Vector2 cadre)
    {
        var t = EtiquetteChimie.Creer(nom);
        t.transform.SetParent(panneau.transform, false);
        t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = taille;
        t.rectTransform.sizeDelta = cadre;
        t.text = texte;
        t.transform.localPosition = position;
        return t;
    }

    GameObject Bouton(string nom, string texte, Vector3 position, Vector2 taille, float police, System.Action action) =>
        EtiquetteChimie.Bouton(panneau.transform, nom, texte, position, taille, police, action);

    void ConstruireClavier()
    {
        string titre = etape == Etape.NouveauCode ? "Nouveau code (4 chiffres)" : "Mode enseignant : code";
        string points = string.Concat(Enumerable.Range(0, 4).Select(k => k < saisie.Length ? "● " : "○ "));
        Texte("Titre", $"<b>{titre}</b>\n<size=130%>{points}</size>" +
                       (message.Length > 0 ? $"\n<size=70%><color=#FF8A80>{message}</color></size>" : ""),
              new Vector3(0f, 0.5f, 0f), 0.5f, new Vector2(1.4f, 0.45f));
        string[] touches = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "X" };
        for (int k = 0; k < touches.Length; k++)
        {
            string t = touches[k];
            Vector3 p = new Vector3(((k % 3) - 1) * 0.27f, 0.18f - (k / 3) * 0.2f, 0f);
            if (t == "X") Bouton("Touche_Annuler", "<size=60%>Annuler</size>", p, new Vector2(0.24f, 0.17f), 0.45f, () => Fermer(true));
            else if (t == "C") Bouton("Touche_Corriger", "<size=60%>Corriger</size>", p, new Vector2(0.24f, 0.17f), 0.45f, () => Taper('C'));
            else Bouton("Touche_" + t, $"<b>{t}</b>", p, new Vector2(0.24f, 0.17f), 0.5f, () => Taper(t[0]));
        }
    }

    static string Choix(bool actif, string texte) =>
        actif ? $"<color=#7CFC8A>● <b>{texte}</b></color>" : $"<color=#9FB0C8>○ {texte}</color>";

    void ConstruireReglages()
    {
        Texte("Titre", "<b>Mode enseignant</b>\n<size=60%><color=#9FB0C8>réglages gardés dans ce casque" +
                       (message.Length > 0 ? $" · <color=#7CFC8A>{message}</color>" : "") + "</color></size>",
              new Vector3(0f, 0.72f, 0f), 0.5f, new Vector2(2.2f, 0.3f));

        Bouton("GererEleves", $"<color=#FFC857><b>Élèves ({Eleves.Nombre})</b></color>", new Vector3(0.95f, 0.7f, 0f), new Vector2(0.5f, 0.14f), 0.36f,
               () => { pageEleves = 0; AllerPage(Etape.Eleves); });
        Bouton("Fluidite", Fluidite.Visible ? "<color=#7CFC8A>Fluidité : affichée</color>" : "Fluidité : cachée", new Vector3(-0.95f, 0.7f, 0f), new Vector2(0.5f, 0.14f), 0.3f,
               () => { Fluidite.Basculer(); Construire(); });

        // Niveau imposé
        Texte("LibelleNiveau", "Niveau des défis", new Vector3(0f, 0.52f, 0f), 0.32f, new Vector2(2f, 0.1f));
        for (int k = 0; k < NomsNiveau.Length; k++)
        {
            int niveau = k - 1;
            Bouton($"NiveauImpose_{k}", Choix(NiveauImpose == niveau, NomsNiveau[k]), new Vector3((k - (NomsNiveau.Length - 1) / 2f) * 0.55f, 0.42f, 0f),
                   new Vector2(0.5f, 0.11f), 0.3f, () => { NiveauImpose = niveau; message = ""; Construire(); });
        }

        // Éléments du tableau
        Texte("LibelleElements", $"Éléments du tableau <size=75%><color=#9FB0C8>({DescriptionElements(Elements)})</color></size>",
              new Vector3(0f, 0.28f, 0f), 0.32f, new Vector2(2.4f, 0.1f));
        for (int k = 0; k < 3; k++)
        {
            int choix = k;
            Bouton($"Elements_{k}", Choix(Elements == choix, NomsElements[k]), new Vector3((k - 1) * 0.55f, 0.18f, 0f),
                   new Vector2(0.5f, 0.11f), 0.3f, () => { Elements = choix; message = ""; Construire(); });
        }

        // Défis proposés : Collège et Expert sur une colonne, Lycée sur deux
        Texte("LibelleDefis", "Défis proposés <size=75%><color=#9FB0C8>(vise un défi pour le retirer ou le remettre)</color></size>",
              new Vector3(0f, 0.04f, 0f), 0.32f, new Vector2(2.4f, 0.1f));
        var colonnes = new List<(float x, IEnumerable<Defis.Defi> defis, string titre)>
        {
            (-0.99f, Defis.Niveaux[0].defis, "Collège"),
            (-0.33f, Defis.Niveaux[1].defis.Take(5), "Lycée"),
            (0.33f, Defis.Niveaux[1].defis.Skip(5), ""),
            (0.99f, Defis.Niveaux[2].defis, "Expert"),
        };
        foreach (var (x, liste, titreColonne) in colonnes)
        {
            if (titreColonne.Length > 0)
                Texte("Colonne_" + titreColonne, $"<color=#FFC857>{titreColonne}</color>", new Vector3(x, -0.05f, 0f), 0.28f, new Vector2(0.64f, 0.08f));
            int r = 0;
            foreach (var d in liste)
            {
                string id = d.id;
                EtiquetteChimie.AjusterTexte(Bouton($"Defi_{id}", Choix(DefiPropose(id), d.nom), new Vector3(x, -0.15f - r * 0.105f, 0f), new Vector2(0.64f, 0.095f), 0.24f, () =>
                {
                    message = BasculerDefi(id) ? "" : "il faut garder au moins un défi par niveau";
                    Construire();
                }));
                r++;
            }
        }

        // Actions
        float yBas = -0.15f - 7 * 0.105f - 0.04f;
        Bouton("EffacerScoresEnseignant", confirmerEffacement ? "<color=#FF8A80>Sûr ? Appuie encore</color>" : Eleves.Nombre > 0 ? "Effacer tous les scores" : "Effacer les scores",
               new Vector3(-0.62f, yBas, 0f), new Vector2(0.56f, 0.12f), 0.3f, () =>
               {
                   if (!confirmerEffacement) { confirmerEffacement = true; Construire(); return; }
                   confirmerEffacement = false;
                   Defis.EffacerScores();
                   message = "scores effacés";
                   Construire();
               });
        Bouton("ChangerCode", "Changer le code", new Vector3(0f, yBas, 0f), new Vector2(0.56f, 0.12f), 0.3f, () =>
        {
            etape = Etape.NouveauCode; saisie = ""; message = ""; Construire();
        });
        Bouton("FermerEnseignant", "<b>Fermer</b>", new Vector3(0.62f, yBas, 0f), new Vector2(0.56f, 0.12f), 0.34f, () => Fermer(true));

        // Tutoriel au lancement : en classe, chaque élève qui prend le casque peut le revoir
        float yTuto = yBas - 0.2f;
        Texte("LibelleTutoriel", "Tutoriel de prise en main au lancement", new Vector3(0f, yTuto + 0.1f, 0f), 0.32f, new Vector2(2.4f, 0.1f));
        for (int k = 0; k < 3; k++)
        {
            int choix = k;
            Bouton($"Tutoriel_{k}", Choix(TutorielAuLancement == choix, NomsTutoriel[k]), new Vector3((k - 1) * 0.62f, yTuto, 0f),
                   new Vector2(0.58f, 0.11f), 0.28f, () => { TutorielAuLancement = choix; message = ""; Construire(); });
        }
    }
}
