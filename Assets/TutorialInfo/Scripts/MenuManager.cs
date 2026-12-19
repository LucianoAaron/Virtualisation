using System.Linq;

using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem; // Ajout de la référence au nouveau Input System

/// <summary>
/// Gère l'état global de l'application et les interactions du menu 3D principal.
/// Ce script doit être placé sur un objet manager persistant dans votre scène.
/// </summary>
public class MenuManager : MonoBehaviour
{
    public static MenuManager Instance;

    [Header("Références du Menu 3D")]
    [Tooltip("Assignez ici l'objet parent de votre menu 3D pour pouvoir le masquer.")]
    public GameObject menuRoot;

    [Tooltip("Assignez ici l'objet parent du sous-menu des liaisons.")]
    public GameObject liaisonSubMenu;

    [Header("Gestionnaires")]
    [Tooltip("Assignez ici le AtomManager de votre scène.")]
    public AtomManager atomManager;


    [Tooltip("Assignez ici le CovalentBondSystem de votre scène.")]
    public CovalentBondSystem covalentBondSystem;

    [Tooltip("Assignez ici le IonBondSystem de votre scène.")]
    public IonBondSystem ionBondSystem;

    // Référence à notre fichier d'actions généré
    private InputSystem_Actions inputActions;

    // Enum pour gérer le mode de fonctionnement actuel de l'application
    public enum EAppMode
    {
        None,                   // Aucune action en cours, le menu est peut-être visible mais inactif
        AtomVisualization,      // Mode où le clic sur le tableau périodique crée des atomes
        Bonding_AtomSelection   // Mode où l'utilisateur sélectionne des atomes pour créer une liaison
    }

    // Enum pour le type de liaison, aligné sur BondSelectionUI.BondType
    public enum EBondType
    {
        Covalent, // Liaison Covalente
        Ionic,    // Liaison Ionique
        Hydrogen, // Liaison Hydrogène
        Reaction  // Réactions chimiques (molécules covalentes qui réagissent)
    }

    [Header("État Actuel")]
    [SerializeField]
    private EAppMode currentMode = EAppMode.None;
    [SerializeField]
    private EBondType currentBondType;

    private List<AtomClickable> selectedAtomsForBonding = new List<AtomClickable>();

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        // Initialiser notre classe d'actions
        inputActions = new InputSystem_Actions();
    }

    private void OnEnable()
    {
        // Activer notre "Action Map" (probablement nommée "Player")
        inputActions.Player.Enable();
        // S'abonner à l'événement "performed" de notre nouvelle action "ToggleMenu"
        inputActions.Player.ToggleMenu.performed += OnToggleMenuPressed;
    }

    private void OnDisable()
    {
        // Désactiver et se désabonner pour éviter les erreurs
        inputActions.Player.ToggleMenu.performed -= OnToggleMenuPressed;
        inputActions.Player.Disable();
    }

    /// <summary>
    /// Cette méthode est appelée automatiquement lorsque l'action "ToggleMenu" est effectuée.
    /// </summary>
    private void OnToggleMenuPressed(InputAction.CallbackContext context)
    {
        Debug.Log("Bouton Menu pressé via le nouveau Input System !");
        ToggleMenuVisibility();
    }

    void Start()
    {
        // Récupère automatiquement les gestionnaires non assignés dans l'inspecteur
        if (atomManager == null) atomManager = FindObjectOfType<AtomManager>();
        if (covalentBondSystem == null) covalentBondSystem = FindObjectOfType<CovalentBondSystem>();
        if (ionBondSystem == null) ionBondSystem = FindObjectOfType<IonBondSystem>();

        // Au démarrage, s'assurer que le sous-menu est masqué
        if (liaisonSubMenu != null)
        {
            liaisonSubMenu.SetActive(false);
        }
        CreerBoutonsMenu();
        BrancherBoutonsMenus();
        racinesDuDecor = new HashSet<GameObject>(gameObject.scene.GetRootGameObjects());
        if (!Application.isBatchMode) Tutoriel.AuDemarrage(this);   // premier lancement (les tests le lancent eux-mêmes)

        // Par défaut, on commence en mode neutre. Aucune interaction n'est possible
        // tant qu'un bouton du menu n'est pas cliqué.
        SetMode(EAppMode.None);
    }

    // ---------- Un seul bouton de menu par appui ----------
    // Chaque main a deux rayons actifs (manette et suivi des mains) pilotés par la même gâchette, avec une
    // orientation un peu différente : un même appui pouvait sélectionner « Défis » ET « Réaliser liaison » juste
    // au-dessus (le défi démarrait et le sous-menu restait affiché). Les clics d'une même image sont donc mis en
    // attente, et un seul est exécuté : de préférence celui du rayon de la manette.

    readonly List<(System.Action action, string bouton, string interacteur)> clicsEnAttente =
        new List<(System.Action, string, string)>();

    void BrancherBoutonsMenus()
    {
        foreach (var menu in new[] { menuRoot, liaisonSubMenu })
        {
            if (menu == null) continue;
            foreach (var b in menu.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>(true))
            {
                var evenement = b.selectEntered;
                var appels = new List<System.Action>();
                for (int i = 0; i < evenement.GetPersistentEventCount(); i++)
                {
                    var cible = evenement.GetPersistentTarget(i);
                    var methode = cible != null ? cible.GetType().GetMethod(evenement.GetPersistentMethodName(i), System.Type.EmptyTypes) : null;
                    if (methode == null) continue;
                    appels.Add(() => methode.Invoke(cible, null));
                    evenement.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);   // remplacé par la file d'attente
                }
                if (b.name == "Défis") appels.Add(OnDefisClicked);
                if (b.name == "Réactions") appels.Add(OnReactionsClicked);
                if (b.name == "Tutoriel") appels.Add(OnTutorielClicked);
                if (appels.Count == 0) continue;
                string nom = b.name;
                evenement.AddListener(args => clicsEnAttente.Add((() => appels.ForEach(a => a()), nom, CheminInteracteur(args.interactorObject))));
            }
        }
    }

    static string CheminInteracteur(UnityEngine.XR.Interaction.Toolkit.IXRSelectInteractor interacteur)
    {
        if (interacteur == null) return "";
        string c = interacteur.transform.name;
        for (var t = interacteur.transform.parent; t != null; t = t.parent) c = t.name + "/" + c;
        return c;
    }

    // ---------- Clignotement selon les atomes posés ----------
    // En mode liaison, après le premier atome, seules les cases de ses partenaires possibles clignotent
    // (ionique : après Na, les ions qui acceptent un électron ; après Cl, ceux qui en cèdent).
    // Quand plus aucun atome ne peut se lier, tout reclignote pour commencer un nouveau composé.

    HashSet<int> clignotementActuel;
    float prochainControle;

    void Update()
    {
        if (Time.time < prochainControle) return;
        prochainControle = Time.time + 0.4f;
        if (currentMode != EAppMode.Bonding_AtomSelection || enPause || Defis.Actif || currentBondType == EBondType.Hydrogen || currentBondType == EBondType.Reaction
            || atomManager == null || BondCompatibilityManager.Instance == null) return;

        var compat = BondCompatibilityManager.Instance;
        var type = currentBondType == EBondType.Covalent ? BondSelectionUI.BondType.Simple : ConvertirTypeLiaison(currentBondType);
        var compatibles = new HashSet<int>(ElementsChimiques.Tous.Where(e => compat.IsCompatible(e.Symbole, type)).Select(e => e.Z));

        var voulus = new HashSet<int>();
        bool unAtomeLibre = false;
        foreach (var atome in atomManager.GetActiveAtoms().Where(a => a != null))
        {
            var clic = atome.GetComponent<AtomClickable>();
            var e = clic != null ? ElementsChimiques.Trouver(clic.elementName) : null;
            if (e == null) continue;
            var cov = atome.GetComponent<AtomController>();
            var ion = atome.GetComponent<IonAtomController>();
            bool libre = currentBondType == EBondType.Covalent ? cov != null && cov.liaisonsActives < cov.valence
                                                                : ion != null && (ion.PeutDonner || ion.PeutRecevoir);
            if (!libre) continue;
            unAtomeLibre = true;
            var (covalents, ioniques) = FicheElement.Partenaires(e);
            foreach (var p in currentBondType == EBondType.Covalent ? covalents : ioniques)
            {
                // un partenaire doit aussi pouvoir prendre ce qui manque : cation si l'atome reçoit, anion s'il cède
                if (currentBondType == EBondType.Ionic && ion != null && (ion.PeutDonner ? p.Cation : !p.Cation)) continue;
                if (compatibles.Contains(p.Z)) voulus.Add(p.Z);
            }
        }
        if (!unAtomeLibre || voulus.Count == 0) voulus = compatibles;
        if (clignotementActuel != null && clignotementActuel.SetEquals(voulus)) return;
        clignotementActuel = voulus;
        compat.HighlightElements(voulus.Select(z => ElementsChimiques.ParZ(z).Symbole));
    }

    /// <summary>Éléments dont les cases clignotent en ce moment (numéros atomiques) — pour les tests.</summary>
    public IReadOnlyCollection<int> ClignotementActuel => clignotementActuel;

    void LateUpdate()
    {
        if (clicsEnAttente.Count == 0) return;
        // Préférence au rayon de la manette ; sinon, le premier arrivé
        var choisi = clicsEnAttente.FirstOrDefault(c => c.interacteur.Contains("Controller"));
        if (choisi.action == null) choisi = clicsEnAttente[0];
        foreach (var c in clicsEnAttente.Where(c => c.bouton != choisi.bouton || c.interacteur != choisi.interacteur))
            Debug.Log($"[MenuManager] Clic sur « {c.bouton} » ignoré ({c.interacteur}) : « {choisi.bouton} » a déjà été choisi par le même appui.");
        clicsEnAttente.Clear();
        choisi.action();
    }

    /// <summary>
    /// Ajoute les boutons « Réactions » et « Défis » au menu principal, sous « Réaliser liaison » ; « Quitter » descend
    /// en dessous et le cadre s'agrandit vers le bas s'il le faut. Même apparence que les autres boutons.
    /// </summary>
    void CreerBoutonsMenu()
    {
        if (menuRoot == null || menuRoot.transform.Find("Défis") != null) return;
        Transform realiser = menuRoot.transform.Find("Réaliser liaison");
        Transform quitter = menuRoot.transform.Find("Quitter");
        if (realiser == null || quitter == null) return;
        var rRealiser = realiser.GetComponent<Renderer>();
        var rQuitter = quitter.GetComponent<Renderer>();
        float hauteurLigne = rRealiser.bounds.size.y;
        float yRealiser = rRealiser.bounds.center.y, yQuitter = rQuitter.bounds.center.y;
        const float pas = 0.115f;   // m entre deux boutons
        CreerBouton("Réactions", rRealiser, yRealiser - pas, hauteurLigne);
        CreerBouton("Défis", rRealiser, yRealiser - 2f * pas, hauteurLigne);
        CreerBouton("Tutoriel", rRealiser, yRealiser - 3f * pas, hauteurLigne);
        quitter.position += Vector3.up * ((yRealiser - 4f * pas) - yQuitter);   // Quitter descend sous Tutoriel

        // Le cadre descend jusque sous Quitter (marge de 5 cm)
        var cadre = menuRoot.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Cadre"));
        if (cadre != null)
        {
            float basVoulu = rQuitter.bounds.min.y - 0.05f;
            float manque = cadre.bounds.min.y - basVoulu;
            if (manque > 0f)
            {
                var t = cadre.transform;
                // axe local du cadre qui est vertical dans le monde
                float[] alignement = { Mathf.Abs(Vector3.Dot(t.right, Vector3.up)), Mathf.Abs(Vector3.Dot(t.up, Vector3.up)), Mathf.Abs(Vector3.Dot(t.forward, Vector3.up)) };
                int axe = System.Array.IndexOf(alignement, alignement.Max());
                float hauteur = cadre.bounds.size.y;
                var echelle = t.localScale;
                echelle[axe] *= (hauteur + manque) / hauteur;
                t.localScale = echelle;
                t.position += Vector3.down * (manque / 2f);
            }
        }
    }

    void CreerBouton(string nom, Renderer modele, float y, float hauteurLigne)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(menuRoot.transform, false);
        // 2 cm devant le cadre (côté joueur) : sinon le cadre semi-transparent se dessine par-dessus le texte
        go.transform.position = new Vector3(modele.bounds.center.x, y, modele.bounds.center.z) + menuRoot.transform.forward * 0.02f;
        go.transform.rotation = Quaternion.LookRotation(-menuRoot.transform.forward, Vector3.up);   // lisible depuis la salle
        go.transform.localScale = Vector3.one / Mathf.Max(1e-4f, menuRoot.transform.lossyScale.x);  // le menu est réduit : taille réelle en mètres
        var texte = go.AddComponent<TMPro.TextMeshPro>();
        texte.text = nom;
        texte.alignment = TMPro.TextAlignmentOptions.Center;
        texte.enableWordWrapping = false;
        texte.fontSize = hauteurLigne * 13f;   // même taille apparente que « Réaliser liaison »
        // Même gris foncé que le texte des autres boutons. Le projet est en espace linéaire : la couleur des sommets
        // de TextMeshPro s'affiche plus claire, on donne donc directement l'équivalent linéaire (0,36 affiché).
        texte.color = new Color(0.26f, 0.26f, 0.28f).linear;   // un peu plus foncé : à taille égale, le trait est plus fin
        // Le cadre semi-transparent du menu se dessinait par-dessus le texte (texte pâle) : le texte passe après lui
        var cadre = menuRoot.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Cadre"));
        int fileCadre = cadre != null && cadre.sharedMaterial != null ? cadre.sharedMaterial.renderQueue : 3000;
        texte.fontMaterial.renderQueue = Mathf.Max(3001, fileCadre + 1);
        texte.rectTransform.sizeDelta = new Vector2(modele.bounds.size.x, hauteurLigne * 1.4f);
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(modele.bounds.size.x * 0.8f, hauteurLigne * 1.3f, 0.01f);
        go.AddComponent<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>();
        // (branché par BrancherBoutonsMenus, comme les autres boutons)
    }

    /// <summary>
    /// Méthode publique pour changer le mode de l'application.
    /// </summary>
    public void SetMode(EAppMode newMode)
    {
        currentMode = newMode;
        Debug.Log("Nouveau mode de l'application : " + newMode);

        // Réinitialiser la sélection d'atomes quand on change de mode
        selectedAtomsForBonding.Clear();

        // La fiche d'identité n'existe qu'en mode visualisation
        if (newMode != EAppMode.AtomVisualization) FicheElement.Masquer();
        ExplicationLiaison.Masquer();

        // Corbeille : seulement en mode liaison (et en défi)
        if (newMode == EAppMode.Bonding_AtomSelection && atomManager != null) Corbeille.Montrer(atomManager.SpawnPoint);
        else Corbeille.Masquer();
        clignotementActuel = null;

        // Gérer l'état des scripts en fonction du mode
        // (Exemple : activer/désactiver l'interactivité du tableau périodique)
        // Pour l'instant, on se contente de changer l'état.
    }

    /// <summary>
    /// Retourne le mode de fonctionnement actuel de l'application.
    /// </summary>
    public EAppMode GetCurrentMode()
    {
        return currentMode;
    }

    #region Pause : le bouton Menu ne détruit plus le travail

    // Le bouton Menu met l'activité en pause (rien n'est effacé) ; rappuyer, ou choisir la même activité, la reprend.
    // On n'efface que pour une autre activité, ou avec Quitter. (Avant : chaque appui sur Menu effaçait tout.)
    private bool enPause;
    private bool defisEnPause;   // la pause a interrompu un défi
    private EAppMode modeAvantPause;
    private EBondType typeAvantPause;

    /// <summary>Vrai quand le menu est ouvert par-dessus une activité en cours (atomes conservés).</summary>
    public bool EnPause => enPause;

    /// <summary>
    /// Prépare l'activité choisie dans le menu : celle qui était en pause reprend telle quelle,
    /// une autre commence sur une scène vide. Renvoie vrai en cas de reprise.
    /// </summary>
    bool PreparerActivite(EAppMode mode, EBondType type)
    {
        bool reprise = enPause && !defisEnPause && modeAvantPause == mode && (mode != EAppMode.Bonding_AtomSelection || typeAvantPause == type);
        if (Defis.Ouvert) Defis.Arreter();   // une autre activité termine les défis (ou ferme le choix du niveau)
        defisEnPause = false;
        enPause = false;
        if (!reprise) NettoyerScene();
        return reprise;
    }

    void FermerMenus()
    {
        if (menuRoot != null) menuRoot.SetActive(false);
        if (liaisonSubMenu != null) liaisonSubMenu.SetActive(false);
        RemontrerActivite();   // le menu se ferme : ce que la pause avait masqué réapparaît (ou va être effacé)
    }

    // ---------- Pendant la pause, l'activité disparaît ----------
    // Les atomes, la bannière du défi, l'équation, les fiches… restaient affichés derrière le menu et le cachaient en
    // partie. À la pause, tout ce qui a été créé pendant l'activité est masqué (rendu coupé, plus attrapable) ;
    // rien n'est détruit, et tout revient à l'identique à la reprise.
    HashSet<GameObject> racinesDuDecor = new HashSet<GameObject>();   // la scène au lancement : décor, joueur, menus
    static readonly string[] JamaisMasques = { "Corbeille", "Tutoriel" };
    readonly List<Renderer> rendusMasques = new List<Renderer>();
    readonly List<UnityEngine.XR.Interaction.Toolkit.XRBaseInteractable> interactionsCoupees = new List<UnityEngine.XR.Interaction.Toolkit.XRBaseInteractable>();

    /// <summary>Nombre d'éléments masqués par la pause en ce moment (pour les tests).</summary>
    public int ElementsMasques => rendusMasques.Count(r => r != null);

    void MasquerActivite()
    {
        RemontrerActivite();
        var racines = gameObject.scene.GetRootGameObjects()
            .Where(g => g.activeInHierarchy && !racinesDuDecor.Contains(g) && !JamaisMasques.Contains(g.name)
                        && g.GetComponentInChildren<Camera>() == null
                        && g.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.XRBaseInteractor>() == null)
            .ToList();
        if (atomManager != null)
            foreach (var a in atomManager.GetActiveAtoms())
                if (a != null && !racines.Contains(a)) racines.Add(a);
        foreach (var g in racines)
        {
            if (menuRoot != null && (g == menuRoot || menuRoot.transform.IsChildOf(g.transform))) continue;
            if (liaisonSubMenu != null && (g == liaisonSubMenu || liaisonSubMenu.transform.IsChildOf(g.transform))) continue;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; rendusMasques.Add(r); }
            foreach (var i in g.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.XRBaseInteractable>())
                if (i.enabled) { i.enabled = false; interactionsCoupees.Add(i); }
        }
    }

    void RemontrerActivite()
    {
        foreach (var r in rendusMasques) if (r != null) r.enabled = true;
        foreach (var i in interactionsCoupees) if (i != null) i.enabled = true;
        rendusMasques.Clear();
        interactionsCoupees.Clear();
    }

    void FaireClignoter(EBondType type)
    {
        var compat = BondCompatibilityManager.Instance;
        if (compat == null) return;
        if (type == EBondType.Covalent) compat.HighlightCovalentCompatibleAtoms();
        else if (type == EBondType.Reaction) compat.StopAllHighlighting();   // réactifs tout prêts : le tableau ne sert pas
        else compat.HighlightCompatibleAtoms(ConvertirTypeLiaison(type));
    }

    void ArreterClignotement()
    {
        if (BondCompatibilityManager.Instance != null) BondCompatibilityManager.Instance.StopAllHighlighting();
    }

    // En reprenant la visualisation, la fiche de l'atome affiché revient
    void RemontrerFiche()
    {
        var atome = atomManager != null ? atomManager.GetActiveAtoms().LastOrDefault(a => a != null) : null;
        var clic = atome != null ? atome.GetComponent<AtomClickable>() : null;
        if (clic != null) FicheElement.Afficher(ElementsChimiques.Trouver(clic.elementName), atome.transform);
    }

    string NomActivite(EAppMode mode, EBondType type) =>
        defisEnPause ? $"Défis, {Defis.NomNiveau} (défi {Defis.Index + 1})" :
        mode == EAppMode.AtomVisualization ? "Visualiser un atome" :
        type == EBondType.Covalent ? "Liaison covalente" : type == EBondType.Ionic ? "Liaison ionique" :
        type == EBondType.Reaction ? "Réactions chimiques" : "Liaison hydrogène";

    #endregion

    #region Méthodes pour les boutons du menu principal

    // À connecter au bouton "Visualiser Atome"
    public void OnVisualiserAtomeClicked()
    {
        Debug.Log("Bouton 'Visualiser Atome' cliqué.");
        ArreterClignotement();
        bool reprise = PreparerActivite(EAppMode.AtomVisualization, currentBondType);
        SetMode(EAppMode.AtomVisualization);
        FermerMenus();
        if (reprise) RemontrerFiche();
    }

    // À connecter au bouton "Réaliser Liaison" : n'efface rien, affiche seulement le sous-menu
    public void OnRealiserLiaisonClicked()
    {
        Debug.Log("Bouton 'Réaliser Liaison' cliqué.");
        if (liaisonSubMenu != null) liaisonSubMenu.SetActive(true);
        if (menuRoot != null) menuRoot.SetActive(false);
    }

    // À connecter au bouton "Quitter" : seul moyen de tout effacer
    public void OnQuitterClicked()
    {
        Debug.Log("Bouton 'Quitter' cliqué. Annulation des actions et fermeture du menu.");
        ArreterClignotement();
        FermerMenus();
        enPause = false;
        defisEnPause = false;
        Defis.Arreter();
        NettoyerScene();
        SetMode(EAppMode.None);
    }

    // Bouton « Tutoriel » : la prise en main, depuis le début (l'activité en cours s'arrête)
    public void OnTutorielClicked()
    {
        Debug.Log("Bouton 'Tutoriel' cliqué.");
        Defis.Arreter();
        Tutoriel.Demarrer(this);
    }

    // Bouton « Défis » (créé au lancement dans le menu principal)
    public void OnDefisClicked()
    {
        Debug.Log("Bouton 'Défis' cliqué.");
        FermerMenus();
        if (enPause && defisEnPause && Defis.Actif)
        {
            // Reprise du défi en cours, avec ses atomes
            enPause = false; defisEnPause = false;
            currentBondType = typeAvantPause;
            SetMode(EAppMode.Bonding_AtomSelection);
            if (currentBondType == EBondType.Hydrogen) LiaisonsHydrogene.Activer();
            if (currentBondType == EBondType.Reaction) ReactionsChimiques.Activer();
            Defis.Reprendre();
            return;
        }
        enPause = false; defisEnPause = false;
        ArreterClignotement();
        Defis.Demarrer(this);
    }

    /// <summary>Efface atomes, liaisons, panneaux et clignotements (utilisé entre deux défis).</summary>
    public void EffacerScene()
    {
        ArreterClignotement();
        NettoyerScene();
    }

    /// <summary>Passe en mode liaison du type voulu, sans mode d'emploi ni clignotement (le défi s'en charge).</summary>
    public void ActiverLiaisonPourDefi(EBondType type)
    {
        currentBondType = type;
        SetMode(EAppMode.Bonding_AtomSelection);
        if (type == EBondType.Hydrogen) LiaisonsHydrogene.Activer();
        if (type == EBondType.Reaction) ReactionsChimiques.Activer();
    }

    #endregion

    #region Méthodes pour les boutons du sous-menu Liaison

    void ChoisirLiaison(EBondType type)
    {
        bool reprise = PreparerActivite(EAppMode.Bonding_AtomSelection, type);
        currentBondType = type;
        SetMode(EAppMode.Bonding_AtomSelection);
        FermerMenus();
        if (type == EBondType.Hydrogen)
        {
            LiaisonsHydrogene.Activer();
            // Mode d'emploi : construire deux molécules, puis les approcher (pas à la reprise : on sait déjà)
            if (!reprise && atomManager != null && atomManager.SpawnPoint != null)
                ExplicationLiaison.Afficher(ExplicationsChimie.GuideHydrogene(), atomManager.SpawnPoint.position);
        }
        if (type == EBondType.Reaction)
        {
            ReactionsChimiques.Activer();
            if (!reprise && atomManager != null && atomManager.SpawnPoint != null)
                ExplicationLiaison.Afficher(ExplicationsChimie.GuideReactions(), atomManager.SpawnPoint.position);
        }
        FaireClignoter(type);
    }

    // Bouton « Réactions » (créé au lancement dans le menu principal)
    public void OnReactionsClicked()
    {
        Debug.Log("Bouton 'Réactions' cliqué.");
        ChoisirLiaison(EBondType.Reaction);
    }

    // À connecter au bouton "Liaison Covalente"
    public void OnLiaisonCovalenteClicked()
    {
        Debug.Log("Sous-menu 'Liaison Covalente' cliqué.");
        ChoisirLiaison(EBondType.Covalent);
    }

    // À connecter au bouton "Liaison Ionique"
    public void OnLiaisonIoniqueClicked()
    {
        Debug.Log("Sous-menu 'Liaison Ionique' cliqué.");
        ChoisirLiaison(EBondType.Ionic);
    }

    // À connecter au bouton "Liaison Hydrogène"
    public void OnLiaisonHydrogeneClicked()
    {
        Debug.Log("Sous-menu 'Liaison Hydrogène' cliqué.");
        ChoisirLiaison(EBondType.Hydrogen);
    }

    #endregion

    /// <summary>
    /// Méthode appelée par les atomes dans la scène lorsqu'ils sont cliqués.
    /// </summary>
    public void OnAtomInSceneClicked(AtomClickable atom)
    {
        Debug.Log($"[MenuManager] OnAtomInSceneClicked a été appelé pour l'atome : {atom.elementName}. Mode actuel : {currentMode}");

        if (currentMode == EAppMode.Bonding_AtomSelection)
        {
            HandleBondingSelection(atom);
        }
        else
        {
            Debug.Log($"Atome {atom.elementName} cliqué, mais aucune action n'est prévue dans le mode {currentMode}.");
        }
    }

    /// <summary>
    /// Appelé quand le joueur attrape un atome de la scène en mode liaison.
    /// La liaison elle-même est formée par CovalentBondSystem / IonBondSystem quand le joueur
    /// rapproche deux atomes : ici on vérifie seulement que l'atome convient à la liaison choisie.
    /// (Avant : on exigeait que l'atome clignote, ce qui n'arrive qu'aux cases du tableau —
    ///  la sélection était donc toujours refusée. Le tableau continue de clignoter pour pouvoir
    ///  ajouter d'autres atomes, par exemple un 2e H pour former H₂O.)
    /// </summary>
    private void HandleBondingSelection(AtomClickable atom)
    {
        BondSelectionUI.BondType bondType = ConvertirTypeLiaison(currentBondType);
        if (!EstCompatible(atom.elementName))
        {
            Debug.Log($"Atome {atom.elementName} incompatible avec la liaison {currentBondType}.");
            return;
        }

        atom.SetBondType(bondType);
        if (!selectedAtomsForBonding.Contains(atom)) selectedAtomsForBonding.Add(atom);
        selectedAtomsForBonding.RemoveAll(a => a == null);
        Debug.Log($"Atome {atom.elementName} pris en main pour une liaison {currentBondType} ({selectedAtomsForBonding.Count} atome(s) manipulé(s)).");
    }

    private bool EstCompatible(string elementName)
    {
        var compat = BondCompatibilityManager.Instance;
        if (compat == null) return true;
        if (currentBondType == EBondType.Covalent || currentBondType == EBondType.Reaction)
            return compat.IsCompatible(elementName, BondSelectionUI.BondType.Simple) ||
                   compat.IsCompatible(elementName, BondSelectionUI.BondType.Double) ||
                   compat.IsCompatible(elementName, BondSelectionUI.BondType.Triple);
        return compat.IsCompatible(elementName, ConvertirTypeLiaison(currentBondType));
    }

    /// <summary>Type de liaison choisi dans le sous-menu (utilisé par AtomManager pour préparer les atomes).</summary>
    public EBondType GetCurrentBondType() => currentBondType;

    /// <summary>
    /// Convertit le type de liaison du menu vers le type utilisé par les atomes.
    /// (Un simple cast transformait Ionic en Double et Hydrogen en Triple.)
    /// </summary>
    private BondSelectionUI.BondType ConvertirTypeLiaison(EBondType type)
    {
        switch (type)
        {
            case EBondType.Ionic: return BondSelectionUI.BondType.Ionic;
            case EBondType.Hydrogen: return BondSelectionUI.BondType.Hydrogen;
            default: return BondSelectionUI.BondType.Simple;
        }
    }

    /// <summary>
    /// Supprime toutes les liaisons (covalentes et ioniques) puis tous les atomes de la scène.
    /// </summary>
    private void NettoyerScene()
    {
        ReactionsChimiques.ToutEffacer();
        if (covalentBondSystem != null) covalentBondSystem.ClearAllBonds();
        if (ionBondSystem != null) ionBondSystem.RestaurerTousAtomes();

        if (atomManager != null)
        {
            atomManager.ClearAllActiveAtoms();
        }
        else
        {
            Debug.LogWarning("Référence à AtomManager non définie dans MenuManager.");
        }
    }

    /// <summary>
    /// Bouton Menu de la manette. Menu fermé : l'activité en cours se met en pause (rien n'est effacé) et le menu
    /// s'affiche. Menu ouvert : il se referme et l'activité reprend exactement où elle en était.
    /// </summary>
    public void ToggleMenuVisibility()
    {
        bool menuVisible = (menuRoot != null && menuRoot.activeSelf) || (liaisonSubMenu != null && liaisonSubMenu.activeSelf);
        if (menuVisible)
        {
            FermerMenus();
            if (enPause) Reprendre();
            else SetMode(EAppMode.None);
            return;
        }

        if (Defis.Ouvert && !Defis.Actif) Defis.Arreter();   // choix du niveau ou panneau enseignant : rien à mettre en pause, il se referme
        enPause = currentMode != EAppMode.None;
        defisEnPause = enPause && Defis.Actif;
        modeAvantPause = currentMode;
        typeAvantPause = currentBondType;
        ArreterClignotement();
        if (menuRoot != null) menuRoot.SetActive(true);
        SetMode(EAppMode.None);
        if (enPause) MasquerActivite();
        // Petit bandeau collé sous le menu (et non plus un grand panneau entre le joueur et le menu)
        MontrerBandeauPause(enPause ? NomActivite(modeAvantPause, typeAvantPause) : null);
    }

    GameObject bandeauPause;
    TMPro.TextMeshPro texteBandeauPause;

    /// <summary>Texte du bandeau « en pause » sous le menu (null s'il est masqué) — pour les tests.</summary>
    public string TexteBandeauPause => bandeauPause != null && bandeauPause.activeInHierarchy ? texteBandeauPause.text : null;

    /// <summary>
    /// Bandeau de deux lignes juste sous le cadre du menu : l'activité en pause et comment la reprendre.
    /// Enfant du menu : il disparaît avec lui. activite null : masqué.
    /// </summary>
    void MontrerBandeauPause(string activite)
    {
        if (menuRoot == null) return;
        if (activite == null) { if (bandeauPause != null) bandeauPause.SetActive(false); return; }
        if (bandeauPause == null)
        {
            var cadre = menuRoot.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Cadre"));
            Bounds b = cadre != null ? cadre.bounds : new Bounds(menuRoot.transform.position, new Vector3(0.6f, 0.6f, 0.02f));
            const float largeur = 0.62f, hauteur = 0.12f;
            bandeauPause = new GameObject("BandeauPause");
            bandeauPause.transform.SetParent(menuRoot.transform, false);
            bandeauPause.transform.position = new Vector3(b.center.x, b.min.y - hauteur / 2f - 0.03f, b.center.z) + menuRoot.transform.forward * 0.02f;
            bandeauPause.transform.rotation = Quaternion.LookRotation(-menuRoot.transform.forward, Vector3.up);
            bandeauPause.transform.localScale = Vector3.one / Mathf.Max(1e-4f, menuRoot.transform.lossyScale.x);   // en mètres

            var fond = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fond.name = "Fond";
            Destroy(fond.GetComponent<Collider>());
            fond.transform.SetParent(bandeauPause.transform, false);
            fond.transform.localScale = new Vector3(largeur, hauteur, 1f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            var couleurFond = new Color(0.10f, 0.12f, 0.17f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", couleurFond);
            mat.color = couleurFond;
            fond.GetComponent<MeshRenderer>().sharedMaterial = mat;
            fond.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var go = new GameObject("Texte");
            go.transform.SetParent(bandeauPause.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            texteBandeauPause = go.AddComponent<TMPro.TextMeshPro>();
            texteBandeauPause.alignment = TMPro.TextAlignmentOptions.Center;
            texteBandeauPause.enableWordWrapping = false;
            texteBandeauPause.enableAutoSizing = true;
            texteBandeauPause.fontSizeMin = 0.2f; texteBandeauPause.fontSizeMax = 0.42f;
            texteBandeauPause.color = Color.white;
            texteBandeauPause.rectTransform.sizeDelta = new Vector2(largeur - 0.04f, hauteur - 0.015f);
        }
        texteBandeauPause.text = $"<b>II  En pause : {activite}</b>\n<size=80%>Rien n'est effacé. Rappuie sur Menu pour reprendre.</size>";
        bandeauPause.SetActive(true);
    }

    /// <summary>Reprend l'activité mise en pause par le bouton Menu, avec tous ses atomes.</summary>
    void Reprendre()
    {
        enPause = false;
        currentBondType = typeAvantPause;
        SetMode(modeAvantPause);
        if (modeAvantPause == EAppMode.Bonding_AtomSelection)
        {
            if (typeAvantPause == EBondType.Hydrogen) LiaisonsHydrogene.Activer();
            if (typeAvantPause == EBondType.Reaction) ReactionsChimiques.Activer();
            if (defisEnPause) Defis.Reprendre();
            else FaireClignoter(typeAvantPause);
        }
        else if (modeAvantPause == EAppMode.AtomVisualization)
            RemontrerFiche();
        defisEnPause = false;
    }
}
