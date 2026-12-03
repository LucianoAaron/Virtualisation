using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Mode Défis : une suite de molécules et de composés à former (H₂, H₂O… NaCl… liaison hydrogène).
/// Pour chaque défi : consigne et indice dans un panneau, objectif en bannière au-dessus de la zone des atomes,
/// seules les cases utiles du tableau clignotent (donc seules celles-là sont cliquables), le bon type de liaison
/// est choisi tout seul. La réussite est détectée automatiquement (molécule complète ou composé neutre de la
/// bonne formule) ; on passe au défi suivant après quelques secondes. La progression est gardée dans le casque.
/// </summary>
public class Defis : MonoBehaviour
{
    public class Defi
    {
        public string objectif;          // texte court de la bannière
        public string consigne, indice;  // panneau du début de défi
        public string formule;           // formule visée (texte simple, ex. "H2O") ; null pour la liaison hydrogène
        public MenuManager.EBondType type;
        public string[] elements;        // symboles des cases qui clignotent
    }

    public static readonly Defi[] Liste =
    {
        new Defi { objectif = "Forme une molécule de dihydrogène H<sub>2</sub>", formule = "H2", type = MenuManager.EBondType.Covalent, elements = new[] { "H" },
                   consigne = "Fais apparaître deux atomes d'hydrogène et rapproche-les.",
                   indice = "Chaque hydrogène n'a qu'un électron : en le mettant en commun, ils en ont chacun deux (règle du duet)." },
        new Defi { objectif = "Forme une molécule d'eau H<sub>2</sub>O", formule = "H2O", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "O" },
                   consigne = "Avec un oxygène et des hydrogènes, construis une molécule d'eau.",
                   indice = "L'oxygène a 6 électrons de valence : il lui en manque 2, il peut donc faire 2 liaisons. L'hydrogène n'en fait qu'une." },
        new Defi { objectif = "Forme une molécule d'ammoniac NH<sub>3</sub>", formule = "NH3", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "N" },
                   consigne = "Construis la molécule d'ammoniac.",
                   indice = "L'azote a 5 électrons de valence : combien de liaisons lui faut-il pour en avoir 8 ?" },
        new Defi { objectif = "Forme une molécule de méthane CH<sub>4</sub>", formule = "CH4", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "C" },
                   consigne = "Construis la molécule de méthane, le gaz naturel.",
                   indice = "Le carbone a 4 électrons de valence : il forme 4 liaisons." },
        new Defi { objectif = "Forme une molécule de dioxyde de carbone CO<sub>2</sub>", formule = "CO2", type = MenuManager.EBondType.Covalent, elements = new[] { "C", "O" },
                   consigne = "Construis la molécule de dioxyde de carbone, le gaz que nous expirons.",
                   indice = "Le carbone fait 4 liaisons, l'oxygène 2 : chaque oxygène est relié au carbone par une liaison double." },
        new Defi { objectif = "Forme une molécule de diazote N<sub>2</sub>", formule = "N2", type = MenuManager.EBondType.Covalent, elements = new[] { "N" },
                   consigne = "Construis la molécule de diazote, le gaz principal de l'air (78 %).",
                   indice = "Il manque 3 électrons à chaque azote : ils partagent 3 doublets, c'est une liaison triple." },
        new Defi { objectif = "Forme du chlorure de sodium NaCl (le sel de cuisine)", formule = "NaCl", type = MenuManager.EBondType.Ionic, elements = new[] { "Na", "Cl" },
                   consigne = "Forme le sel de cuisine à partir de sodium et de chlore.",
                   indice = "Le sodium (un métal) cède son unique électron de valence au chlore (un non-métal)." },
        new Defi { objectif = "Forme du chlorure de magnésium MgCl<sub>2</sub>", formule = "MgCl2", type = MenuManager.EBondType.Ionic, elements = new[] { "Mg", "Cl" },
                   consigne = "Forme du chlorure de magnésium.",
                   indice = "Le magnésium a 2 électrons à céder, mais chaque chlore n'en accepte qu'un : combien de chlores faut-il ?" },
        new Defi { objectif = "Forme de l'oxyde de sodium Na<sub>2</sub>O", formule = "Na2O", type = MenuManager.EBondType.Ionic, elements = new[] { "Na", "O" },
                   consigne = "Forme de l'oxyde de sodium.",
                   indice = "L'oxygène doit recevoir 2 électrons, chaque sodium n'en a qu'un à céder." },
        new Defi { objectif = "Relie deux molécules d'eau par une liaison hydrogène", formule = null, type = MenuManager.EBondType.Hydrogen, elements = new[] { "H", "O" },
                   consigne = "Construis deux molécules d'eau, puis approche-les.",
                   indice = "Attrape une molécule (elle se déplace d'un bloc) et approche un de ses H du O de l'autre." },
    };

    const string ClePrefs = "VirtualChimie.DefisReussis";
    const float DelaiSuivant = 8f;

    static Defis instance;
    MenuManager menu;
    AtomManager atomManager;
    CovalentBondSystem covalent;
    IonBondSystem ionique;
    TextMeshPro banniere;
    int indexCourant = -1;
    float tempsReussite = -1f;
    bool termine;

    public static bool Actif => instance != null && instance.indexCourant >= 0;
    public static int Index => instance != null ? instance.indexCourant : -1;
    public static bool Reussi => instance != null && instance.tempsReussite >= 0f;
    public static bool Termine => instance != null && instance.termine;
    public static string TexteBanniere => instance != null && instance.banniere != null ? instance.banniere.text : null;

    /// <summary>Défis déjà réussis (gardés dans le casque d'une séance à l'autre).</summary>
    public static int Reussis
    {
        get => PlayerPrefs.GetInt(ClePrefs, 0);
        set { PlayerPrefs.SetInt(ClePrefs, value); PlayerPrefs.Save(); }
    }
    public static int NombreReussis => Enumerable.Range(0, Liste.Length).Count(i => (Reussis & (1 << i)) != 0);

    // ---------- Démarrer, reprendre, arrêter ----------

    /// <summary>Lance les défis au premier défi pas encore réussi (au premier s'ils le sont tous).</summary>
    public static void Demarrer(MenuManager m)
    {
        if (instance == null) instance = new GameObject("Defis").AddComponent<Defis>();
        instance.menu = m;
        int premier = Enumerable.Range(0, Liste.Length).FirstOrDefault(i => (Reussis & (1 << i)) == 0);
        if (NombreReussis == Liste.Length) { Reussis = 0; premier = 0; }
        instance.Lancer(premier);
    }

    /// <summary>Va directement au défi n (0 = premier) — utilisé par les tests.</summary>
    public static void AllerA(MenuManager m, int index)
    {
        if (instance == null) instance = new GameObject("Defis").AddComponent<Defis>();
        instance.menu = m;
        instance.Lancer(index);
    }

    /// <summary>Après une pause (bouton Menu) : on retrouve le défi en cours et ses cases qui clignotent.</summary>
    public static void Reprendre()
    {
        if (!Actif) return;
        instance.FaireClignoter();
        if (instance.banniere != null) instance.banniere.gameObject.SetActive(true);
    }

    /// <summary>Quitte le mode Défis (autre activité choisie, ou Quitter).</summary>
    public static void Arreter()
    {
        if (instance == null) return;
        instance.indexCourant = -1;
        instance.tempsReussite = -1f;
        instance.termine = false;
        if (instance.banniere != null) instance.banniere.gameObject.SetActive(false);
    }

    void Lancer(int index)
    {
        indexCourant = index;
        tempsReussite = -1f;
        termine = false;
        if (atomManager == null) atomManager = FindObjectOfType<AtomManager>();
        if (covalent == null) covalent = FindObjectOfType<CovalentBondSystem>();
        if (ionique == null) ionique = FindObjectOfType<IonBondSystem>();

        var d = Liste[index];
        menu.EffacerScene();
        menu.ActiverLiaisonPourDefi(d.type);
        FaireClignoter();
        AfficherBanniere($"<color=#FFC857>Défi {index + 1}/{Liste.Length}</color>  {d.objectif}");
        if (atomManager != null && atomManager.SpawnPoint != null)
            ExplicationLiaison.Afficher(ExplicationsChimie.Defi(index + 1, Liste.Length, d.objectif, d.consigne, d.indice, d.elements), atomManager.SpawnPoint.position);
    }

    void FaireClignoter()
    {
        if (BondCompatibilityManager.Instance != null && indexCourant >= 0)
            BondCompatibilityManager.Instance.HighlightElements(Liste[indexCourant].elements);
    }

    // ---------- Bannière d'objectif ----------

    void AfficherBanniere(string texte)
    {
        if (banniere == null)
        {
            banniere = EtiquetteChimie.Creer("BanniereDefi");
            banniere.fontSize = 0.6f;
            banniere.rectTransform.sizeDelta = new Vector2(3f, 0.3f);
        }
        banniere.text = texte;
        banniere.gameObject.SetActive(true);
        if (atomManager != null && atomManager.SpawnPoint != null)
        {
            // Au-dessus du milieu de la zone où apparaissent les atomes (deux rangées), face au joueur
            var sp = atomManager.SpawnPoint;
            banniere.transform.position = sp.position + Vector3.up * 0.65f + sp.forward * 0.6f;
            EtiquetteChimie.TournerVersJoueur(banniere.transform);
        }
    }

    // ---------- Détection de la réussite ----------

    void Update()
    {
        if (!Actif || termine) return;
        if (banniere != null && banniere.gameObject.activeSelf) EtiquetteChimie.TournerVersJoueur(banniere.transform);

        if (tempsReussite < 0f)
        {
            if (menu != null && menu.EnPause) return;   // menu ouvert : on attend
            if (!Atteint(Liste[indexCourant])) return;
            tempsReussite = Time.time;
            Reussis |= 1 << indexCourant;
            Vector3 ici = atomManager != null && atomManager.SpawnPoint != null ? atomManager.SpawnPoint.position : transform.position;
            RetourSensoriel.Jouer(RetourSensoriel.Evenement.DefiReussi, ici);
            return;
        }

        float reste = DelaiSuivant - (Time.time - tempsReussite);
        bool dernier = indexCourant == Liste.Length - 1;
        if (reste > 0f)
        {
            AfficherBanniere($"<color=#7CFC8A>Bravo ! Défi {indexCourant + 1} réussi.</color>  " +
                             (dernier ? "C'était le dernier !" : $"Défi suivant dans {Mathf.CeilToInt(reste)} s"));
            return;
        }
        if (dernier)
        {
            termine = true;
            AfficherBanniere(NombreReussis == Liste.Length
                ? $"<color=#7CFC8A>Tous les défis sont réussis : {NombreReussis}/{Liste.Length} !</color>"
                : $"<color=#7CFC8A>Dernier défi réussi ! {NombreReussis}/{Liste.Length} défis réussis au total.</color>");
            if (atomManager != null && atomManager.SpawnPoint != null)
                ExplicationLiaison.Afficher(ExplicationsChimie.DefisTermines(NombreReussis, Liste.Length), atomManager.SpawnPoint.position);
            return;
        }
        Lancer(indexCourant + 1);
    }

    bool Atteint(Defi d)
    {
        if (d.type == MenuManager.EBondType.Hydrogen)
            return LiaisonsHydrogene.NombreLiaisons > 0;

        string cible = FormuleChimique.CleHill(d.formule);
        if (d.type == MenuManager.EBondType.Covalent)
        {
            if (covalent == null) return false;
            return covalent.Molecules.Any(m => CovalentBondSystem.EstComplete(m) &&
                FormuleChimique.CleHill(m.atoms.Where(a => a != null).Select(CovalentBondSystem.ElementDeAtome)) == cible);
        }

        // Ionique : un groupe d'ions neutre, aux charges usuelles, de la bonne formule (réduite)
        if (ionique == null) return false;
        foreach (var ion in FindObjectsOfType<IonAtomController>().Where(i => i.estIon))
        {
            var groupe = ionique.GroupeDe(ion);
            var r = FormuleChimique.Ionique(groupe.Select(i => (ElementsChimiques.Trouver(i.elementName) ?? ElementsChimiques.Trouver(i.elementSymbol), i.chargeFormelle)));
            if (r.complet && FormuleChimique.CleHill(groupe.Select(i => ElementsChimiques.Trouver(i.elementName) ?? ElementsChimiques.Trouver(i.elementSymbol)), reduire: true) == cible)
                return true;
        }
        return false;
    }
}
