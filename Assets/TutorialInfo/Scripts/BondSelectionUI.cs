using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class BondSelectionUI : MonoBehaviour
{
    public static BondSelectionUI Instance;

    private void Awake()
    {
        Instance = this;
    }

    [Header("UI References")]
    public Canvas bondSelectionCanvas;
    public Button simpleBondButton;
    public Button doubleBondButton;
    public Button tripleBondButton;
    public Button ionicBondButton;
    public Button hydrogenBondButton;
    public Button cancelButton;

    [Header("Bond Colors")]
    public Color simpleBondColor = Color.white;
    public Color doubleBondColor = Color.yellow;
    public Color tripleBondColor = Color.red;
    public Color ionicBondColor = Color.blue;
    public Color hydrogenBondColor = Color.green;

    private AtomClickable selectedAtom;  
    private AtomManager atomManager;
    private Camera playerCamera;
    private GameObject menuPanel;

    private static AtomClickable currentAtomForBonds = null;

    public enum BondType
    {
        Simple,
        Double,
        Triple,
        Ionic,
        Hydrogen
    }

    void Start()
    {
        atomManager = FindObjectOfType<AtomManager>();
        playerCamera = Camera.main;

        if (bondSelectionCanvas == null)
            bondSelectionCanvas = GetComponent<Canvas>();

        menuPanel = GameObject.Find("BondMenuPanel");
        if (menuPanel == null)
        {
            Debug.LogError("❌ BondMenuPanel introuvable !");
            return;
        }

        SetupButtons();

        // ✅ Menu visible dès le lancement
        bondSelectionCanvas.gameObject.SetActive(true);
        menuPanel.SetActive(true);

        Debug.Log("✅ BondSelectionUI initialisé et menu affiché");

        
    }

    private void SetupButtons()
    {
        AssignButton(simpleBondButton, BondType.Simple, "Simple");
        AssignButton(doubleBondButton, BondType.Double, "Double");
        AssignButton(tripleBondButton, BondType.Triple, "Triple");
        AssignButton(ionicBondButton, BondType.Ionic, "Ionic");
        AssignButton(hydrogenBondButton, BondType.Hydrogen, "Hydrogen");

        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveAllListeners();
            cancelButton.onClick.AddListener(() =>
            {
                Debug.Log("➡ Bouton Cancel cliqué");
                if (BondCompatibilityManager.Instance != null)
                {
                    BondCompatibilityManager.Instance.StopAllHighlighting();
                }
                HideMenu(true);
            });
        }
    }

    private void AssignButton(Button button, BondType bondType, string name)
    {
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                Debug.Log($"➡ Bouton {name} cliqué");
                OnBondButtonClicked(bondType);
            });
        }
    }

    public void ShowMenu(AtomClickable atom)
    {
        if (atom == null)
        {
            Debug.LogError("❌ ShowMenu appelé avec atom = NULL !");
            return;
        }

        selectedAtom = atom;
        currentAtomForBonds = atom;

        // Marque l'atome comme sélectionné
        AtomClickable[] allAtoms = FindObjectsOfType<AtomClickable>();
        foreach (AtomClickable other in allAtoms)
            other.Deselect();
        atom.isSelected = true;

        if (menuPanel != null)
        {
            menuPanel.SetActive(true);

            if (playerCamera != null)
            {
                Vector3 screenPos = playerCamera.WorldToScreenPoint(atom.transform.position);
                screenPos.x = Mathf.Clamp(screenPos.x, 100, Screen.width - 100);
                screenPos.y = Mathf.Clamp(screenPos.y, 100, Screen.height - 100);
                menuPanel.transform.position = screenPos;
            }
        }

        FilterAvailableBonds(atom.elementName);
    }

    private void FilterAvailableBonds(string elementName)
    {
        if (BondCompatibilityManager.Instance != null)
        {
            List<BondType> allowed = BondCompatibilityManager.Instance.GetCompatibleBonds(elementName);

            simpleBondButton.interactable = allowed.Contains(BondType.Simple);
            doubleBondButton.interactable = allowed.Contains(BondType.Double);
            tripleBondButton.interactable = allowed.Contains(BondType.Triple);
            ionicBondButton.interactable = allowed.Contains(BondType.Ionic);
            hydrogenBondButton.interactable = allowed.Contains(BondType.Hydrogen);

            Debug.Log($"Compatibilité {elementName} : {string.Join(", ", allowed)}");
        }
        else
        {
            EnableAllButtons();
        }
    }

    private void EnableAllButtons()
    {
        if (simpleBondButton != null) simpleBondButton.interactable = true;
        if (doubleBondButton != null) doubleBondButton.interactable = true;
        if (tripleBondButton != null) tripleBondButton.interactable = true;
        if (ionicBondButton != null) ionicBondButton.interactable = true;
        if (hydrogenBondButton != null) hydrogenBondButton.interactable = true;
    }

    private void OnBondButtonClicked(BondType bondType)
    {
        if (BondCompatibilityManager.Instance != null)
            BondCompatibilityManager.Instance.HighlightCompatibleAtoms(bondType);

        SelectBondType(bondType);
    }

    private void SelectBondType(BondType bondType)
    {
        AtomClickable targetAtom = selectedAtom ?? currentAtomForBonds;

        if (targetAtom == null)
        {
            Debug.LogError("❌ Aucun atome trouvé !");
            return;
        }

        targetAtom.SetBondType(bondType);

        Renderer rend = targetAtom.GetComponent<Renderer>();
        if (rend != null)
            rend.material.color = GetBondColor(bondType);

        if (atomManager != null)
            atomManager.SetAtomBondType(targetAtom, bondType);

        Debug.Log($"✅ Liaison {bondType} appliquée à {targetAtom.elementName}");

        // ✅ Désactive tous les boutons avant de fermer le menu
        DisableAllButtons();

        // ✅ Cache tout (Canvas + Panel)
        HideMenu(true);
    }
    private void DisableAllButtons()
    {
        if (simpleBondButton != null) simpleBondButton.gameObject.SetActive(false);
        if (doubleBondButton != null) doubleBondButton.gameObject.SetActive(false);
        if (tripleBondButton != null) tripleBondButton.gameObject.SetActive(false);
        if (ionicBondButton != null) ionicBondButton.gameObject.SetActive(false);
        if (hydrogenBondButton != null) hydrogenBondButton.gameObject.SetActive(false);
        if (cancelButton != null) cancelButton.gameObject.SetActive(false);

        Debug.Log("➡ Tous les boutons ont été masqués (désactivés dans la hiérarchie)");
    }



    public Color GetBondColor(BondType bondType)
    {
        switch (bondType)
        {
            case BondType.Simple: return simpleBondColor;
            case BondType.Double: return doubleBondColor;
            case BondType.Triple: return tripleBondColor;
            case BondType.Ionic: return ionicBondColor;
            case BondType.Hydrogen: return hydrogenBondColor;
            default: return Color.white;
        }
    }

    public void HideMenu(bool resetSelection)
    {
        // ✅ Désactive le panneau des boutons
        if (menuPanel != null)
            menuPanel.SetActive(false);

        // ✅ Désactive aussi le Canvas entier (donc plus de boutons visibles)
        if (bondSelectionCanvas != null)
            bondSelectionCanvas.gameObject.SetActive(false);

        if (resetSelection)
        {
            selectedAtom = null;
            currentAtomForBonds = null;
        }

        Debug.Log("↘ Tous les boutons et le Canvas ont été cachés");
    }


}
