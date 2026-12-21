using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

/// <summary>
/// Mode Réactions chimiques. L'élève choisit une réaction dans une liste ; les réactifs apparaissent tout prêts
/// (une molécule de chaque, déjà formée : ici on ne construit pas de liaisons, on les casse et on les reforme).
/// Il équilibre l'équation en ajoutant des molécules (boutons « + H₂ »…), les rapproche : quand tout y est, une
/// étincelle apparaît. En la touchant, il apporte l'énergie d'activation : les liaisons des réactifs se cassent,
/// les MÊMES atomes se regroupent autrement et forment les produits (rien ne se perd, rien ne se crée). Puis
/// l'équation et le bilan d'énergie s'affichent. Le tableau périodique ne sert pas dans ce mode.
/// Des molécules complètes qui se touchent ne se réorganisent jamais toutes seules : seule l'étincelle déclenche la réaction.
/// </summary>
public class ReactionsChimiques : MonoBehaviour
{
    // ---------------------------------------------------------------- catalogue

    /// <summary>Structure d'une molécule : atomes (le premier est l'atome central) et liaisons.</summary>
    public class Structure
    {
        public string formule;
        public string[] atomes;
        public (int a, int b, int ordre, int energie)[] liaisons;   // energie 0 : énergie moyenne de la table
        public int[] charges;   // ions (réactions acide-base) : charge de chaque atome, null pour une molécule neutre
    }

    public class Reaction
    {
        public string id, nom, anecdote;
        public bool acideBase;   // le premier réactif (l'acide) cède un proton H⁺ au second (la base)
        public (int n, string formule)[] reactifs;
        public (int n, string formule)[] produits;

        /// <summary>Équation équilibrée, ex. « 2 H₂ + O₂ → 2 H₂O ».</summary>
        public string Equation =>
            string.Join(" + ", reactifs.Select(r => Terme(r.n, r.formule))) + " → " +
            string.Join(" + ", produits.Select(p => Terme(p.n, p.formule)));

        /// <summary>Équation à équilibrer, sans coefficients, ex. « H₂ + O₂ → H₂O ».</summary>
        public string Squelette =>
            string.Join(" + ", reactifs.Select(r => Indices(r.formule))) + " → " +
            string.Join(" + ", produits.Select(p => Indices(p.formule)));
    }

    static string Terme(int n, string formule) => (n > 1 ? n + " " : "") + Indices(formule);
    public static string Indices(string formule) =>
        Regex.Replace(Regex.Replace(formule, @"(\d+)", "<sub>$1</sub>"), @"([+-])$", m => m.Value == "+" ? "<sup>+</sup>" : "<sup>−</sup>");

    static Structure S(string formule, string[] atomes, params (int, int, int, int)[] liaisons) =>
        new Structure { formule = formule, atomes = atomes, liaisons = liaisons };

    static Structure Ion(string formule, string[] atomes, int[] charges, params (int, int, int, int)[] liaisons) =>
        new Structure { formule = formule, atomes = atomes, liaisons = liaisons, charges = charges };

    public static readonly Dictionary<string, Structure> Structures = new[]
    {
        S("H2", new[] { "H", "H" }, (0, 1, 1, 0)),
        S("O2", new[] { "O", "O" }, (0, 1, 2, 0)),
        S("N2", new[] { "N", "N" }, (0, 1, 3, 0)),
        S("Cl2", new[] { "Cl", "Cl" }, (0, 1, 1, 0)),
        S("F2", new[] { "F", "F" }, (0, 1, 1, 0)),
        S("CH4", new[] { "C", "H", "H", "H", "H" }, (0, 1, 1, 0), (0, 2, 1, 0), (0, 3, 1, 0), (0, 4, 1, 0)),
        S("H2O", new[] { "O", "H", "H" }, (0, 1, 1, 0), (0, 2, 1, 0)),
        S("HCl", new[] { "Cl", "H" }, (0, 1, 1, 0)),
        S("HF", new[] { "F", "H" }, (0, 1, 1, 0)),
        S("NH3", new[] { "N", "H", "H", "H" }, (0, 1, 1, 0), (0, 2, 1, 0), (0, 3, 1, 0)),
        // Dans CO₂, la liaison C=O vaut 799 kJ/mol (745 en moyenne dans les autres molécules)
        S("CO2", new[] { "C", "O", "O" }, (0, 1, 2, 799), (0, 2, 2, 799)),
        S("H2O2", new[] { "O", "O", "H", "H" }, (0, 1, 1, 0), (0, 2, 1, 0), (1, 3, 1, 0)),
        S("C2H4", new[] { "C", "C", "H", "H", "H", "H" }, (0, 1, 2, 0), (0, 2, 1, 0), (0, 3, 1, 0), (1, 4, 1, 0), (1, 5, 1, 0)),
        S("C2H6", new[] { "C", "C", "H", "H", "H", "H", "H", "H" }, (0, 1, 1, 0), (0, 2, 1, 0), (0, 3, 1, 0), (0, 4, 1, 0), (1, 5, 1, 0), (1, 6, 1, 0), (1, 7, 1, 0)),
        S("CH3Cl", new[] { "C", "Cl", "H", "H", "H" }, (0, 1, 1, 0), (0, 2, 1, 0), (0, 3, 1, 0), (0, 4, 1, 0)),
        // Ions des réactions acide-base : la charge est portée par l'atome central (N⁺ fait 4 liaisons, O⁻ une seule)
        Ion("H3O+", new[] { "O", "H", "H", "H" }, new[] { 1, 0, 0, 0 }, (0, 1, 1, 0), (0, 2, 1, 0), (0, 3, 1, 0)),
        Ion("NH4+", new[] { "N", "H", "H", "H", "H" }, new[] { 1, 0, 0, 0, 0 }, (0, 1, 1, 0), (0, 2, 1, 0), (0, 3, 1, 0), (0, 4, 1, 0)),
        Ion("OH-", new[] { "O", "H" }, new[] { -1, 0 }, (0, 1, 1, 0)),
        Ion("Cl-", new[] { "Cl" }, new[] { -1 }),
    }.ToDictionary(s => s.formule);

    public static readonly Reaction[] Catalogue =
    {
        new Reaction { id = "eau", nom = "Synthèse de l'eau",
            reactifs = new[] { (2, "H2"), (1, "O2") }, produits = new[] { (2, "H2O") },
            anecdote = "C'est la réaction qui propulse l'étage principal de la fusée Ariane et les voitures à hydrogène : elle ne rejette que de l'eau." },
        new Reaction { id = "hcl", nom = "Synthèse du chlorure d'hydrogène",
            reactifs = new[] { (1, "H2"), (1, "Cl2") }, produits = new[] { (2, "HCl") },
            anecdote = "Dissous dans l'eau, le chlorure d'hydrogène donne l'acide chlorhydrique, celui de ton estomac. Le mélange H<sub>2</sub> + Cl<sub>2</sub> explose à la lumière du soleil." },
        new Reaction { id = "hf", nom = "Synthèse du fluorure d'hydrogène",
            reactifs = new[] { (1, "H2"), (1, "F2") }, produits = new[] { (2, "HF") },
            anecdote = "Le fluor est l'élément le plus réactif : avec le dihydrogène, la réaction explose même dans le noir et à −250 °C. Le fluorure d'hydrogène sert à graver le verre." },
        new Reaction { id = "nh3", nom = "Synthèse de l'ammoniac",
            reactifs = new[] { (1, "N2"), (3, "H2") }, produits = new[] { (2, "NH3") },
            anecdote = "C'est le procédé Haber-Bosch : il fabrique les engrais qui nourrissent près de la moitié de l'humanité. La triple liaison N≡N est si solide qu'il faut un catalyseur, 450 °C et 200 fois la pression de l'air." },
        new Reaction { id = "ch4", nom = "Combustion du méthane",
            reactifs = new[] { (1, "CH4"), (2, "O2") }, produits = new[] { (1, "CO2"), (2, "H2O") },
            anecdote = "C'est la flamme bleue de la gazinière et du bec Bunsen du labo. Le CO<sub>2</sub> produit est un gaz à effet de serre : c'est pour cela qu'on cherche à brûler moins de gaz, de pétrole et de charbon." },
        new Reaction { id = "h2o2", nom = "Décomposition de l'eau oxygénée",
            reactifs = new[] { (2, "H2O2") }, produits = new[] { (2, "H2O"), (1, "O2") },
            anecdote = "La liaison O–O de l'eau oxygénée est fragile (146 kJ/mol) : la molécule se décompose toute seule, lentement, surtout à la lumière. C'est pour cela qu'on la vend en flacon opaque. Sur une plaie, une enzyme du sang (la catalase) accélère la réaction : les bulles sont du dioxygène." },
        new Reaction { id = "c2h4", nom = "Hydrogénation de l'éthylène",
            reactifs = new[] { (1, "C2H4"), (1, "H2") }, produits = new[] { (1, "C2H6") },
            anecdote = "La liaison double C=C s'ouvre et chaque carbone accueille un hydrogène. C'est ainsi que l'industrie transforme des huiles végétales liquides en margarine solide, avec un catalyseur au nickel." },
        new Reaction { id = "ch3cl", nom = "Chloration du méthane",
            reactifs = new[] { (1, "CH4"), (1, "Cl2") }, produits = new[] { (1, "CH3Cl"), (1, "HCl") },
            anecdote = "Il faut de la lumière (UV) pour la lancer : elle coupe Cl<sub>2</sub> en deux atomes de chlore très réactifs. Un hydrogène du méthane est remplacé par un chlore : c'est une réaction de substitution." },
        // Réactions acide-base (Brønsted) : un proton H⁺ passe de l'acide à un doublet non liant de la base
        new Reaction { id = "acide_eau", nom = "L'acide chlorhydrique", acideBase = true,
            reactifs = new[] { (1, "HCl"), (1, "H2O") }, produits = new[] { (1, "H3O+"), (1, "Cl-") },
            anecdote = "Le chlorure d'hydrogène se dissout dans l'eau en cédant son proton : on obtient l'acide chlorhydrique, celui de ton estomac (pH 1 à 2). C'est l'ion H<sub>3</sub>O<sup>+</sup> qui rend une solution acide : plus il y en a, plus le pH est bas." },
        new Reaction { id = "nh4cl", nom = "Fumée de chlorure d'ammonium", acideBase = true,
            reactifs = new[] { (1, "HCl"), (1, "NH3") }, produits = new[] { (1, "NH4+"), (1, "Cl-") },
            anecdote = "Ouvre un flacon d'acide chlorhydrique à côté d'un flacon d'ammoniaque : une fumée blanche apparaît entre les deux. Ce sont de minuscules cristaux de chlorure d'ammonium NH<sub>4</sub>Cl, formés par les ions NH<sub>4</sub><sup>+</sup> et Cl<sup>−</sup>. On l'utilise pour souder et dans les piles." },
        new Reaction { id = "ammoniaque", nom = "L'ammoniac, une base", acideBase = true,
            reactifs = new[] { (1, "H2O"), (1, "NH3") }, produits = new[] { (1, "NH4+"), (1, "OH-") },
            anecdote = "Ici, c'est l'eau qui joue le rôle de l'acide : l'ammoniac lui arrache un proton. La solution obtenue, l'ammoniaque, est basique grâce aux ions OH<sup>−</sup> (pH 11) : on s'en sert pour nettoyer les vitres. Seule une petite partie de l'ammoniac réagit." },
        new Reaction { id = "neutralisation", nom = "La neutralisation", acideBase = true,
            reactifs = new[] { (1, "H3O+"), (1, "OH-") }, produits = new[] { (2, "H2O") },
            anecdote = "Un acide et une base se neutralisent : l'ion H<sub>3</sub>O<sup>+</sup> donne son proton à l'ion OH<sup>−</sup>, il reste de l'eau. C'est ainsi qu'agit un médicament contre les brûlures d'estomac. La réaction dégage de la chaleur : le mélange tiédit." },
    };

    public static Reaction Trouver(string id) => Catalogue.FirstOrDefault(r => r.id == id);

    /// <summary>Indice : molécules de réactifs qu'il faut sur la paillasse pour une réaction.</summary>
    public static string AtomesNecessaires(string id)
    {
        var r = Trouver(id);
        if (r == null) return "";
        return $"il faut {Liste(r.reactifs.Select(x => $"{x.n} {Indices(x.formule)}"))} : ajoute ce qui manque avec les boutons +, " +
               "rapproche les molécules et touche l'étincelle.";
    }

    static string Liste(IEnumerable<string> elements)
    {
        var l = elements.ToList();
        return l.Count > 1 ? string.Join(", ", l.Take(l.Count - 1)) + " et " + l.Last() : l.FirstOrDefault() ?? "";
    }

    // ---------------------------------------------------------------- état

    const float DistanceGroupe = 0.9f;   // m : deux molécules dont des atomes sont à moins de 0,9 m sont « rapprochées »
    const float EcartProduits = 1.2f;    // m entre deux molécules produites (au-delà de toute attraction)
    const int MaxAtomes = 16;            // atomes à la fois sur la paillasse

    static ReactionsChimiques instance;
    CovalentBondSystem cov;
    AtomManager atomManager;
    Reaction choisie;
    TextMeshPro etiquette;
    GameObject etincelle, panneauChoix, barre;
    TextMeshPro texteBarre;
    GameObject boutonAutre;
    Reaction proposee;
    List<Molecule> moleculesProposees = new List<Molecule>();
    List<Molecule> excedent = new List<Molecule>();
    Vector3 centreProposition;
    bool enCours;
    float prochainControle;
    float etiquetteFixeJusqua = -1f;
    string messageBarre;
    float messageJusqua = -1f;
    readonly HashSet<string> realisees = new HashSet<string>();

    /// <summary>Vrai si le jeu est en mode Réactions (ou dans un défi de réaction).</summary>
    public static bool ModeActif =>
        MenuManager.Instance != null &&
        MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.Bonding_AtomSelection &&
        MenuManager.Instance.GetCurrentBondType() == MenuManager.EBondType.Reaction;

    public static string Choisie => instance != null && instance.choisie != null ? instance.choisie.id : null;
    public static bool ChoixVisible => instance != null && instance.panneauChoix != null && instance.panneauChoix.activeSelf;
    public static bool BarreVisible => instance != null && instance.barre != null && instance.barre.activeSelf;
    public static string TexteBarre => instance != null && instance.texteBarre != null ? instance.texteBarre.text : "";
    public static string ReactionProposee => instance != null && instance.proposee != null ? instance.proposee.id : null;
    public static bool EtincelleVisible => instance != null && instance.etincelle != null && instance.etincelle.activeSelf;
    public static Vector3 PositionEtincelle => instance != null && instance.etincelle != null ? instance.etincelle.transform.position : Vector3.zero;
    public static string TexteEtat => instance != null && instance.etiquette != null && instance.etiquette.gameObject.activeSelf ? instance.etiquette.text : "";
    public static bool EnCours => instance != null && instance.enCours;
    public static Reaction Derniere { get; private set; }

    /// <summary>
    /// Ce que le panneau d'explication ne doit pas cacher en mode Réactions : le choix des réactions, les emplacements
    /// où les molécules apparaissent (avec leur encombrement), l'étincelle.
    /// </summary>
    public static IEnumerable<(Vector3 centre, float rayon, float poids)> ZonesAGarderVisibles()
    {
        if (instance == null || !ModeActif) yield break;
        if (instance.atomManager == null) instance.atomManager = FindObjectOfType<AtomManager>();   // tout juste créé
        if (instance.atomManager == null || instance.atomManager.SpawnPoint == null) yield break;
        var sp = instance.atomManager.SpawnPoint;
        if (instance.choisie == null)
        {
            // La liste des réactions (même si elle n'apparaît qu'à l'image suivante) : titre et deux colonnes de boutons
            Vector3 c = PositionChoix(sp);
            float bas = 0.06f + ((Catalogue.Length + 1) / 2 - 1) * 0.21f;
            yield return (c + Vector3.up * 0.15f, 0.5f, 1f);
            foreach (float cote in new[] { -0.5f, 0.5f })
            {
                Vector3 colonne = c + sp.right * (cote * ColonneChoix);
                yield return (colonne + Vector3.down * (bas * 0.3f), 0.45f, 1f);
                yield return (colonne + Vector3.down * bas, 0.45f, 1f);
            }
        }
        else
        {
            // Les molécules présentes sont protégées atome par atome ; ici, les prochains emplacements libres
            int rang = 0;
            foreach (var p in instance.EmplacementsLibres().Take(3)) yield return (p, 0.45f, ExplicationLiaison.Poids(rang++));
        }
        if (EtincelleVisible) yield return (PositionEtincelle, 0.2f, 1f);
    }
    public static int NombreReactions { get; private set; }
    public static bool Realisee(string id) => instance != null && instance.realisees.Contains(id);

    /// <summary>Met en route le mode (appelé quand on le choisit dans le menu ou pour un défi).</summary>
    public static void Activer()
    {
        if (instance == null) instance = new GameObject("ReactionsChimiques").AddComponent<ReactionsChimiques>();
    }

    /// <summary>Arrête une réaction en cours, efface la réaction choisie, les panneaux et les réactions réalisées.</summary>
    public static void ToutEffacer()
    {
        if (instance == null) return;
        instance.StopAllCoroutines();
        if (instance.enCours && instance.cov != null)
        {
            instance.cov.AtomesSuspendus.Clear();
            instance.cov.Silencieux = false;
        }
        instance.enCours = false;
        instance.choisie = null;
        instance.proposee = null;
        instance.moleculesProposees.Clear();
        instance.realisees.Clear();
        instance.etiquetteFixeJusqua = -1f;
        instance.MasquerInterface();
        foreach (var kv in instance.etiquettesIons) if (kv.Value != null) Destroy(kv.Value.gameObject);
        instance.etiquettesIons.Clear();
        foreach (var a in charges.Keys.ToList()) DefinirCharge(a, 0);
        charges.Clear();
    }

    /// <summary>Choisit la réaction : ses réactifs apparaissent, une molécule de chaque (bouton du panneau, ou un défi).</summary>
    public static void Choisir(string id)
    {
        Activer();
        var r = Trouver(id);
        if (r == null) return;
        instance.Preparer();
        instance.choisie = r;
        foreach (var (_, f) in r.reactifs) AjouterMolecule(f);
        instance.panneauChoix?.SetActive(false);
        instance.MontrerBarre();
        if (!Defis.Actif && instance.atomManager != null && instance.atomManager.SpawnPoint != null)
            ExplicationLiaison.Afficher(ExplicationsChimie.ReactionChoisie(r.nom, r.Squelette), instance.atomManager.SpawnPoint.position);
        Debug.Log($"[Reactions] Réaction choisie : {r.nom}");
    }

    /// <summary>Ajoute une molécule toute faite (ex. "H2") sur la paillasse. Faux s'il n'y a plus de place.</summary>
    public static bool AjouterMolecule(string formule)
    {
        if (instance == null || !Structures.TryGetValue(formule, out var s)) return false;
        instance.Preparer();
        var am = instance.atomManager;
        if (am == null || instance.cov == null) return false;
        if (am.GetActiveAtomCount() + s.atomes.Length > MaxAtomes)
        { instance.Message("Plus de place : jette une molécule dans la corbeille (rouge, au sol)."); return false; }
        var place = instance.EmplacementLibre();
        if (!place.HasValue)
        { instance.Message("Plus de place : rapproche les molécules ou jette-en une dans la corbeille."); return false; }

        var positions = Positions(s, place.Value, instance.Droite(place.Value));
        var atomes = new AtomController[s.atomes.Length];
        instance.cov.Silencieux = true;   // pas d'explication de liaison covalente : la molécule est déjà formée
        for (int i = 0; i < s.atomes.Length; i++)
        {
            var go = am.AjouterAtomeA(s.atomes[i], positions[i]);
            atomes[i] = go != null ? go.GetComponent<AtomController>() : null;
            if (s.charges != null) DefinirCharge(atomes[i], s.charges[i]);
        }
        foreach (var l in s.liaisons)
            if (atomes[l.a] != null && atomes[l.b] != null) instance.cov.Lier(atomes[l.a], atomes[l.b], l.ordre);
        instance.cov.Silencieux = false;
        instance.prochainControle = 0f;
        return atomes.All(a => a != null);
    }

    /// <summary>Déclenche la réaction proposée (étincelle touchée). Renvoie faux s'il n'y en a pas.</summary>
    public static bool Declencher()
    {
        if (instance == null || instance.enCours || instance.proposee == null || !ModeActif) return false;
        if (instance.moleculesProposees.Any(m => m.atoms.Any(a => a == null))) return false;
        var r = instance.proposee;
        instance.StartCoroutine(r.acideBase
            ? instance.ReagirAcideBase(r, instance.moleculesProposees.ToList(), instance.excedent.ToList(), instance.centreProposition)
            : instance.Reagir(r, instance.moleculesProposees.ToList(), instance.excedent.ToList(), instance.centreProposition));
        return true;
    }

    void Preparer()
    {
        if (cov == null) cov = FindObjectOfType<CovalentBondSystem>();
        if (atomManager == null) atomManager = FindObjectOfType<AtomManager>();
    }

    // ---------------------------------------------------------------- paillasse : emplacements des molécules

    // 8 emplacements de molécule : 4 colonnes à 1,6 m, 2 rangées à 1,4 m (la 2e plus près du joueur).
    // Assez écartés pour que deux molécules posées ne soient pas « rapprochées » : c'est l'élève qui les approche.
    static readonly Vector2[] Emplacements =
    {
        new Vector2(-0.8f, 0f), new Vector2(0.8f, 0f), new Vector2(-2.4f, 0f), new Vector2(2.4f, 0f),
        new Vector2(-0.8f, 1.4f), new Vector2(0.8f, 1.4f), new Vector2(-2.4f, 1.4f), new Vector2(2.4f, 1.4f),
    };

    Vector3? EmplacementLibre()
    {
        foreach (var p in EmplacementsLibres()) return p;
        return null;
    }

    IEnumerable<Vector3> EmplacementsLibres()
    {
        var sp = atomManager.SpawnPoint;
        var atomes = atomManager.GetActiveAtoms().Where(a => a != null).Select(a => a.transform.position).ToList();
        foreach (var e in Emplacements)
        {
            Vector3 p = sp.position + sp.right * e.x + sp.forward * e.y;
            if (atomes.All(a => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(p.x, p.z)) > 0.8f)) yield return p;
        }
    }

    static Vector3 PositionChoix(Transform sp) => sp.position + Vector3.up * 0.6f + sp.forward * 0.6f;
    const float ColonneChoix = 1.08f;   // m entre les deux colonnes de la liste des réactions

    /// <summary>Axe horizontal, de gauche à droite pour le joueur.</summary>
    Vector3 Droite(Vector3 depuis)
    {
        var cam = Camera.main;
        Vector3 versJoueur = cam != null ? cam.transform.position - depuis : Vector3.back;
        versJoueur.y = 0f;
        if (versJoueur.sqrMagnitude < 1e-4f) versJoueur = Vector3.back;
        return Vector3.Cross(Vector3.up, versJoueur.normalized).normalized;
    }

    /// <summary>Atomes d'une molécule autour de son centre : deux atomes côte à côte, sinon l'atome central entouré des autres.</summary>
    static Vector3[] Positions(Structure s, Vector3 c, Vector3 droite)
    {
        var pos = new Vector3[s.atomes.Length];
        if (s.atomes.Length == 2)
        {
            pos[0] = c - droite * (GeometrieMolecule.Longueur / 2f);
            pos[1] = c + droite * (GeometrieMolecule.Longueur / 2f);
            return pos;
        }
        pos[0] = c;
        int n = s.atomes.Length - 1;
        for (int i = 0; i < n; i++)
        {
            float angle = (i * 360f / n + (n == 2 ? 0f : 90f)) * Mathf.Deg2Rad;
            pos[i + 1] = c + (droite * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * GeometrieMolecule.Longueur;
        }
        return pos;
    }

    // ---------------------------------------------------------------- détection

    void Update()
    {
        SuivreIons();
        if (!ModeActif)
        {
            if (!enCours) MasquerInterface();
            return;
        }
        Preparer();
        // Panneau de choix tant qu'aucune réaction n'est choisie, sinon la paillasse et ses boutons
        if (choisie == null) { if (!ChoixVisible) MontrerChoix(); }
        else if (!BarreVisible) MontrerBarre();
        if (panneauChoix != null && panneauChoix.activeSelf) EtiquetteChimie.TournerVersJoueur(panneauChoix.transform);
        if (barre != null && barre.activeSelf) EtiquetteChimie.TournerVersJoueur(barre.transform);
        if (etiquette != null && etiquette.gameObject.activeSelf) EtiquetteChimie.TournerVersJoueur(etiquette.transform);
        if (etincelle != null && etincelle.activeSelf) AnimerEtincelle();
        if (enCours || Time.time < prochainControle) return;
        prochainControle = Time.time + 0.25f;
        Analyser();
    }

    void Analyser()
    {
        if (cov == null) return;
        var completes = cov.Molecules.Where(CovalentBondSystem.EstComplete).ToList();
        MettreAJourBarre(completes);

        Reaction trouvee = null, pourManque = null;
        List<Molecule> utilisees = null, groupeChoisi = null, groupeManque = null;
        string manque = null;
        List<Molecule> groupeInerte = null, etrangers = null;
        foreach (var groupe in Groupes(completes))
        {
            // Un réactif de la réaction choisie rapproché d'une molécule qui n'en est pas un (un produit) : rien ne se passe
            if (choisie != null && groupe.Count >= 2 && groupeInerte == null)
            {
                var cles = choisie.reactifs.Select(x => CleFormule(x.formule)).ToList();
                var autres = groupe.Where(m => !cles.Contains(Cle(m))).ToList();
                if (autres.Count > 0 && autres.Count < groupe.Count) { groupeInerte = groupe; etrangers = autres; }
            }
            var parCle = groupe.GroupBy(Cle).ToDictionary(g => g.Key, g => g.ToList());
            Vector3 centreGroupe = Centre(groupe);
            foreach (var r in Catalogue)
            {
                bool tout = r.reactifs.All(x => parCle.TryGetValue(CleFormule(x.formule), out var l) && l.Count >= x.n);
                if (tout)
                {
                    int n = r.reactifs.Sum(x => x.n);
                    if (trouvee != null && n <= utilisees.Count) continue;
                    trouvee = r;
                    groupeChoisi = groupe;
                    utilisees = r.reactifs.SelectMany(x => parCle[CleFormule(x.formule)]
                        .OrderBy(m => Vector3.Distance(Centre(new[] { m }), centreGroupe)).Take(x.n)).ToList();
                }
                // Il manque une molécule : le groupe ne contient que des réactifs de cette réaction (au moins deux sortes)
                else if (parCle.Count >= 2 && parCle.Keys.All(k => r.reactifs.Any(x => CleFormule(x.formule) == k)))
                {
                    pourManque = r;
                    groupeManque = groupe;
                    manque = Liste(r.reactifs
                        .Select(x => (x.formule, n: x.n - (parCle.TryGetValue(CleFormule(x.formule), out var l) ? l.Count : 0)))
                        .Where(x => x.n > 0).Select(x => $"{x.n} {Indices(x.formule)}"));
                }
            }
        }

        if (Time.time < etiquetteFixeJusqua) return;   // l'équation de la réaction qui vient d'avoir lieu reste affichée
        if (trouvee != null)
        {
            proposee = trouvee;
            moleculesProposees = utilisees;
            excedent = groupeChoisi.Except(utilisees).ToList();
            centreProposition = Centre(utilisees);
            AfficherEtiquette(centreProposition + Vector3.up * 0.8f,
                $"<b>{trouvee.Equation}</b>\n<size=75%>Touche l'<color=#FFD54A>étincelle</color> pour déclencher la réaction</size>");
            MontrerEtincelle(centreProposition + Vector3.up * 0.45f);
        }
        else
        {
            proposee = null;
            moleculesProposees.Clear();
            if (etincelle != null) etincelle.SetActive(false);
            if (pourManque != null)
                AfficherEtiquette(Centre(groupeManque) + Vector3.up * 0.7f,
                    $"Pour <b>{pourManque.Equation}</b>\n<size=80%>il manque : <color=#FFC857>{manque}</color></size>");
            else if (groupeInerte != null)
                AfficherEtiquette(Centre(groupeInerte) + Vector3.up * 0.7f, TexteInerte(groupeInerte, etrangers));
            else if (etiquette != null) etiquette.gameObject.SetActive(false);
        }
    }

    static string Cle(Molecule m)
    {
        var atomes = m.atoms.Where(a => a != null).ToList();
        int q = atomes.Sum(Charge);
        return FormuleChimique.CleHill(atomes.Select(CovalentBondSystem.ElementDeAtome)) + (q > 0 ? "+" : q < 0 ? "-" : "");
    }

    /// <summary>Clé d'une formule écrite, charge comprise : "NH4+" -> "H4N+".</summary>
    static string CleFormule(string f) => FormuleChimique.CleHill(f) + (f.EndsWith("+") ? "+" : f.EndsWith("-") ? "-" : "");

    /// <summary>Formule à afficher pour une clé : celle du catalogue si on la connaît (NH₃ plutôt que H₃N).</summary>
    static string Afficher(string cle) => Indices(Structures.Values.FirstOrDefault(s => CleFormule(s.formule) == cle)?.formule ?? cle);

    static Vector3 Centre(IEnumerable<Molecule> ms)
    {
        var pos = ms.SelectMany(m => m.atoms.Where(a => a != null)).Select(a => a.transform.position).ToList();
        return pos.Count > 0 ? pos.Aggregate(Vector3.zero, (s, p) => s + p) / pos.Count : Vector3.zero;
    }

    /// <summary>Groupes de molécules rapprochées (des atomes à moins de DistanceGroupe les uns des autres).</summary>
    /// <summary>Étiquette « rien ne se passe » : quelle molécule ne réagit pas, et quoi rapprocher à la place.</summary>
    string TexteInerte(List<Molecule> groupe, List<Molecule> autres)
    {
        string Formule(Molecule m) => CovalentBondSystem.FormuleDe(m).formule;
        var noms = autres.Select(Formule).Distinct().ToList();
        var reactifs = groupe.Except(autres).Select(Formule).Distinct().ToList();
        bool plusieurs = noms.Count > 1;
        return $"<b>{Liste(noms)} + {Liste(reactifs)} : rien ne se passe</b>\n<size=80%>" +
               $"{Liste(noms)} {(plusieurs ? "sont des produits" : "est un produit")} : {(plusieurs ? "leurs" : "ses")} liaisons sont stables, " +
               $"{(plusieurs ? "ils ne réagissent" : "il ne réagit")} pas avec {Liste(reactifs)}.\n" +
               $"Pour <color=#FFC857>{choisie.Squelette}</color>, rapproche seulement {Liste(choisie.reactifs.Select(x => Indices(x.formule)))}.</size>";
    }

    static List<List<Molecule>> Groupes(List<Molecule> ms)
    {
        var parent = Enumerable.Range(0, ms.Count).ToArray();
        int Racine(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        for (int i = 0; i < ms.Count; i++)
            for (int j = i + 1; j < ms.Count; j++)
                if (DistanceMin(ms[i], ms[j]) < DistanceGroupe) parent[Racine(i)] = Racine(j);
        return Enumerable.Range(0, ms.Count).GroupBy(Racine).Select(g => g.Select(i => ms[i]).ToList()).ToList();
    }

    static float DistanceMin(Molecule a, Molecule b)
    {
        float d = float.MaxValue;
        foreach (var x in a.atoms) foreach (var y in b.atoms)
            if (x != null && y != null) d = Mathf.Min(d, Vector3.Distance(x.transform.position, y.transform.position));
        return d;
    }

    // ---------------------------------------------------------------- la réaction

    IEnumerator Reagir(Reaction r, List<Molecule> reactifs, List<Molecule> enTrop, Vector3 centre)
    {
        enCours = true;
        proposee = null;
        etincelle.SetActive(false);
        ExplicationLiaison.Masquer();

        var atomes = reactifs.SelectMany(m => m.atoms.Where(a => a != null)).Distinct().ToList();
        var cassees = reactifs.SelectMany(m => m.bonds.Where(b => b.estFormee && b.atome1 != null && b.atome2 != null))
            .Select(b => (CovalentBondSystem.ElementDeAtome(b.atome1), CovalentBondSystem.ElementDeAtome(b.atome2), b.ordreLiaison, 0)).ToList();
        var structures = r.produits.SelectMany(p => Enumerable.Repeat(Structures[p.formule], p.n)).ToList();
        var formees = structures
            .SelectMany(s => s.liaisons.Select(l => (ElementsChimiques.Trouver(s.atomes[l.a]), ElementsChimiques.Trouver(s.atomes[l.b]), l.ordre, l.energie))).ToList();
        var bilan = ExplicationsChimie.BilanEnergie(cassees, formees);
        var avant = atomes.GroupBy(a => CovalentBondSystem.ElementDeAtome(a).Symbole).ToDictionary(g => g.Key, g => g.Count());
        string exces = enTrop.Count > 0 ? Liste(enTrop.GroupBy(Cle).Select(g => $"{g.Count()} {Afficher(g.Key)}")) : null;

        // 1. L'étincelle casse les liaisons des réactifs
        cov.Silencieux = true;
        foreach (var a in atomes) cov.AtomesSuspendus.Add(a);
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Etincelle, centre, atomes.Select(a => a.gameObject).ToArray());
        StartCoroutine(Eclair(centre));
        AfficherEtiquette(centre + Vector3.up * 0.8f,
            $"<b>1. Casser les liaisons</b>\n<size=75%>l'étincelle apporte l'énergie : {bilan.casser} kJ/mol absorbés</size>");
        cov.RompreLiaisonsEntre(atomes);
        foreach (var a in atomes) Figer(a);
        var depart = atomes.ToDictionary(a => a, a => a.transform.position);
        var ecartees = atomes.ToDictionary(a => a, a =>
        {
            Vector3 d = a.transform.position - centre;
            if (d.sqrMagnitude < 1e-4f) d = Random.onUnitSphere;
            return a.transform.position + d.normalized * 0.3f;
        });
        yield return Deplacer(depart, ecartees, 0.7f);
        yield return new WaitForSeconds(1.0f);

        // 2. Les mêmes atomes se regroupent autrement
        Vector3 droite = Droite(centre);
        var place = new Dictionary<AtomController, Vector3>();
        var parProduit = new List<(Structure s, AtomController[] a)>();
        var libres = new List<AtomController>(atomes);
        for (int k = 0; k < structures.Count; k++)
        {
            var s = structures[k];
            var positions = Positions(s, centre + droite * ((k - (structures.Count - 1) / 2f) * EcartProduits), droite);
            var choisis = new AtomController[s.atomes.Length];
            for (int i = 0; i < s.atomes.Length; i++)
            {
                var a = libres.Where(x => x != null && CovalentBondSystem.ElementDeAtome(x).Symbole == s.atomes[i])
                              .OrderBy(x => Vector3.Distance(x.transform.position, positions[i])).FirstOrDefault();
                if (a == null) { Debug.LogWarning($"[Reactions] atome {s.atomes[i]} manquant pour {s.formule}"); continue; }
                libres.Remove(a);
                choisis[i] = a;
                place[a] = positions[i];
            }
            parProduit.Add((s, choisis));
        }
        AfficherEtiquette(centre + Vector3.up * 0.8f,
            $"<b>2. Former de nouvelles liaisons</b>\n<size=75%>les mêmes atomes se réassocient : {bilan.former} kJ/mol libérés</size>");
        yield return Deplacer(atomes.Where(a => a != null).ToDictionary(a => a, a => a.transform.position), place, 1.2f);

        foreach (var (s, a) in parProduit)
            foreach (var l in s.liaisons)
                if (a[l.a] != null && a[l.b] != null) cov.Lier(a[l.a], a[l.b], l.ordre);
        foreach (var a in atomes) cov.AtomesSuspendus.Remove(a);
        cov.Silencieux = false;

        // 3. Bilan
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Reaction, centre, atomes.Where(a => a != null).Select(a => a.gameObject).ToArray());
        Derniere = r;
        NombreReactions++;
        realisees.Add(r.id);
        int delta = bilan.former - bilan.casser;
        AfficherEtiquette(centre + Vector3.up * 0.8f,
            $"<b>{r.Equation}</b>\n<size=75%>" + (delta >= 0
                ? $"<color=#FF9F43>réaction exothermique : {delta} kJ/mol libérés</color>"
                : $"<color=#6EC6FF>réaction endothermique : {-delta} kJ/mol absorbés</color>") + "</size>");
        etiquetteFixeJusqua = Time.time + 6f;
        ExplicationLiaison.Afficher(ExplicationsChimie.Reaction(r.nom, r.Equation, r.anecdote, bilan.detailCasser, bilan.casser,
            bilan.detailFormer, bilan.former, avant, exces), centre);
        enCours = false;
        Debug.Log($"[Reactions] {r.nom} : {Regex.Replace(r.Equation, "<[^>]+>", "")} (casser {bilan.casser}, former {bilan.former} kJ/mol)");
    }

    // ---------------------------------------------------------------- réactions acide-base

    /// <summary>
    /// Réaction acide-base : pas d'étincelle qui casse tout, un seul proton H⁺ change de molécule. Le doublet non liant
    /// de la base (points roses) attire un H de l'acide ; la liaison de ce H se casse (l'atome qui le retenait garde les
    /// deux électrons) et le doublet devient la nouvelle liaison. Les charges apparaissent : NH₄⁺ et Cl⁻…
    /// </summary>
    IEnumerator ReagirAcideBase(Reaction r, List<Molecule> reactifs, List<Molecule> enTrop, Vector3 centre)
    {
        var acide = reactifs[0];
        var basique = reactifs[1];
        var accepteur = basique.atoms.Where(a => a != null && Symbole(a) != "H").OrderByDescending(DoubletsVisibles.Nombre).FirstOrDefault();
        var proton = accepteur == null ? null : acide.atoms.Where(a => a != null && Symbole(a) == "H")
            .OrderBy(a => Vector3.Distance(a.transform.position, accepteur.transform.position)).FirstOrDefault();
        var donneur = proton == null ? null : acide.bonds.Where(b => b.estFormee && (b.atome1 == proton || b.atome2 == proton))
            .Select(b => b.atome1 == proton ? b.atome2 : b.atome1).FirstOrDefault();
        if (accepteur == null || proton == null || donneur == null || DoubletsVisibles.Nombre(accepteur) == 0)
        {
            Debug.LogWarning($"[Reactions] {r.id} : pas de proton ou pas de doublet pour le capter");
            yield break;
        }

        enCours = true;
        proposee = null;
        etincelle.SetActive(false);
        ExplicationLiaison.Masquer();
        var atomes = reactifs.SelectMany(m => m.atoms.Where(a => a != null)).Distinct().ToList();
        var avant = atomes.GroupBy(Symbole).ToDictionary(g => g.Key, g => g.Count());
        string formuleAcide = FormuleAffichee(acide.atoms), formuleBase = FormuleAffichee(basique.atoms);
        string exces = enTrop.Count > 0 ? Liste(enTrop.GroupBy(Cle).Select(g => $"{g.Count()} {Afficher(g.Key)}")) : null;
        string sA = Symbole(accepteur), sD = Symbole(donneur);

        cov.Silencieux = true;
        foreach (var a in atomes) { cov.AtomesSuspendus.Add(a); Figer(a); }
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Etincelle, centre, atomes.Select(a => a.gameObject).ToArray());

        // 1. L'acide s'approche : son H face au doublet de la base
        var doublets = new List<Vector3>();
        DoubletsVisibles.Directions(basique, accepteur, doublets);
        Vector3 pa = accepteur.GetNoyauPosition();
        Vector3 versH = proton.transform.position - pa;
        Vector3 doublet = doublets.Count > 0 ? doublets.OrderByDescending(d => Vector3.Dot(d, versH)).First() : versH.normalized;
        AfficherEtiquette(centre + Vector3.up * 0.8f,
            $"<b>1. Le doublet attire un proton</b>\n<size=75%>le doublet non liant de {sA} (points roses) attire un H<sup>+</sup> de {formuleAcide}</size>");
        // La base tourne sur elle-même pour présenter son doublet à l'acide, qui avance vers elle en ligne droite
        // (sans détour : rien ne passe à travers les tables ni ne bouscule les objets du labo)
        Vector3 axe = versH.sqrMagnitude > 1e-6f ? versH.normalized : Vector3.up;
        Quaternion tourne = Quaternion.FromToRotation(doublet, axe);
        Vector3 pivot = accepteur.transform.position;
        Vector3 decalage = pa + axe * (GeometrieMolecule.Longueur * 1.9f) - proton.transform.position;
        var depart = acide.atoms.Concat(basique.atoms).Where(a => a != null).Distinct().ToDictionary(a => a, a => a.transform.position);
        var arrivee = depart.ToDictionary(kv => kv.Key, kv => acide.atoms.Contains(kv.Key)
            ? kv.Value + decalage : pivot + tourne * (kv.Value - pivot));
        yield return Deplacer(depart, arrivee, 1.0f);
        yield return new WaitForSeconds(0.8f);

        // 2. Le proton change de molécule (les charges d'abord : les étiquettes en tiennent compte)
        AfficherEtiquette(centre + Vector3.up * 0.8f,
            $"<b>2. Le proton H<sup>+</sup> change de molécule</b>\n<size=75%>la liaison {sD}–H se casse, {sD} garde ses deux électrons ; " +
            $"le doublet de {sA} devient la liaison {sA}–H</size>");
        DefinirCharge(donneur, Charge(donneur) - 1);
        DefinirCharge(accepteur, Charge(accepteur) + 1);
        cov.RompreLiaisonsEntre(new List<AtomController> { donneur, proton });
        Figer(proton);
        var departH = new Dictionary<AtomController, Vector3> { [proton] = proton.transform.position };
        yield return Deplacer(departH, new Dictionary<AtomController, Vector3> { [proton] = pa + axe * GeometrieMolecule.Longueur }, 0.8f);
        cov.Lier(accepteur, proton, 1);

        // 3. Les deux ions (ou molécules) s'écartent un peu
        var reste = cov.MoleculeDe(donneur)?.atoms.Where(a => a != null).ToList() ?? new List<AtomController> { donneur };
        Vector3 ecart = donneur.transform.position - pa; ecart.y = 0f;
        ecart = (ecart.sqrMagnitude < 1e-4f ? Droite(centre) : ecart.normalized) * 0.35f;
        var departReste = reste.ToDictionary(a => a, a => a.transform.position);
        yield return Deplacer(departReste, departReste.ToDictionary(kv => kv.Key, kv => kv.Value + ecart), 0.6f);
        foreach (var a in atomes) cov.AtomesSuspendus.Remove(a);
        cov.Silencieux = false;

        // 4. Bilan
        string produitAcide = FormuleAffichee(reste), produitBase = FormuleAffichee(cov.MoleculeDe(accepteur)?.atoms ?? new List<AtomController> { accepteur });
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Reaction, centre, atomes.Where(a => a != null).Select(a => a.gameObject).ToArray());
        Derniere = r;
        NombreReactions++;
        realisees.Add(r.id);
        AfficherEtiquette(centre + Vector3.up * 0.8f,
            $"<b>{r.Equation}</b>\n<size=75%><color=#7FD8FF>réaction acide-base : un proton H<sup>+</sup> a changé de molécule</color></size>");
        etiquetteFixeJusqua = Time.time + 6f;
        ExplicationLiaison.Afficher(ExplicationsChimie.AcideBase(r.nom, r.Equation, r.anecdote, formuleAcide, formuleBase,
            produitAcide, produitBase, sD, sA, avant, exces), centre);
        enCours = false;
        Debug.Log($"[Reactions] {r.nom} : {Regex.Replace(r.Equation, "<[^>]+>", "")} (proton de {sD} vers {sA})");
    }

    static string Symbole(AtomController a) => CovalentBondSystem.ElementDeAtome(a)?.Symbole ?? "?";

    /// <summary>Formule (texte riche) d'un groupe d'atomes, ion compris : NH₄⁺, Cl⁻, H₂O.</summary>
    static string FormuleAffichee(IEnumerable<AtomController> atomes)
    {
        var l = atomes.Where(a => a != null).ToList();
        int q = l.Sum(Charge);
        if (l.Any(a => Charge(a) != 0)) return NomIon(l.Select(CovalentBondSystem.ElementDeAtome), q).formule;
        return FormuleChimique.Molecule(l.Select(CovalentBondSystem.ElementDeAtome)).formule;
    }

    // ---------------------------------------------------------------- ions : charges et étiquettes

    static readonly Dictionary<AtomController, int> charges = new Dictionary<AtomController, int>();
    readonly Dictionary<AtomController, TextMeshPro> etiquettesIons = new Dictionary<AtomController, TextMeshPro>();

    /// <summary>Charge d'un atome (0, ou ±1 dans un ion formé par une réaction acide-base).</summary>
    public static int Charge(AtomController a) => a != null && charges.TryGetValue(a, out int q) ? q : 0;

    /// <summary>Ions d'un seul atome (Cl⁻), hors de toute molécule.</summary>
    public static IEnumerable<AtomController> IonsSeuls =>
        instance != null ? instance.etiquettesIons.Keys.Where(a => a != null) : Enumerable.Empty<AtomController>();

    /// <summary>
    /// Change la charge d'un atome, et le nombre de liaisons qu'il fait : N⁺ en fait 4 (NH₄⁺), O⁺ 3 (H₃O⁺),
    /// O⁻ une seule (OH⁻), Cl⁻ aucune. Ainsi ces ions sont « complets » et ne s'accrochent à rien.
    /// </summary>
    static void DefinirCharge(AtomController a, int q)
    {
        if (a == null) return;
        int avant = Charge(a);
        if (q == avant) return;
        a.valence += q - avant;
        if (q == 0) charges.Remove(a); else charges[a] = q;
    }

    static readonly Dictionary<string, (string formule, string nom)> Ions = new Dictionary<string, (string, string)>
    {
        ["H3O+"] = ("H3O+", "ion oxonium"),
        ["H4N+"] = ("NH4+", "ion ammonium"),
        ["HO-"] = ("OH-", "ion hydroxyde"),
        ["Cl-"] = ("Cl-", "ion chlorure"),
        ["F-"] = ("F-", "ion fluorure"),
    };

    /// <summary>Formule (texte riche) et nom d'un ion.</summary>
    public static (string formule, string nom) NomIon(IEnumerable<ElementChimique> atomes, int charge)
    {
        string signe = charge > 0 ? "+" : charge < 0 ? "-" : "";
        string cle = FormuleChimique.CleHill(atomes) + signe;
        if (Ions.TryGetValue(cle, out var connu)) return (Indices(connu.formule), connu.nom);
        return (Indices(cle), null);
    }

    /// <summary>Étiquette d'un ion : formule avec sa charge, nom, signe de la charge.</summary>
    public static string TexteIon(IEnumerable<ElementChimique> atomes, int charge)
    {
        var (formule, nom) = NomIon(atomes, charge);
        string etat = charge > 0 ? "ion positif : il a capté un proton H<sup>+</sup>" : "ion négatif : il a cédé un proton H<sup>+</sup>";
        return $"<b>{formule}</b>" + (nom != null ? $"\n<size=70%>{nom}</size>" : "") + $"\n<size=55%><color=#7FD8FF>{etat}</color></size>";
    }

    /// <summary>Un ion d'un seul atome (Cl⁻) a sa propre étiquette, à la place du nom de l'élément.</summary>
    void SuivreIons()
    {
        if (charges.Count == 0 && etiquettesIons.Count == 0) return;
        Preparer();
        if (cov == null) return;
        foreach (var a in charges.Keys.Where(a => a == null).ToList()) charges.Remove(a);
        foreach (var a in charges.Keys)
            if (!etiquettesIons.ContainsKey(a) && cov.MoleculeDe(a) == null)
            {
                var t = EtiquetteChimie.CreerAvecFond("MoleculeName", 1);   // même nom que les étiquettes de molécule (nettoyage)
                t.text = TexteIon(new[] { CovalentBondSystem.ElementDeAtome(a) }, Charge(a));
                etiquettesIons[a] = t;
                cov.NomAtomeVisible(a, false);
            }
        foreach (var a in etiquettesIons.Keys.ToList())
        {
            var t = etiquettesIons[a];
            if (a == null || t == null || Charge(a) == 0 || cov.MoleculeDe(a) != null)
            {
                if (t != null) Destroy(t.gameObject);
                etiquettesIons.Remove(a);
                if (a != null && cov.MoleculeDe(a) == null) cov.NomAtomeVisible(a, true);
                continue;
            }
            EtiquetteChimie.Placer(t, new[] { a.GetNoyauTransform() });
        }
    }

    IEnumerator Deplacer(Dictionary<AtomController, Vector3> depart, Dictionary<AtomController, Vector3> arrivee, float duree)
    {
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duree);
            foreach (var kv in arrivee)
                if (kv.Key != null && depart.TryGetValue(kv.Key, out var d))
                    kv.Key.transform.position = Vector3.Lerp(d, kv.Value, k);
            yield return null;
        }
        foreach (var kv in arrivee)
            if (kv.Key != null) kv.Key.transform.position = kv.Value;
    }

    static void Figer(AtomController a)
    {
        var rb = a != null ? a.GetComponent<Rigidbody>() : null;
        if (rb == null) return;
        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
    }

    // ---------------------------------------------------------------- panneau de choix et paillasse

    void MontrerChoix()
    {
        if (atomManager == null || atomManager.SpawnPoint == null) return;
        if (panneauChoix == null)
        {
            panneauChoix = new GameObject("ChoixReaction");
            var titre = EtiquetteChimie.CreerAvecFond("Titre", 3);
            titre.transform.SetParent(panneauChoix.transform, false);
            titre.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            titre.alignment = TextAlignmentOptions.Center;
            titre.fontSize = 0.6f;
            titre.rectTransform.sizeDelta = new Vector2(1.6f, 0.2f);
            titre.text = "<b>Choisis une réaction</b>\n<size=65%><color=#9FB0C8>vise une équation et appuie sur la gâchette</color></size>";
            titre.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            // Deux colonnes : la liste reste au-dessus de la paillasse
            for (int i = 0; i < Catalogue.Length; i++)
            {
                var r = Catalogue[i];
                Vector3 p = new Vector3(((i % 2) - 0.5f) * ColonneChoix, -0.06f - (i / 2) * 0.21f, 0f);
                EtiquetteChimie.Bouton(panneauChoix.transform, $"Choix_{r.id}", $"<b>{r.Squelette}</b>\n<size=65%><color=#9FB0C8>{r.nom}</color></size>",
                       p, new Vector2(1.0f, 0.18f), 0.4f, () => Choisir(r.id));
            }
        }
        barre?.SetActive(false);
        var sp = atomManager.SpawnPoint;
        panneauChoix.transform.position = PositionChoix(sp);
        panneauChoix.SetActive(true);
        EtiquetteChimie.TournerVersJoueur(panneauChoix.transform);
    }

    void MontrerBarre()
    {
        if (atomManager == null || atomManager.SpawnPoint == null || choisie == null) return;
        if (barre != null) Destroy(barre);   // les boutons « + » changent avec la réaction
        barre = new GameObject("Paillasse");
        texteBarre = EtiquetteChimie.CreerAvecFond("Etat", 2);
        texteBarre.transform.SetParent(barre.transform, false);
        texteBarre.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        texteBarre.alignment = TextAlignmentOptions.Center;
        texteBarre.fontSize = 0.4f;
        texteBarre.rectTransform.sizeDelta = new Vector2(2f, 0.2f);
        texteBarre.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        var kinds = choisie.reactifs.Select(x => x.formule).ToList();
        int n = kinds.Count + (Defis.Actif ? 0 : 1);
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) / 2f) * 0.42f;
            if (i < kinds.Count)
            {
                string f = kinds[i];
                EtiquetteChimie.Bouton(barre.transform, $"Ajouter_{f}", $"<b>+ {Indices(f)}</b>", new Vector3(x, 0f, 0f), new Vector2(0.38f, 0.14f), 0.5f,
                       () => AjouterMolecule(f));
            }
            else
                boutonAutre = EtiquetteChimie.Bouton(barre.transform, "AutreReaction", "Autre réaction", new Vector3(x, 0f, 0f), new Vector2(0.38f, 0.14f), 0.34f,
                       () => { if (MenuManager.Instance != null) MenuManager.Instance.EffacerScene(); });
        }
        // À hauteur de la taille, devant la zone des molécules, comme une paillasse de labo
        var sp = atomManager.SpawnPoint;
        barre.transform.position = sp.position + Vector3.down * 0.5f + sp.forward * 1.9f;
        barre.SetActive(true);
        EtiquetteChimie.TournerVersJoueur(barre.transform);
        MettreAJourBarre(cov != null ? cov.Molecules.Where(CovalentBondSystem.EstComplete).ToList() : new List<Molecule>());
    }

    void MettreAJourBarre(List<Molecule> completes)
    {
        if (texteBarre == null || choisie == null) return;
        var compte = completes.GroupBy(Cle).ToDictionary(g => g.Key, g => g.Count());
        string presents = Liste(compte.Select(kv => $"{kv.Value} {Afficher(kv.Key)}"));
        string message = Time.time < messageJusqua ? $"\n<color=#FFC857>{messageBarre}</color>" : "";
        texteBarre.text = $"<b>{choisie.Squelette}</b>  <size=80%><color=#9FB0C8>à équilibrer</color></size>\n" +
                          $"<size=80%>Sur la paillasse : {(presents.Length > 0 ? presents : "rien")}</size>{message}";
    }

    void Message(string texte)
    {
        messageBarre = texte;
        messageJusqua = Time.time + 4f;
        prochainControle = 0f;
        Debug.Log("[Reactions] " + texte);
    }

    // ---------------------------------------------------------------- étiquette, étincelle, éclair

    void AfficherEtiquette(Vector3 position, string texte)
    {
        if (etiquette == null)
        {
            etiquette = EtiquetteChimie.CreerAvecFond("EtatReaction", 2);
            etiquette.fontSize = 0.5f;
            etiquette.rectTransform.sizeDelta = new Vector2(2.4f, 0.4f);
        }
        etiquette.text = texte;
        etiquette.transform.position = position;
        etiquette.gameObject.SetActive(true);
        EtiquetteChimie.TournerVersJoueur(etiquette.transform);
    }

    void MasquerInterface()
    {
        if (etiquette != null && etiquette.gameObject.activeSelf) etiquette.gameObject.SetActive(false);
        if (etincelle != null && etincelle.activeSelf) etincelle.SetActive(false);
        if (panneauChoix != null && panneauChoix.activeSelf) panneauChoix.SetActive(false);
        if (barre != null && barre.activeSelf) barre.SetActive(false);
    }

    static Material Lumineux(Color c, float intensite)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { color = c };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * intensite);
        return m;
    }

    void MontrerEtincelle(Vector3 position)
    {
        if (etincelle == null)
        {
            etincelle = new GameObject("Etincelle");
            var jaune = Lumineux(new Color(1f, 0.83f, 0.25f), 2.5f);
            var coeur = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coeur.name = "Coeur";
            Destroy(coeur.GetComponent<Collider>());
            coeur.GetComponent<Renderer>().sharedMaterial = jaune;
            coeur.transform.SetParent(etincelle.transform, false);
            coeur.transform.localScale = Vector3.one * 0.09f;
            // Rayons de l'étincelle : quatre bâtonnets croisés
            for (int i = 0; i < 4; i++)
            {
                var rayon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rayon.name = "Rayon";
                Destroy(rayon.GetComponent<Collider>());
                rayon.GetComponent<Renderer>().sharedMaterial = jaune;
                rayon.transform.SetParent(etincelle.transform, false);
                rayon.transform.localScale = new Vector3(0.012f, 0.2f, 0.012f);
                rayon.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            }
            var lumiere = etincelle.AddComponent<Light>();
            lumiere.type = LightType.Point;
            lumiere.color = new Color(1f, 0.85f, 0.4f);
            lumiere.range = 0.4f;
            lumiere.intensity = 1.5f;
            var col = etincelle.AddComponent<SphereCollider>();
            col.radius = 0.13f;   // large : facile à viser au rayon ou à toucher de la main
            var bouton = etincelle.AddComponent<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>();
            bouton.selectEntered.AddListener(_ => Declencher());
        }
        etincelle.transform.position = position;
        etincelle.SetActive(true);
    }

    void AnimerEtincelle()
    {
        float pulsation = 1f + 0.15f * Mathf.Sin(Time.time * 9f);
        etincelle.transform.localScale = Vector3.one * pulsation;
        var cam = Camera.main;
        if (cam != null)
            etincelle.transform.rotation = Quaternion.LookRotation(etincelle.transform.position - cam.transform.position) * Quaternion.Euler(0f, 0f, Time.time * 90f);
    }

    /// <summary>Éclair au déclenchement : un flash de lumière et des étincelles qui jaillissent.</summary>
    IEnumerator Eclair(Vector3 centre)
    {
        var racine = new GameObject("Eclair");
        racine.transform.position = centre;
        var lumiere = racine.AddComponent<Light>();
        lumiere.type = LightType.Point;
        lumiere.color = new Color(1f, 0.8f, 0.45f);
        lumiere.range = 2.5f;
        var mat = Lumineux(new Color(1f, 0.75f, 0.2f), 3f);
        var eclats = new List<(Transform t, Vector3 v)>();
        for (int i = 0; i < 14; i++)
        {
            var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(e.GetComponent<Collider>());
            e.GetComponent<Renderer>().sharedMaterial = mat;
            e.transform.SetParent(racine.transform, false);
            e.transform.localScale = Vector3.one * 0.035f;
            eclats.Add((e.transform, Random.onUnitSphere * Random.Range(0.8f, 1.6f)));
        }
        const float duree = 0.6f;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            float k = t / duree;
            lumiere.intensity = 6f * (1f - k);
            foreach (var (tr, v) in eclats)
            {
                tr.localPosition = v * t;
                tr.localScale = Vector3.one * 0.035f * (1f - k);
            }
            yield return null;
        }
        Destroy(racine);
        Destroy(mat);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
