using System.Collections.Generic;
using UnityEngine;

public class BondCompatibilityManager : MonoBehaviour
{
    public static BondCompatibilityManager Instance;
    
    [Header("Configuration des compatibilités")]
    private Dictionary<string, List<BondSelectionUI.BondType>> elementBondCompatibility;
    
    void Awake()
    {
        Instance = this;
        InitializeBondCompatibilities();
    }
    
    private void InitializeBondCompatibilities()
    {
        elementBondCompatibility = new Dictionary<string, List<BondSelectionUI.BondType>>();
        
        // === LIAISONS COVALENTES SIMPLES ===
        // Hydrogène - forme principalement des liaisons simples
        elementBondCompatibility["Hydrogen"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Hydrogen 
        };
        
        // Métaux alcalins - liaisons ioniques principalement
        elementBondCompatibility["Lithium"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic 
        };
        elementBondCompatibility["Sodium"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic 
        };
        elementBondCompatibility["Potassium"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic 
        };
        
        // Métaux alcalino-terreux - liaisons ioniques
        elementBondCompatibility["Magnesium"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic 
        };
        elementBondCompatibility["Calcium"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic 
        };
        
        // === LIAISONS MULTIPLES ===
        // Carbone - peut former toutes les liaisons covalentes
        elementBondCompatibility["Carbone"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Double, 
            BondSelectionUI.BondType.Triple 
        };
        
        // Azote - liaisons simples, doubles et triples
        elementBondCompatibility["Nitrogen"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Double, 
            BondSelectionUI.BondType.Triple,
            BondSelectionUI.BondType.Hydrogen 
        };
        
        // Oxygène - liaisons simples et doubles principalement
        elementBondCompatibility["Oxygen"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Double,
            BondSelectionUI.BondType.Hydrogen 
        };
        
        // Soufre - similaire à l'oxygène
        elementBondCompatibility["Soufre"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Double 
        };
        
        // === HALOGÈNES ===
        // Principalement des liaisons simples et ioniques
        elementBondCompatibility["Fluore"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Ionic,
            BondSelectionUI.BondType.Hydrogen 
        };
        elementBondCompatibility["Chlore"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Ionic 
        };
        elementBondCompatibility["Brome"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Ionic 
        };
        elementBondCompatibility["Iode"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Ionic 
        };
        
        // === MÉTAUX DE TRANSITION ===
        // Peuvent former des liaisons ioniques et quelques covalentes
        elementBondCompatibility["Iron"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic, 
            BondSelectionUI.BondType.Simple 
        };
        elementBondCompatibility["Copper"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic, 
            BondSelectionUI.BondType.Simple 
        };
        elementBondCompatibility["Zinc"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic, 
            BondSelectionUI.BondType.Simple 
        };
        
        // === MÉTALLOÏDES ===
        elementBondCompatibility["Silicon"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Double 
        };
        elementBondCompatibility["Phosphore"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple, 
            BondSelectionUI.BondType.Double, 
            BondSelectionUI.BondType.Triple 
        };
        
        // === MÉTAUX PAUVRES ===
        elementBondCompatibility["Aluminum"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic, 
            BondSelectionUI.BondType.Simple 
        };
        elementBondCompatibility["Lead"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Ionic, 
            BondSelectionUI.BondType.Simple 
        };
        
        // === GAZ NOBLES ===
        // Généralement inertes, mais quelques composés rares existent
        elementBondCompatibility["Helium"] = new List<BondSelectionUI.BondType> { };
        elementBondCompatibility["Neon"] = new List<BondSelectionUI.BondType> { };
        elementBondCompatibility["Argon"] = new List<BondSelectionUI.BondType> { };
        elementBondCompatibility["Xenon"] = new List<BondSelectionUI.BondType> 
        { 
            BondSelectionUI.BondType.Simple 
        };
        
        Debug.Log($"Compatibilités de liaisons initialisées pour {elementBondCompatibility.Count} éléments");
    }
    
    // Retourne les types de liaisons possibles pour un élément
    public List<BondSelectionUI.BondType> GetCompatibleBonds(string elementName)
    {
        if (elementBondCompatibility.ContainsKey(elementName))
        {
            return elementBondCompatibility[elementName];
        }
        
        // Par défaut, retourne la liaison simple si l'élément n'est pas défini
        return new List<BondSelectionUI.BondType> { BondSelectionUI.BondType.Simple };
    }
    
    // Retourne tous les éléments compatibles avec un type de liaison donné
    public List<string> GetElementsForBondType(BondSelectionUI.BondType bondType)
    {
        List<string> compatibleElements = new List<string>();
        
        foreach (var kvp in elementBondCompatibility)
        {
            if (kvp.Value.Contains(bondType))
            {
                compatibleElements.Add(kvp.Key);
            }
        }
        
        Debug.Log($"Éléments compatibles avec {bondType}: {string.Join(", ", compatibleElements)}");
        return compatibleElements;
    }
    
    // Vérifie si un élément peut former un type de liaison spécifique
    public bool IsCompatible(string elementName, BondSelectionUI.BondType bondType)
    {
        List<BondSelectionUI.BondType> compatibleBonds = GetCompatibleBonds(elementName);
        return compatibleBonds.Contains(bondType);
    }
    
    // Méthode pour faire clignoter tous les atomes compatibles avec une liaison
    public void HighlightCompatibleAtoms(BondSelectionUI.BondType bondType)
    {
        Debug.Log($"=== HIGHLIGHT DES ATOMES POUR LIAISON {bondType} ===");
        
        // Trouve tous les atomes dans la scène
        AtomClickable[] allAtoms = FindObjectsByType<AtomClickable>(FindObjectsSortMode.None);
        List<AtomClickable> allAtomsList = new List<AtomClickable>(allAtoms);

        // Arrête tous les clignotements en cours
        if (ElementHighlighter.Instance != null)
        {
            ElementHighlighter.Instance.StopAllBlinking(allAtomsList);
        }
        
        List<string> compatibleElements = GetElementsForBondType(bondType);
        
        int highlightedCount = 0;
        
        foreach (AtomClickable atom in allAtoms)
        {
            if (atom.isInScene) continue; // Ne pas faire clignoter les atomes déjà dans la scène

            if (compatibleElements.Contains(atom.elementName))
            {
                atom.StartHighlight();
                highlightedCount++;
                Debug.Log($"Highlight activé pour : {atom.elementName}");
            }
        }
        
        Debug.Log($"Total d'atomes mis en surbrillance : {highlightedCount}");
    }

    // ✅ NOUVELLE MÉTHODE : Gère spécifiquement le cas "Covalent"
    public void HighlightCovalentCompatibleAtoms()
    {
        Debug.Log("=== HIGHLIGHT DES ATOMES POUR LIAISON COVALENTE (Simple, Double, Triple) ===");

        AtomClickable[] allAtoms = FindObjectsByType<AtomClickable>(FindObjectsSortMode.None);
        List<AtomClickable> allAtomsList = new List<AtomClickable>(allAtoms);

        if (ElementHighlighter.Instance != null)
        {
            ElementHighlighter.Instance.StopAllBlinking(allAtomsList);
        }

        // Récupère les éléments pour chaque type de liaison covalente
        List<string> simpleBondElements = GetElementsForBondType(BondSelectionUI.BondType.Simple);
        List<string> doubleBondElements = GetElementsForBondType(BondSelectionUI.BondType.Double);
        List<string> tripleBondElements = GetElementsForBondType(BondSelectionUI.BondType.Triple);

        // Combine les listes et supprime les doublons
        HashSet<string> allCovalentElements = new HashSet<string>(simpleBondElements);
        allCovalentElements.UnionWith(doubleBondElements);
        allCovalentElements.UnionWith(tripleBondElements);

        int highlightedCount = 0;
        foreach (AtomClickable atom in allAtoms)
        {
            if (atom.isInScene) continue; // Ne pas faire clignoter les atomes déjà dans la scène

            if (allCovalentElements.Contains(atom.elementName))
            {
                atom.StartHighlight();
                highlightedCount++;
                Debug.Log($"Highlight COVALENT activé pour : {atom.elementName}");
            }
        }
        Debug.Log($"Total d'atomes COVALENTS mis en surbrillance : {highlightedCount}");
    }
    
    // Arrête tous les clignotements
    public void StopAllHighlighting()
    {
        if (ElementHighlighter.Instance != null)
        {
            AtomClickable[] allAtoms = FindObjectsByType<AtomClickable>(FindObjectsSortMode.None);
            ElementHighlighter.Instance.StopAllBlinking(new List<AtomClickable>(allAtoms));
        }
        
        Debug.Log("Tous les clignotements arrêtés");
    }
}