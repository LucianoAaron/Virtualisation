using UnityEngine;

public class AtomClickable : MonoBehaviour
{
    [Header("Configuration de l'élément")]
    public string elementName; // Exemple : "Hydrogène"
    
    [Header("Composants visuels")]
    public Renderer elementRenderer; // Le renderer pour changer les couleurs
    
    [Header("Bond Selection")]
    public BondSelectionUI.BondType selectedBondType = BondSelectionUI.BondType.Simple;
    
    private BondSelectionUI bondSelectionUI;
    private AtomManager atomManager;
    public bool isSelected = false; // CHANGÉ : maintenant public pour que BondSelectionUI puisse y accéder
    public bool isInScene = false; // Pour différencier les atomes dans la scène vs les boutons UI

    void Start()
    {
        // Récupère automatiquement le renderer si pas assigné
        if (elementRenderer == null)
            elementRenderer = GetComponent<Renderer>();
            
        bondSelectionUI = FindObjectOfType<BondSelectionUI>();
        atomManager = FindObjectOfType<AtomManager>();
        
        // Détecter si c'est un atome spawné dans la scène (pas un bouton UI)
        isInScene = transform.parent != null && transform.parent.GetComponent<AtomManager>() != null;
        
        Debug.Log($"AtomClickable initialisé pour {elementName}, isInScene: {isInScene}");
    }

    // La méthode OnMouseDown a été supprimée car elle est spécifique à la souris.
    // Nous la remplaçons par une méthode publique qui sera appelée par le XR Interaction Toolkit.

    /// <summary>
    /// Cette méthode est appelée lorsque l'élément est sélectionné via une interaction VR (manette ou main).
    /// Elle gère la logique pour les éléments du tableau périodique (pas les atomes déjà dans la scène).
    /// </summary>
    public void SelectElementFromTable()
    {
        // Contrôle par le MenuManager : on ne peut créer des atomes que si on est dans le bon mode.
        if (MenuManager.Instance != null)
        {
            var currentMode = MenuManager.Instance.GetCurrentMode();

            // Si on est en mode liaison, on ne peut cliquer que sur les éléments qui clignotent
            if (currentMode == MenuManager.EAppMode.Bonding_AtomSelection)
            {
                if (ElementHighlighter.Instance != null && !ElementHighlighter.Instance.IsBlinking(this))
                {
                    Debug.Log($"Clic sur {elementName} ignoré car il ne clignote pas.");
                    return;
                }
            }
            // Si on n'est ni en mode liaison, ni en mode visualisation, on ignore le clic
            else if (currentMode != MenuManager.EAppMode.AtomVisualization)
            {
                Debug.Log($"Interaction avec le tableau périodique ignorée. Le mode '{currentMode}' ne le permet pas.");
                return;
            }
        }

        Debug.Log($"=== Sélection VR/Hand Tracking de l'élément {elementName} sur le tableau. ===");

        // S'assure que cette logique ne s'applique qu'aux éléments du tableau (qui ne sont pas "dans la scène")
        if (isInScene)
        {
            Debug.LogWarning($"La méthode SelectElementFromTable() a été appelée sur un atome déjà dans la scène ({elementName}). Elle est prévue pour le tableau périodique. Ignoré.");
            return;
        }

        // --- Logique originale pour faire apparaître la molécule ---
        AtomManager manager = FindObjectOfType<AtomManager>();
        if (manager != null)
        {
            if (manager.HasMaxAtoms())
            {
                Debug.Log("Limite d'éléments atteinte. Le plus ancien sera remplacé.");
            }
            manager.ShowAtomByName(elementName);
        }
        else
        {
            Debug.LogWarning("AtomManager non trouvé dans la scène.");
        }

        // --- Logique originale pour le système de combinaison ---
        // On n'active cette logique que si on n'est pas dans un mode géré par le MenuManager
        if (MenuManager.Instance != null && MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.None)
        {
            if (ElementAssociationManager.Instance != null)
            {
                ElementAssociationManager.Instance.OnElementSelected(elementName, this);
            }
            else
            {
                Debug.LogWarning("ElementAssociationManager non trouvé dans la scène.");
            }
        }
    }
    
    // NOUVELLE MÉTHODE : appelée quand on clique sur une molécule qui vient d'apparaître
    public void OnMoleculeClicked()
    {
        // S'assurer que cette logique ne s'applique qu'aux atomes dans la scène
        if (!isInScene)
        {
            Debug.LogWarning($"OnMoleculeClicked a été appelé sur un élément de l'UI ({elementName}). Ignoré.");
            return;
        }

        Debug.Log($"Molécule cliquée pour interaction : {elementName}");

        // Notifier le nouveau MenuManager pour la logique de liaison
        if (MenuManager.Instance != null)
        {
            MenuManager.Instance.OnAtomInSceneClicked(this);
        }
        
        // ANCIEN SYSTÈME DÉSACTIVÉ
        // Conserver la logique existante pour l'association
        // if (ElementAssociationManager.Instance != null)
        // {
        //     ElementAssociationManager.Instance.OnAtomSelectedForInteraction(elementName, this);
        // }
    }
    
    public void StartHighlight()
    {
        if (ElementHighlighter.Instance != null)
        {
            ElementHighlighter.Instance.StartBlinking(this);
        }
    }
    
    public void StopHighlight()
    {
        if (ElementHighlighter.Instance != null)
        {
            ElementHighlighter.Instance.StopBlinking(this);
        }
    }
    
    public void ResetSelection()
    {
        // Arrêter le highlight quand la sélection est réinitialisée
        StopHighlight();
    }
    
    // MÉTHODES POUR LE SYSTÈME DE LIAISONS
    public void SetBondType(BondSelectionUI.BondType bondType)
    {
        selectedBondType = bondType;
        Debug.Log($"Type de liaison défini à {bondType} pour {elementName}");
    }

    public BondSelectionUI.BondType GetBondType()
    {
        return selectedBondType;
    }

    public bool IsSelected()
    {
        return isSelected;
    }

    public void Deselect()
    {
        isSelected = false;
    }
}