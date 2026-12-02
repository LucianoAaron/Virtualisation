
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

    [Tooltip("Assignez ici le BondManager de votre scène.")]
    public BondManager bondManager;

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
        Hydrogen  // Liaison Hydrogène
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
        if (bondManager == null) bondManager = FindObjectOfType<BondManager>();
        if (covalentBondSystem == null) covalentBondSystem = FindObjectOfType<CovalentBondSystem>();
        if (ionBondSystem == null) ionBondSystem = FindObjectOfType<IonBondSystem>();

        // Au démarrage, s'assurer que le sous-menu est masqué
        if (liaisonSubMenu != null)
        {
            liaisonSubMenu.SetActive(false);
        }
        // Par défaut, on commence en mode neutre. Aucune interaction n'est possible
        // tant qu'un bouton du menu n'est pas cliqué.
        SetMode(EAppMode.None);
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

    #region Méthodes pour les boutons du menu principal

    // À connecter au bouton "Visualiser Atome"
    public void OnVisualiserAtomeClicked()
    {
        Debug.Log("Bouton 'Visualiser Atome' cliqué.");

        // NOUVEAU : S'assurer que tout clignotement est arrêté
        if (BondCompatibilityManager.Instance != null)
        {
            Debug.Log("BondCompatibilityManager trouvé. Arrêt du clignotement.");
            BondCompatibilityManager.Instance.StopAllHighlighting();
        }
        else
        {
            Debug.LogWarning("BondCompatibilityManager.Instance est NULL. Impossible d'arrêter le clignotement.");
        }

        SetMode(EAppMode.AtomVisualization);

        // Masquer le sous-menu des liaisons s'il est ouvert
        if (liaisonSubMenu != null)
        {
            liaisonSubMenu.SetActive(false);
        }

        // Masquer le menu principal pour libérer la vue
        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }
    }

    // À connecter au bouton "Réaliser Liaison"
    public void OnRealiserLiaisonClicked()
    {
        Debug.Log("Bouton 'Réaliser Liaison' cliqué.");

        // Affiche le sous-menu des liaisons
        if (liaisonSubMenu != null)
        {
            liaisonSubMenu.SetActive(true);
        }

        // Masque le menu principal pour ne laisser que le sous-menu visible
        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }
    }

    // À connecter au bouton "Quitter"
    public void OnQuitterClicked()
    {
        Debug.Log("Bouton 'Quitter' cliqué. Annulation des actions et fermeture du menu.");

        // NOUVEAU : Arrêter le clignotement des éléments sur le tableau
        if (BondCompatibilityManager.Instance != null)
        {
            BondCompatibilityManager.Instance.StopAllHighlighting();
        }

        // 1. Masquer le menu principal et le sous-menu
        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }
        if (liaisonSubMenu != null)
        {
            liaisonSubMenu.SetActive(false);
        }

        // 2. Effacer les liaisons et tous les atomes actuellement dans la scène
        NettoyerScene();

        // 3. Réinitialiser l'état de l'application à "None"
        //    Ceci va aussi vider la liste des atomes sélectionnés pour les liaisons.
        SetMode(EAppMode.None);
    }

    #endregion

    #region Méthodes pour les boutons du sous-menu Liaison

    // À connecter au bouton "Liaison Covalente"
    public void OnLiaisonCovalenteClicked()
    {
        Debug.Log("Sous-menu 'Liaison Covalente' cliqué.");
        currentBondType = EBondType.Covalent;
        SetMode(EAppMode.Bonding_AtomSelection);
        if (liaisonSubMenu != null) liaisonSubMenu.SetActive(false);

        // NOUVEAU: Faire clignoter les atomes compatibles
        if (BondCompatibilityManager.Instance != null)
        {
            BondCompatibilityManager.Instance.HighlightCovalentCompatibleAtoms();
        }
    }

    // À connecter au bouton "Liaison Ionique"
    public void OnLiaisonIoniqueClicked()
    {
        Debug.Log("Sous-menu 'Liaison Ionique' cliqué.");
        currentBondType = EBondType.Ionic;
        SetMode(EAppMode.Bonding_AtomSelection);
        if (liaisonSubMenu != null) liaisonSubMenu.SetActive(false);

        // NOUVEAU: Faire clignoter les atomes compatibles
        if (BondCompatibilityManager.Instance != null)
        {
            BondCompatibilityManager.Instance.HighlightCompatibleAtoms(BondSelectionUI.BondType.Ionic);
        }
    }

    // À connecter au bouton "Liaison Hydrogène"
    public void OnLiaisonHydrogeneClicked()
    {
        Debug.Log("Sous-menu 'Liaison Hydrogène' cliqué.");
        currentBondType = EBondType.Hydrogen;
        SetMode(EAppMode.Bonding_AtomSelection);
        if (liaisonSubMenu != null) liaisonSubMenu.SetActive(false);
        LiaisonsHydrogene.Activer();
        // Mode d'emploi : construire deux molécules, puis les approcher
        if (atomManager != null && atomManager.SpawnPoint != null)
            ExplicationLiaison.Afficher(ExplicationsChimie.GuideHydrogene(), atomManager.SpawnPoint.position);

        // NOUVEAU: Faire clignoter les atomes compatibles
        if (BondCompatibilityManager.Instance != null)
        {
            BondCompatibilityManager.Instance.HighlightCompatibleAtoms(BondSelectionUI.BondType.Hydrogen);
        }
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
        if (currentBondType == EBondType.Covalent)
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
    /// Affiche ou masque le menu principal ou le sous-menu en fonction du contexte.
    /// </summary>
    public void ToggleMenuVisibility()
    {
        // CAS 0: Le sous-menu est visible. Une pression sur le bouton menu doit tout fermer (comme Quitter).
        if (liaisonSubMenu != null && liaisonSubMenu.activeSelf)
        {
            Debug.Log("Fermeture générale depuis le sous-menu visible.");
            OnQuitterClicked();
            return;
        }

        // CAS 1 : On est en mode liaison (et le sous-menu est caché), le bouton menu doit ramener le SOUS-MENU.
        if (currentMode == EAppMode.Bonding_AtomSelection)
        {
            Debug.Log("Retour au sous-menu des liaisons et nettoyage de la scène.");

            // Arrêter tout clignotement en cours
            if (BondCompatibilityManager.Instance != null)
            {
                BondCompatibilityManager.Instance.StopAllHighlighting();
            }

            // Nettoyer la scène des atomes et des liaisons
            NettoyerScene();

            // Afficher le sous-menu
            if (liaisonSubMenu != null) liaisonSubMenu.SetActive(true);
            if (menuRoot != null) menuRoot.SetActive(false); // S'assurer que le menu principal est masqué

            // On se remet en mode neutre pour que seul le sous-menu soit interactif.
            SetMode(EAppMode.None);
            return; // On arrête l'exécution ici.
        }

        // CAS 2 : Logique normale pour le menu principal.
        if (menuRoot == null) return;

        bool isMenuCurrentlyActive = menuRoot.activeSelf;

        if (isMenuCurrentlyActive)
        {
            // Si le menu est déjà visible, on le ferme et on réinitialise tout.
            OnQuitterClicked();
        }
        else
        {
            // Si le menu est masqué, on nettoie tout et ENSUITE on le réaffiche.
            Debug.Log("Menu principal ré-affiché. Nettoyage de la scène...");

            if (BondCompatibilityManager.Instance != null) BondCompatibilityManager.Instance.StopAllHighlighting();
            NettoyerScene();

            menuRoot.SetActive(true);
            SetMode(EAppMode.None); // On se met en mode neutre, car le menu est maintenant l'interaction principale.
        }
    }
}
