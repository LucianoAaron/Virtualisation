using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Mode Défis, en deux niveaux (Collège, Lycée) : une suite de molécules, de composés et de réactions à réaliser.
/// Le bouton Défis ouvre le choix du niveau, avec le score de chacun. Pour chaque défi : consigne et indice dans un
/// panneau, objectif en bannière au-dessus de la zone des atomes, seules les cases utiles du tableau clignotent, le
/// bon type de liaison est choisi tout seul. La réussite est détectée automatiquement et rapporte de 1 à 3 étoiles :
/// une de moins si l'indice de secours a été nécessaire (après 2 min), une de moins après plus de 2 liaisons
/// refusées. Le meilleur score de chaque défi est gardé dans le casque ; un bilan s'affiche à la fin du niveau.
/// </summary>
public class Defis : MonoBehaviour
{
    public class Defi
    {
        public string id;                // identifiant stable : clé du score gardé dans le casque
        public string nom;               // nom court pour le bilan du niveau
        public string objectif;          // texte court de la bannière
        public string consigne, indice;  // panneau du début de défi
        public string formule;           // formule visée (texte simple, ex. "H2O") ; null pour la liaison hydrogène et les réactions
        public string reaction;          // identifiant de la réaction à réaliser (voir ReactionsChimiques.Catalogue)
        public MenuManager.EBondType type;
        public string[] elements;        // symboles des cases qui clignotent
    }

    public class Niveau
    {
        public string id, nom, resume;
        public Defi[] defis;
    }

    const string ConsigneReaction = " sont prêtes. Ajoute ce qui manque avec les boutons « + », rapproche les molécules, puis touche l'étincelle.";

    public static readonly Niveau[] Niveaux =
    {
        new Niveau { id = "college", nom = "Collège", resume = "premières molécules, sel de cuisine, combustions", defis = new[]
        {
            new Defi { id = "h2", nom = "Dihydrogène H<sub>2</sub>", objectif = "Forme une molécule de dihydrogène H<sub>2</sub>", formule = "H2", type = MenuManager.EBondType.Covalent, elements = new[] { "H" },
                       consigne = "Fais apparaître deux atomes d'hydrogène et rapproche-les.",
                       indice = "Chaque hydrogène n'a qu'un électron : en le mettant en commun, ils en ont chacun deux (règle du duet)." },
            new Defi { id = "h2o", nom = "Eau H<sub>2</sub>O", objectif = "Forme une molécule d'eau H<sub>2</sub>O", formule = "H2O", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "O" },
                       consigne = "Avec un oxygène et des hydrogènes, construis une molécule d'eau.",
                       indice = "L'oxygène a 6 électrons de valence : il lui en manque 2, il peut donc faire 2 liaisons. L'hydrogène n'en fait qu'une." },
            new Defi { id = "ch4", nom = "Méthane CH<sub>4</sub>", objectif = "Forme une molécule de méthane CH<sub>4</sub>", formule = "CH4", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "C" },
                       consigne = "Construis la molécule de méthane, le gaz naturel.",
                       indice = "Le carbone a 4 électrons de valence : il forme 4 liaisons." },
            new Defi { id = "co2", nom = "Dioxyde de carbone CO<sub>2</sub>", objectif = "Forme une molécule de dioxyde de carbone CO<sub>2</sub>", formule = "CO2", type = MenuManager.EBondType.Covalent, elements = new[] { "C", "O" },
                       consigne = "Construis la molécule de dioxyde de carbone, le gaz que nous expirons.",
                       indice = "Le carbone fait 4 liaisons, l'oxygène 2 : chaque oxygène est relié au carbone par une liaison double." },
            new Defi { id = "nacl", nom = "Sel de cuisine NaCl", objectif = "Forme du chlorure de sodium NaCl (le sel de cuisine)", formule = "NaCl", type = MenuManager.EBondType.Ionic, elements = new[] { "Na", "Cl" },
                       consigne = "Forme le sel de cuisine à partir de sodium et de chlore.",
                       indice = "Le sodium (un métal) cède son unique électron de valence au chlore (un non-métal)." },
            new Defi { id = "r_eau", nom = "Synthèse de l'eau", objectif = "Synthèse de l'eau : équilibre H<sub>2</sub> + O<sub>2</sub> → H<sub>2</sub>O et réalise-la", reaction = "eau", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule H<sub>2</sub> et une molécule O<sub>2</sub>" + ConsigneReaction,
                       indice = "Une équation est équilibrée : autant d'atomes de chaque sorte avant et après. Chaque molécule d'eau contient 1 O : avec 2 O, on fait 2 H<sub>2</sub>O, qui contiennent 4 H." },
            new Defi { id = "r_ch4", nom = "Combustion du méthane", objectif = "Combustion du méthane : équilibre CH<sub>4</sub> + O<sub>2</sub> → CO<sub>2</sub> + H<sub>2</sub>O et réalise-la", reaction = "ch4", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule de méthane et une de dioxygène" + ConsigneReaction,
                       indice = "Le carbone finit dans CO<sub>2</sub> et les 4 hydrogènes dans 2 molécules d'eau : il faut donc 2 + 2 = 4 atomes d'oxygène, soit 2 O<sub>2</sub>." },
        } },
        new Niveau { id = "lycee", nom = "Lycée", resume = "liaisons multiples, ions, liaison hydrogène, équilibrage", defis = new[]
        {
            new Defi { id = "nh3", nom = "Ammoniac NH<sub>3</sub>", objectif = "Forme une molécule d'ammoniac NH<sub>3</sub>", formule = "NH3", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "N" },
                       consigne = "Construis la molécule d'ammoniac.",
                       indice = "L'azote a 5 électrons de valence : combien de liaisons lui faut-il pour en avoir 8 ?" },
            new Defi { id = "n2", nom = "Diazote N<sub>2</sub>", objectif = "Forme une molécule de diazote N<sub>2</sub>", formule = "N2", type = MenuManager.EBondType.Covalent, elements = new[] { "N" },
                       consigne = "Construis la molécule de diazote, le gaz principal de l'air (78 %).",
                       indice = "Il manque 3 électrons à chaque azote : ils partagent 3 doublets, c'est une liaison triple." },
            new Defi { id = "hcn", nom = "Cyanure d'hydrogène HCN", objectif = "Forme une molécule de cyanure d'hydrogène HCN", formule = "HCN", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "C", "N" },
                       consigne = "Construis HCN, un gaz très toxique à l'odeur d'amande amère. L'hydrogène doit se lier au carbone.",
                       indice = "Le carbone fait 4 liaisons, l'azote 3, l'hydrogène 1 : relie d'abord C et N (liaison triple), puis l'hydrogène au carbone." },
            new Defi { id = "mgcl2", nom = "Chlorure de magnésium MgCl<sub>2</sub>", objectif = "Forme du chlorure de magnésium MgCl<sub>2</sub>", formule = "MgCl2", type = MenuManager.EBondType.Ionic, elements = new[] { "Mg", "Cl" },
                       consigne = "Forme du chlorure de magnésium.",
                       indice = "Le magnésium a 2 électrons à céder, mais chaque chlore n'en accepte qu'un : combien de chlores faut-il ?" },
            new Defi { id = "na2o", nom = "Oxyde de sodium Na<sub>2</sub>O", objectif = "Forme de l'oxyde de sodium Na<sub>2</sub>O", formule = "Na2O", type = MenuManager.EBondType.Ionic, elements = new[] { "Na", "O" },
                       consigne = "Forme de l'oxyde de sodium.",
                       indice = "L'oxygène doit recevoir 2 électrons, chaque sodium n'en a qu'un à céder." },
            new Defi { id = "alcl3", nom = "Chlorure d'aluminium AlCl<sub>3</sub>", objectif = "Forme du chlorure d'aluminium AlCl<sub>3</sub>", formule = "AlCl3", type = MenuManager.EBondType.Ionic, elements = new[] { "Al", "Cl" },
                       consigne = "Forme du chlorure d'aluminium.",
                       indice = "L'aluminium a 3 électrons de valence à céder, chaque chlore n'en accepte qu'un." },
            new Defi { id = "liaison_h", nom = "Liaison hydrogène", objectif = "Relie deux molécules d'eau par une liaison hydrogène", formule = null, type = MenuManager.EBondType.Hydrogen, elements = new[] { "H", "O" },
                       consigne = "Construis deux molécules d'eau, puis approche-les.",
                       indice = "Attrape une molécule (elle se déplace d'un bloc) et approche un de ses H du O de l'autre." },
            new Defi { id = "r_hcl", nom = "Synthèse du chlorure d'hydrogène", objectif = "Synthèse de HCl : équilibre H<sub>2</sub> + Cl<sub>2</sub> → HCl et réalise-la", reaction = "hcl", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule H<sub>2</sub> et une molécule Cl<sub>2</sub>" + ConsigneReaction,
                       indice = "Le dichlore apporte 2 atomes de chlore et chaque HCl n'en contient qu'un : on obtient 2 HCl, qui contiennent bien 2 H." },
            new Defi { id = "r_nh3", nom = "Synthèse de l'ammoniac", objectif = "Synthèse de l'ammoniac : équilibre N<sub>2</sub> + H<sub>2</sub> → NH<sub>3</sub> et réalise-la", reaction = "nh3", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule N<sub>2</sub> et une molécule H<sub>2</sub>" + ConsigneReaction,
                       indice = "Les 2 atomes d'azote de N<sub>2</sub> donnent 2 NH<sub>3</sub>, qui contiennent 6 atomes d'hydrogène : il faut donc 3 H<sub>2</sub>." },
            new Defi { id = "r_h2o2", nom = "Décomposition de l'eau oxygénée", objectif = "Décomposition de l'eau oxygénée : équilibre H<sub>2</sub>O<sub>2</sub> → H<sub>2</sub>O + O<sub>2</sub> et réalise-la", reaction = "h2o2", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule d'eau oxygénée H<sub>2</sub>O<sub>2</sub> est prête. Ajoute ce qui manque avec le bouton « + », rapproche les molécules, puis touche l'étincelle.",
                       indice = "Il n'y a qu'un réactif. O<sub>2</sub> contient 2 atomes d'oxygène : pour en former un et garder des molécules d'eau entières, il faut 2 H<sub>2</sub>O<sub>2</sub> (4 O et 4 H), qui donnent 2 H<sub>2</sub>O + O<sub>2</sub>." },
        } },
        new Niveau { id = "expert", nom = "Expert", resume = "molécules à plusieurs centres, alumine, acides et bases", defis = new[]
        {
            new Defi { id = "c2h4", nom = "Éthylène C<sub>2</sub>H<sub>4</sub>", objectif = "Forme une molécule d'éthylène C<sub>2</sub>H<sub>4</sub>", formule = "C2H4", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "C" },
                       consigne = "Construis l'éthylène, la molécule qui fait mûrir les fruits.",
                       indice = "Chaque carbone fait 4 liaisons mais ne porte que 2 hydrogènes : il reste 2 liaisons à chacun, que les deux carbones mettent en commun (liaison double)." },
            new Defi { id = "h2o2", nom = "Eau oxygénée H<sub>2</sub>O<sub>2</sub>", objectif = "Forme une molécule d'eau oxygénée H<sub>2</sub>O<sub>2</sub>", formule = "H2O2", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "O" },
                       consigne = "Construis l'eau oxygénée, le désinfectant de la pharmacie.",
                       indice = "Relie d'abord les deux oxygènes entre eux (liaison simple), puis un hydrogène sur chaque oxygène : chacun fait bien 2 liaisons." },
            new Defi { id = "ch3oh", nom = "Méthanol CH<sub>3</sub>OH", objectif = "Forme une molécule de méthanol CH<sub>3</sub>OH", formule = "CH3OH", type = MenuManager.EBondType.Covalent, elements = new[] { "H", "C", "O" },
                       consigne = "Construis le méthanol, l'alcool le plus simple (très toxique, on ne le boit pas !).",
                       indice = "Le carbone porte 3 hydrogènes et l'oxygène ; l'oxygène, qui fait 2 liaisons, porte le dernier hydrogène." },
            new Defi { id = "al2o3", nom = "Alumine Al<sub>2</sub>O<sub>3</sub>", objectif = "Forme de l'oxyde d'aluminium Al<sub>2</sub>O<sub>3</sub> (l'alumine)", formule = "Al2O3", type = MenuManager.EBondType.Ionic, elements = new[] { "Al", "O" },
                       consigne = "Forme l'alumine, le minerai d'aluminium (et la pierre des rubis et des saphirs).",
                       indice = "Chaque aluminium cède 3 électrons, chaque oxygène en accepte 2 : il faut le même nombre d'électrons des deux côtés, 2 × 3 = 3 × 2 = 6." },
            new Defi { id = "r_acide_eau", nom = "L'acide chlorhydrique", objectif = "Acide et base : fais réagir HCl avec l'eau (HCl + H<sub>2</sub>O → H<sub>3</sub>O<sup>+</sup> + Cl<sup>−</sup>)", reaction = "acide_eau", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule HCl et une molécule d'eau sont prêtes. Rapproche-les, puis touche l'étincelle.",
                       indice = "Regarde les points roses : ce sont les doublets non liants. Celui de l'oxygène de l'eau va capter le H de HCl, sans son électron (un proton H<sup>+</sup>)." },
            new Defi { id = "r_nh4cl", nom = "Chlorure d'ammonium", objectif = "Acide et base : fais réagir HCl avec l'ammoniac (HCl + NH<sub>3</sub> → NH<sub>4</sub><sup>+</sup> + Cl<sup>−</sup>)", reaction = "nh4cl", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Une molécule HCl et une molécule NH<sub>3</sub> sont prêtes. Rapproche-les, puis touche l'étincelle.",
                       indice = "L'azote de NH<sub>3</sub> a un doublet non liant (les points roses) : c'est lui qui capte le proton H<sup>+</sup>. NH<sub>3</sub> est la base, HCl l'acide." },
            new Defi { id = "r_neutralisation", nom = "La neutralisation", objectif = "Neutralise un acide par une base (H<sub>3</sub>O<sup>+</sup> + OH<sup>−</sup> → H<sub>2</sub>O)", reaction = "neutralisation", type = MenuManager.EBondType.Reaction, elements = new string[0],
                       consigne = "Un ion H<sub>3</sub>O<sup>+</sup> (acide) et un ion OH<sup>−</sup> (base) sont prêts. Rapproche-les, puis touche l'étincelle.",
                       indice = "H<sub>3</sub>O<sup>+</sup> cède un proton à OH<sup>−</sup> : les deux deviennent des molécules d'eau, et les charges + et − disparaissent ensemble." },
        } },
    };

    const string PrefixeEtoiles = "VirtualChimie.Etoiles.";
    const string AncienneCle = "VirtualChimie.DefisReussis";   // ancienne progression (sans niveaux ni étoiles)
    const float DelaiSuivant = 8f;
    const float DelaiAide = 120f;   // s sans réussite avant le 2e indice et le bouton « Passer »
    const int ErreursTolerees = 2;  // au-delà, une étoile de moins

    static Defis instance;
    MenuManager menu;
    AtomManager atomManager;
    CovalentBondSystem covalent;
    IonBondSystem ionique;
    TextMeshPro banniere;
    TextMeshPro boutonPasser;
    GameObject panneauNiveaux;
    int niveauCourant = -1;
    int indexCourant = -1;
    float tempsReussite = -1f;
    float tempsDebutDefi;
    bool aideAffichee;
    bool termine;
    int refusAuDebut;
    int etoilesGagnees;
    int recordAvant;

    Defi[] Liste => DefisDe(niveauCourant);

    /// <summary>Défis d'un niveau proposés par l'enseignant (tous par défaut).</summary>
    public static Defi[] DefisDe(int n) => Niveaux[n].defis.Where(d => Enseignant.DefiPropose(d.id)).ToArray();

    /// <summary>Niveaux proposés à l'élève : tous, ou seulement celui imposé par l'enseignant.</summary>
    public static int[] NiveauxProposes =>
        Enseignant.NiveauImpose >= 0 && Enseignant.NiveauImpose < Niveaux.Length ? new[] { Enseignant.NiveauImpose } : Enumerable.Range(0, Niveaux.Length).ToArray();
    Defi Courant => Liste[indexCourant];

    /// <summary>Un défi est en cours (le choix du niveau ne compte pas).</summary>
    public static bool Actif => instance != null && instance.indexCourant >= 0;
    /// <summary>Le panneau de choix du niveau est affiché.</summary>
    public static bool ChoixOuvert => instance != null && instance.panneauNiveaux != null && instance.panneauNiveaux.activeSelf;
    public static bool Ouvert => Actif || ChoixOuvert || Enseignant.Ouvert || ChoixEleve.Ouvert;
    public static int Index => instance != null ? instance.indexCourant : -1;
    public static int NiveauCourant => instance != null ? instance.niveauCourant : -1;
    public static string NomNiveau => instance != null && instance.niveauCourant >= 0 ? Niveaux[instance.niveauCourant].nom : "";
    public static bool Reussi => instance != null && instance.tempsReussite >= 0f;
    public static bool Termine => instance != null && instance.termine;
    public static string TexteBanniere => instance != null && instance.banniere != null ? instance.banniere.text : null;
    /// <summary>Étoiles gagnées au dernier défi réussi.</summary>
    public static int EtoilesGagnees => instance != null ? instance.etoilesGagnees : 0;
    /// <summary>Liaisons refusées depuis le début du défi en cours.</summary>
    public static int ErreursDefi => instance != null ? instance.Erreurs() : 0;
    /// <summary>Vrai quand le bouton « Passer ce défi » est proposé.</summary>
    public static bool PasserPropose => instance != null && instance.boutonPasser != null && instance.boutonPasser.gameObject.activeSelf;

    /// <summary>Pour les tests : fait comme si le défi durait déjà depuis ce nombre de secondes.</summary>
    public static void SimulerAttente(float secondes) { if (instance != null) instance.tempsDebutDefi = Time.time - secondes; }
    /// <summary>Pour les tests : compte n liaisons refusées de plus dans le défi en cours.</summary>
    public static void SimulerErreurs(int n) { if (instance != null) instance.refusAuDebut -= n; }

    // ---------- Scores (gardés dans le casque) ----------

    /// <summary>Meilleur score d'un défi pour un élève : 0 (jamais réussi) à 3 étoiles.</summary>
    public static int Etoiles(string id, int eleve) => PlayerPrefs.GetInt(Eleves.ClePour(PrefixeEtoiles + id, eleve), 0);
    public static int EtoilesNiveau(int n, int eleve) => DefisDe(n).Sum(d => Etoiles(d.id, eleve));
    public static int ReussisNiveau(int n, int eleve) => DefisDe(n).Count(d => Etoiles(d.id, eleve) > 0);
    public static int EtoilesMax(int n) => 3 * DefisDe(n).Length;
    // Élève qui a le casque
    public static int Etoiles(string id) => Etoiles(id, Eleves.Courant);
    public static int EtoilesNiveau(int n) => EtoilesNiveau(n, Eleves.Courant);
    public static int ReussisNiveau(int n) => ReussisNiveau(n, Eleves.Courant);

    /// <summary>Remet à zéro les scores de tout le monde, invité compris (bouton « Effacer les scores »).</summary>
    public static void EffacerScores()
    {
        EffacerScores(Eleves.Invite);
        foreach (var e in Eleves.Liste) EffacerScores(e.id);
        PlayerPrefs.DeleteKey(AncienneCle);
        PlayerPrefs.Save();
        Debug.Log("[Defis] Scores effacés.");
    }

    /// <summary>Remet à zéro les scores d'un seul élève.</summary>
    public static void EffacerScores(int eleve)
    {
        foreach (var d in Niveaux.SelectMany(n => n.defis)) PlayerPrefs.DeleteKey(Eleves.ClePour(PrefixeEtoiles + d.id, eleve));
        PlayerPrefs.Save();
    }

    // ---------- Démarrer, reprendre, arrêter ----------

    static void Creer(MenuManager m)
    {
        if (instance == null) instance = new GameObject("Defis").AddComponent<Defis>();
        if (m != null) instance.menu = m;
        if (instance.atomManager == null) instance.atomManager = FindObjectOfType<AtomManager>();
        if (instance.covalent == null) instance.covalent = FindObjectOfType<CovalentBondSystem>();
        if (instance.ionique == null) instance.ionique = FindObjectOfType<IonBondSystem>();
    }

    /// <summary>Bouton Défis du menu : scène vide et choix du niveau.</summary>
    public static void Demarrer(MenuManager m)
    {
        Creer(m);
        Arreter();
        m.EffacerScene();
        m.SetMode(MenuManager.EAppMode.None);
        instance.MontrerEleveOuNiveaux();
    }

    /// <summary>S'il y a une liste et que personne ne s'est encore présenté : « Qui es-tu ? » avant le choix du niveau.</summary>
    void MontrerEleveOuNiveaux()
    {
        if (Eleves.Nombre > 0 && !Eleves.Choisi) DemanderEleve();
        else MontrerNiveaux();
    }

    /// <summary>« Qui es-tu ? », puis retour au choix du niveau ; un nouvel élève qui n'a pas vu le tutoriel commence par lui.</summary>
    void DemanderEleve()
    {
        bool dejaChoisi = Eleves.Choisi;
        int avant = Eleves.Courant;
        if (panneauNiveaux != null) panneauNiveaux.SetActive(false);
        ChoixEleve.Ouvrir(() =>
        {
            bool nouveau = !dejaChoisi || Eleves.Courant != avant;
            if (nouveau && Tutoriel.LancerSiBesoin(menu)) return;
            MontrerNiveaux();
        });
    }

    /// <summary>Lance un niveau au premier défi jamais réussi, sinon au premier qui n'a pas 3 étoiles.</summary>
    public static void ChoisirNiveau(int n)
    {
        if (instance == null || n < 0 || n >= Niveaux.Length) return;
        if (instance.panneauNiveaux != null) instance.panneauNiveaux.SetActive(false);
        var defis = DefisDe(n);
        int premier = System.Array.FindIndex(defis, d => Etoiles(d.id) == 0);
        if (premier < 0) premier = System.Array.FindIndex(defis, d => Etoiles(d.id) < 3);
        if (premier < 0) premier = 0;
        Debug.Log($"[Defis] Niveau {Niveaux[n].nom} : départ au défi {premier + 1}.");
        instance.niveauCourant = n;
        instance.Lancer(premier);
    }

    /// <summary>Va directement au défi index du niveau — utilisé par les tests.</summary>
    public static void AllerA(MenuManager m, int niveau, int index)
    {
        Creer(m);
        if (instance.panneauNiveaux != null) instance.panneauNiveaux.SetActive(false);
        instance.niveauCourant = niveau;
        instance.Lancer(index);
    }

    /// <summary>Après une pause (bouton Menu) : on retrouve le défi en cours et ses cases qui clignotent.</summary>
    public static void Reprendre()
    {
        if (!Actif) return;
        instance.FaireClignoter();
        if (instance.banniere != null) instance.banniere.gameObject.SetActive(true);
    }

    /// <summary>Quitte le mode Défis (autre activité choisie, ou Quitter), choix du niveau compris.</summary>
    public static void Arreter()
    {
        ChoixEleve.Fermer();
        if (instance == null) return;
        instance.indexCourant = -1;
        instance.tempsReussite = -1f;
        instance.termine = false;
        if (instance.banniere != null) instance.banniere.gameObject.SetActive(false);
        if (instance.boutonPasser != null) instance.boutonPasser.gameObject.SetActive(false);
        if (instance.panneauNiveaux != null) instance.panneauNiveaux.SetActive(false);
        Enseignant.Fermer();
    }

    /// <summary>Passe au défi suivant sans le valider (bouton « Passer ce défi ») : 0 étoile pour cette fois.</summary>
    public static void Passer()
    {
        if (!Actif || instance.termine || Reussi) return;
        Debug.Log($"[Defis] Défi {instance.indexCourant + 1} passé.");
        if (instance.indexCourant < instance.Liste.Length - 1) instance.Lancer(instance.indexCourant + 1);
        else instance.Terminer();
    }

    void Lancer(int index)
    {
        indexCourant = index;
        tempsReussite = -1f;
        tempsDebutDefi = Time.time;
        aideAffichee = false;
        termine = false;
        etoilesGagnees = 0;
        if (boutonPasser != null) boutonPasser.gameObject.SetActive(false);
        Creer(null);

        var d = Courant;
        menu.EffacerScene();
        menu.ActiverLiaisonPourDefi(d.type);
        if (d.reaction != null) ReactionsChimiques.Choisir(d.reaction);   // réactifs tout prêts, une molécule de chaque
        refusAuDebut = TotalRefus();
        FaireClignoter();
        AfficherBanniere(TexteObjectif(null));
        if (atomManager != null && atomManager.SpawnPoint != null)
            ExplicationLiaison.Afficher(ExplicationsChimie.Defi(Niveaux[niveauCourant].nom, index + 1, Liste.Length, d.objectif, d.consigne, d.indice, d.elements),
                                        atomManager.SpawnPoint.position);
    }

    void FaireClignoter()
    {
        if (BondCompatibilityManager.Instance != null && indexCourant >= 0)
            BondCompatibilityManager.Instance.HighlightElements(Courant.elements);
    }

    int TotalRefus() => (covalent != null ? covalent.RefusSignales : 0) + (ionique != null ? ionique.RefusSignales : 0);
    int Erreurs() => Mathf.Max(0, TotalRefus() - refusAuDebut);

    // ---------- Choix du niveau ----------

    void MontrerNiveaux()
    {
        if (panneauNiveaux != null) Destroy(panneauNiveaux);   // reconstruit : les scores ont pu changer
        panneauNiveaux = new GameObject("ChoixNiveauDefis");
        var titre = EtiquetteChimie.CreerAvecFond("Titre", 3);
        titre.transform.SetParent(panneauNiveaux.transform, false);
        titre.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        titre.alignment = TextAlignmentOptions.Center;
        titre.fontSize = 0.75f;
        titre.rectTransform.sizeDelta = new Vector2(2.4f, 0.4f);
        titre.text = "<b>Défis : choisis ton niveau</b>\n<size=58%><color=#9FB0C8>" +
                     $"{SpriteEtoiles.Texte(3)} sans l'indice de secours et sans erreur   " +
                     $"{SpriteEtoiles.Texte(2)} avec l'un des deux   {SpriteEtoiles.Texte(1)} avec les deux</color></size>";
        titre.transform.localPosition = new Vector3(0f, 0.3f, 0f);

        var proposes = NiveauxProposes;
        for (int i = 0; i < proposes.Length; i++)
        {
            int n = proposes[i];
            var niv = Niveaux[n];
            int total = DefisDe(n).Length;
            int reussis = ReussisNiveau(n);
            string etat = reussis == 0 ? "pas encore commencé" : reussis == total ? "tous réussis" : $"{reussis} réussi{(reussis > 1 ? "s" : "")}";
            if (proposes.Length == 1) etat += " · niveau choisi par l'enseignant";
            EtiquetteChimie.Bouton(panneauNiveaux.transform, $"Niveau_{niv.id}",
                $"<b>{niv.nom}</b>     {SpriteEtoiles.Une} {EtoilesNiveau(n)}/{EtoilesMax(n)}\n" +
                $"<size=62%><color=#9FB0C8>{total} défis : {niv.resume}\n{etat}</color></size>",
                new Vector3(0f, -0.08f - i * 0.38f, 0f), new Vector2(1.6f, 0.34f), 0.55f, () => ChoisirNiveau(n));
        }
        bool profils = Eleves.Nombre > 0;
        Vector3 placeEnseignant = new Vector3(profils ? 0.56f : 0f, -0.08f - proposes.Length * 0.38f + 0.08f, 0f);
        EtiquetteChimie.Bouton(panneauNiveaux.transform, "BoutonEnseignant", "<color=#9FB0C8>Enseignant</color>",
            placeEnseignant, new Vector2(profils ? 0.48f : 0.75f, 0.12f), 0.36f, OuvrirEnseignant);
        if (profils)
            EtiquetteChimie.AjusterTexte(EtiquetteChimie.Bouton(panneauNiveaux.transform, "BoutonEleve",
                $"<color=#FFC857><b>{Eleves.Nom(Eleves.Courant)}</b></color>  <color=#9FB0C8>· changer d'élève</color>",
                new Vector3(-0.26f, placeEnseignant.y, 0f), new Vector2(1.08f, 0.12f), 0.36f, DemanderEleve));

        if (atomManager != null && atomManager.SpawnPoint != null)
        {
            var sp = atomManager.SpawnPoint;
            panneauNiveaux.transform.position = sp.position + Vector3.up * 0.6f + sp.forward * 0.6f;   // comme le choix des réactions
        }
        EtiquetteChimie.TournerVersJoueur(panneauNiveaux.transform);
        panneauNiveaux.SetActive(true);
    }

    /// <summary>Bouton « Enseignant » : le choix du niveau laisse la place au panneau protégé par code.</summary>
    public static void OuvrirEnseignant()
    {
        if (!ChoixOuvert) return;
        Vector3 ici = instance.panneauNiveaux.transform.position;
        instance.panneauNiveaux.SetActive(false);
        Enseignant.Ouvrir(ici, () => { if (instance != null && !Actif) instance.MontrerEleveOuNiveaux(); });
    }

    // ---------- Bannière d'objectif ----------

    string TexteObjectif(string aide)
    {
        int n = niveauCourant;
        return $"<color=#FFC857>{Niveaux[n].nom} · Défi {indexCourant + 1}/{Liste.Length}</color>  {Courant.objectif}\n" +
               (aide != null ? $"<size=70%><color=#9FB0C8>Indice : {aide}</color></size>\n" : "") +
               $"<size=60%><color=#9FB0C8>Score du niveau : {SpriteEtoiles.Une} {EtoilesNiveau(n)}/{EtoilesMax(n)}{(Eleves.Courant != Eleves.Invite ? " · " + Eleves.Nom(Eleves.Courant) : "")}</color></size>";
    }

    void AfficherBanniere(string texte)
    {
        if (banniere == null)
        {
            banniere = EtiquetteChimie.CreerAvecFond("BanniereDefi", 3);
            banniere.fontSize = 0.6f;
            banniere.rectTransform.sizeDelta = new Vector2(3f, 0.3f);
        }
        banniere.text = texte;
        banniere.gameObject.SetActive(true);
        if (atomManager != null && atomManager.SpawnPoint != null)
        {
            // Au-dessus du milieu de la zone où apparaissent les atomes (deux rangées), face au joueur
            var sp = atomManager.SpawnPoint;
            // Défi de réaction : plus haut, l'équation et l'étincelle s'affichent au-dessus des molécules
            bool reaction = indexCourant >= 0 && Courant.reaction != null;
            banniere.transform.position = sp.position + Vector3.up * (reaction ? 1.25f : 0.65f) + sp.forward * 0.6f;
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
            if (!aideAffichee && Time.time - tempsDebutDefi > DelaiAide) AfficherAide();
            if (boutonPasser != null && boutonPasser.gameObject.activeSelf) PlacerBoutonPasser();
            if (!Atteint(Courant)) return;
            if (boutonPasser != null) boutonPasser.gameObject.SetActive(false);
            tempsReussite = Time.time;
            Noter();
            Vector3 ici = atomManager != null && atomManager.SpawnPoint != null ? atomManager.SpawnPoint.position : transform.position;
            RetourSensoriel.Jouer(RetourSensoriel.Evenement.DefiReussi, ici);
            return;
        }

        float reste = DelaiSuivant - (Time.time - tempsReussite);
        bool dernier = indexCourant == Liste.Length - 1;
        if (reste > 0f)
        {
            AfficherBanniere($"<color=#7CFC8A>Bravo ! Défi {indexCourant + 1} réussi</color>  {SpriteEtoiles.Texte(etoilesGagnees)}\n" +
                             $"<size=65%>{RaisonEtoiles()}</size>\n" +
                             $"<size=60%><color=#9FB0C8>" + (dernier ? "C'était le dernier défi du niveau !" : $"Défi suivant dans {Mathf.CeilToInt(reste)} s") + "</color></size>");
            return;
        }
        if (dernier) { Terminer(); return; }
        Lancer(indexCourant + 1);
    }

    /// <summary>3 étoiles, moins une pour l'indice de secours, moins une après trop de liaisons refusées ; record gardé.</summary>
    void Noter()
    {
        int erreurs = Erreurs();
        etoilesGagnees = 3 - (aideAffichee ? 1 : 0) - (erreurs > ErreursTolerees ? 1 : 0);
        recordAvant = Etoiles(Courant.id);
        if (etoilesGagnees > recordAvant)
        {
            PlayerPrefs.SetInt(Eleves.ClePour(PrefixeEtoiles + Courant.id, Eleves.Courant), etoilesGagnees);
            PlayerPrefs.Save();
        }
        Debug.Log($"[Defis] {Niveaux[niveauCourant].nom}, défi {indexCourant + 1} ({Courant.id}) réussi : {etoilesGagnees} étoile(s) " +
                  $"(indice de secours : {(aideAffichee ? "oui" : "non")}, liaisons refusées : {erreurs}, record avant : {recordAvant}).");
    }

    string RaisonEtoiles()
    {
        int erreurs = Erreurs();
        var raisons = new List<string>();
        if (aideAffichee) raisons.Add("tu as eu besoin de l'indice de secours");
        if (erreurs > ErreursTolerees) raisons.Add($"{erreurs} liaisons refusées");
        string texte = raisons.Count == 0 ? "Sans indice ni erreur : score maximum !"
                     : $"{etoilesGagnees} étoile{(etoilesGagnees > 1 ? "s" : "")} : {string.Join(" et ", raisons)}.";
        if (recordAvant > 0 && etoilesGagnees > recordAvant) texte += " Nouveau record !";
        else if (recordAvant > etoilesGagnees) texte += $" Ton record reste {SpriteEtoiles.Texte(recordAvant)}";
        return texte;
    }

    /// <summary>Fin du niveau : bannière et bilan de chaque défi.</summary>
    void Terminer()
    {
        termine = true;
        if (boutonPasser != null) boutonPasser.gameObject.SetActive(false);
        int n = niveauCourant;
        AfficherBanniere($"<color=#7CFC8A>Niveau {Niveaux[n].nom} terminé !</color>  {SpriteEtoiles.Une} {EtoilesNiveau(n)}/{EtoilesMax(n)}\n" +
                         "<size=60%><color=#9FB0C8>Menu, puis Défis : pour améliorer ton score ou changer de niveau</color></size>");
        bool manque = ReussisNiveau(n) < DefisDe(n).Length || EtoilesNiveau(n) < EtoilesMax(n);
        string suite = n + 1 < Niveaux.Length && NiveauxProposes.Contains(n + 1)
            ? $"Prêt pour la suite ? Menu, puis Défis, puis <b>{Niveaux[n + 1].nom}</b>." +
              (manque ? "\nTu peux aussi revenir chercher les étoiles qui manquent : on reprend aux défis pas encore parfaits." : "")
            : manque
                ? "Pour aller chercher les étoiles qui manquent : Menu, puis Défis. On reprend aux défis pas encore parfaits."
                : "Score parfait au plus haut niveau. Bravo !";
        if (atomManager != null && atomManager.SpawnPoint != null)
            ExplicationLiaison.Afficher(ExplicationsChimie.NiveauTermine(Niveaux[n].nom,
                DefisDe(n).Select(d => (d.nom, Etoiles(d.id))).ToList(), EtoilesNiveau(n), EtoilesMax(n), suite),
                atomManager.SpawnPoint.position);
        Debug.Log($"[Defis] Niveau {Niveaux[n].nom} terminé : {EtoilesNiveau(n)}/{EtoilesMax(n)} étoiles.");
    }

    // ---------- Aide : 2e indice et bouton « Passer ce défi » ----------

    void AfficherAide()
    {
        aideAffichee = true;
        AfficherBanniere(TexteObjectif(AtomesNecessaires(Courant)));
        if (boutonPasser == null)
        {
            boutonPasser = EtiquetteChimie.CreerAvecFond("BoutonPasserDefi", 3);
            boutonPasser.fontSize = 0.45f;
            boutonPasser.text = "<color=#FFC857>Passer ce défi »</color>";
            boutonPasser.rectTransform.sizeDelta = new Vector2(0.7f, 0.12f);
            var col = boutonPasser.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(0.7f, 0.12f, 0.02f);
            col.center = new Vector3(0f, 0.06f, 0f);
            var bouton = boutonPasser.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>();
            bouton.selectEntered.AddListener(_ => Passer());
        }
        boutonPasser.gameObject.SetActive(true);
        PlacerBoutonPasser();
    }

    void PlacerBoutonPasser()
    {
        if (banniere == null || boutonPasser == null) return;
        // Sous la bannière ; au-dessus pour un défi de réaction (en dessous, il y a l'équation et l'étincelle)
        bool reaction = Courant.reaction != null;
        boutonPasser.transform.position = banniere.transform.position + (reaction ? Vector3.up * 0.42f : Vector3.down * 0.22f);
        boutonPasser.transform.rotation = banniere.transform.rotation;
    }

    /// <summary>2e indice : de quels atomes a-t-on besoin ? (ex. « il te faut 2 atomes H et 1 atome O »)</summary>
    static string AtomesNecessaires(Defi d)
    {
        if (d.reaction != null) return ReactionsChimiques.AtomesNecessaires(d.reaction);
        if (d.formule == null) return "construis deux molécules d'eau (en tout 2 O et 4 H), puis approche-les.";
        var compte = new List<string>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(d.formule, @"([A-Z][a-z]?)(\d*)"))
        {
            int n = m.Groups[2].Value.Length > 0 ? int.Parse(m.Groups[2].Value) : 1;
            compte.Add($"{n} atome{(n > 1 ? "s" : "")} {m.Groups[1].Value}");
        }
        string liste = compte.Count > 1 ? string.Join(", ", compte.Take(compte.Count - 1)) + " et " + compte.Last() : compte[0];
        return $"il te faut {liste}." + (d.type == MenuManager.EBondType.Ionic ? " Approche chaque atome du métal." : "");
    }

    bool Atteint(Defi d)
    {
        if (d.reaction != null) return ReactionsChimiques.Realisee(d.reaction);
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
