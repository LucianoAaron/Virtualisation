using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public class ElementAssociationManager : MonoBehaviour
{
    public static ElementAssociationManager Instance;

    public Dictionary<string, List<string>> associations = new Dictionary<string, List<string>>();
    
    private AtomClickable currentSelectedElement;
    private List<AtomClickable> allElements = new List<AtomClickable>();
    
    // Nouveau : gestion des molécules sélectionnées pour interaction
    public AtomClickable FirstSelectedAtom { get; private set; }
    public AtomClickable SecondSelectedAtom { get; private set; }

    void Awake()
    {
        Instance = this;

        // Groupe 1 - Métaux alcalins
    associations["Hydrogen"] = new List<string> { "Oxygen", "Nitrogen", "Carbone", "Chlore", "Fluore", "Brome", "Iode", "Soufre", "Phosphore" };
    associations["Lithium"] = new List<string> { "Fluore", "Chlore", "Brome", "Iode", "Oxygen", "Nitrogen", "Carbone", "Soufre" };
    associations["Sodium"] = new List<string> { "Chlore", "Fluore", "Brome", "Iode", "Oxygen", "Soufre", "Phosphore", "Carbone" };
    associations["Potassium"] = new List<string> { "Chlore", "Fluore", "Brome", "Iode", "Oxygen", "Soufre", "Nitrogen", "Carbone" };
    associations["Rubidium"] = new List<string> { "Chlore", "Fluore", "Brome", "Iode", "Oxygen", "Soufre" };
    associations["Cesium"] = new List<string> { "Chlore", "Fluore", "Brome", "Iode", "Oxygen", "Soufre" };
    associations["Francium"] = new List<string> { "Fluore", "Chlore", "Oxygen" };

    // Groupe 2 - Métaux alcalino-terreux
    associations["Beryllium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Carbone", "Nitrogen" };
    associations["Magnesium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Soufre", "Nitrogen", "Carbone", "Phosphore" };
    associations["Calcium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Carbone", "Soufre", "Phosphore", "Nitrogen" };
    associations["Strontium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Soufre", "Carbone" };
    associations["Barium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Soufre", "Carbone" };
    associations["Radium"] = new List<string> { "Oxygen", "Chlore", "Fluore" };

    // Groupe 3 - Métaux de transition
    associations["Scandium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Yttrium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Lanthanum"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Actinium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };

    // Groupe 4 - Métaux de transition
    associations["Titanium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Zirconium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Hafnium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen" };
    associations["Rutherfordium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };

    // Groupe 5 - Métaux de transition
    associations["Vanadium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Niobium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Tantalum"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Dubnium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };

    // Groupe 6 - Métaux de transition
    associations["Chromium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Molybdenum"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Tungsten"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Seaborgium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };

    // Groupe 7 - Métaux de transition
    associations["Manganese"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Technetium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen" };
    associations["Rhenium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Bohrium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };

    // Groupe 8 - Métaux de transition
    associations["Iron"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre", "Phosphore" };
    associations["Ruthenium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Osmium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen" };
    associations["Hassium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 9 - Métaux de transition
    associations["Cobalt"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre", "Phosphore" };
    associations["Rhodium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Iridium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen" };
    associations["Meitnerium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 10 - Métaux de transition
    associations["Nickel"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre", "Phosphore" };
    associations["Palladium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Hydrogen" };
    associations["Platinum"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Hydrogen" };
    associations["Darmstadtium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 11 - Métaux de transition
    associations["Copper"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre", "Phosphore" };
    associations["Silver"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Gold"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Roentgenium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 12 - Métaux de transition
    associations["Zinc"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre", "Phosphore" };
    associations["Cadmium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Mercure"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Copernicium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 13 - Métaux pauvres et métalloïdes
    associations["Boron"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen", "Carbone", "Hydrogen" };
    associations["Aluminum"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Gallium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Indium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen" };
    associations["Thallium"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen" };
    associations["Nihonium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 14 - Carbonee et assimilés
    associations["Carbone"] = new List<string> { "Oxygen", "Hydrogen", "Nitrogen", "Chlore", "Fluore", "Soufre", "Phosphore", "Silicon" };
    associations["Silicon"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen", "Carbone", "Hydrogen" };
    associations["Germanium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen", "Carbone", "Hydrogen" };
    associations["Tin"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Lead"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Flerovium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 15 - Azote et assimilés
    associations["Nitrogen"] = new List<string> { "Hydrogen", "Oxygen", "Carbone", "Fluore", "Chlore", "Phosphore" };
    associations["Phosphore"] = new List<string> { "Oxygen", "Hydrogen", "Chlore", "Fluore", "Nitrogen", "Carbone", "Soufre" };
    associations["Arsenic"] = new List<string> { "Oxygen", "Hydrogen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Antimony"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Bismuth"] = new List<string> { "Oxygen", "Chlore", "Fluore", "Nitrogen", "Carbone" };
    associations["Moscovium"] = new List<string> { "Oxygen", "Fluore" };

    // Groupe 16 - Oxygène et assimilés
    associations["Oxygen"] = new List<string> { "Hydrogen", "Carbone", "Nitrogen", "Soufre", "Phosphore", "Silicon", "Iron", "Aluminum" };
    associations["Soufre"] = new List<string> { "Oxygen", "Hydrogen", "Carbone", "Nitrogen", "Phosphore", "Iron", "Copper", "Zinc" };
    associations["Selenium"] = new List<string> { "Oxygen", "Hydrogen", "Carbone", "Nitrogen" };
    associations["Tellurium"] = new List<string> { "Oxygen", "Hydrogen", "Carbone", "Nitrogen" };
    associations["Polonium"] = new List<string> { "Oxygen", "Hydrogen" };
    associations["Livermorium"] = new List<string> { "Oxygen" };
    
    // Groupe 17 - Halogènes
    associations["Fluore"] = new List<string> { "Hydrogen", "Carbone", "Nitrogen", "Oxygen", "Sodium", "Potassium", "Calcium", "Iron" };
    associations["Chlore"] = new List<string> { "Hydrogen", "Sodium", "Potassium", "Calcium", "Carbone", "Nitrogen", "Oxygen", "Iron" };
    associations["Brome"] = new List<string> { "Hydrogen", "Sodium", "Potassium", "Carbone", "Nitrogen", "Oxygen" };
    associations["Iode"] = new List<string> { "Hydrogen", "Sodium", "Potassium", "Carbone", "Nitrogen", "Oxygen" };
    associations["Astatine"] = new List<string> { "Hydrogen", "Carbone", "Oxygen" };
    associations["Tennessine"] = new List<string> { "Hydrogen" };

    // Groupe 18 - Gaz nobles
    associations["Helium"] = new List<string> { }; // Généralement inerte
    associations["Neon"] = new List<string> { }; // Généralement inerte
    associations["Argon"] = new List<string> { }; // Généralement inerte
    associations["Krypton"] = new List<string> { "Fluore" }; // Quelques composés rares
    associations["Xenon"] = new List<string> { "Fluore", "Oxygen" }; // Quelques composés
    associations["Radon"] = new List<string> { "Fluore" }; // Très peu de composés
    associations["Oganesson"] = new List<string> { }; // Propriétés inconnues

    // Lanthanides
    associations["Cerium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Praseodymium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Neodymium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Promethium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Samarium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Europium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Gadolinium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Terbium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Dysprosium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Holmium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Erbium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Thulium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Ytterbium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Lutetium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };

    // Actinides
    associations["Thorium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Protactinium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Uranium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Neptunium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Plutonium"] = new List<string> { "Oxygen", "Fluore", "Chlore", "Nitrogen" };
    associations["Americium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Curium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Berkelium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Californium"] = new List<string> { "Oxygen", "Fluore", "Chlore" };
    associations["Einsteinium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Fermium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Mendelevium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Nobelium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Lawrencium"] = new List<string> { "Oxygen", "Fluore" };

    // Éléments super-lourds (propriétés largement théoriques)
    associations["Ununtrium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Ununpentium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Ununseptium"] = new List<string> { "Oxygen", "Fluore" };
    associations["Ununoctium"] = new List<string> { }; // Propriétés inconnues

        // Log pour vérifier les associations
        Debug.Log($"Associations initialisées avec {associations.Count} éléments.");
    }

    [System.Obsolete]
    void Start()
    {
        // Trouve tous les éléments dans la scène
        FindAllElements();
    }

    [System.Obsolete]
    private void FindAllElements()
    {
        AtomClickable[] foundElements = FindObjectsOfType<AtomClickable>();
        allElements.AddRange(foundElements);
        Debug.Log($"Trouvé {allElements.Count} éléments dans la scène");
    }

    // Les listes mélangent noms anglais et français ("Nitrogen", "Fluore", "Carbone") : on compare les éléments
    // via la fiche des éléments plutôt que les chaînes, sinon "Azote" ou "Fluor" ne sont jamais trouvés.
    public List<string> GetAssociatedElements(string element)
    {
        if (associations.ContainsKey(element))
            return associations[element];
        foreach (var kv in associations)
            if (ElementsChimiques.MemeElement(kv.Key, element)) return kv.Value;
        return new List<string>();
    }
    
    public void OnElementSelected(string elementName, AtomClickable clickedElement)
    {
        Debug.Log($"Sélection de l'élément : {elementName}");
        
        // Désélectionne l'élément précédent s'il y en a un
        if (currentSelectedElement != null)
        {
            currentSelectedElement.ResetSelection();
            StopAllHighlighting();
        }
        
        // Définit le nouvel élément sélectionné
        currentSelectedElement = clickedElement;
        
        // Trouve les éléments associés et les fait clignoter
        HighlightAssociatedElements(elementName);
    }
    
    // NOUVELLE MÉTHODE : Gestion de la sélection pour interaction
    public void OnAtomSelectedForInteraction(string elementName, AtomClickable clickedAtom)
    {
        Debug.Log($"Atome sélectionné pour interaction : {elementName}");
        
        if (FirstSelectedAtom == null)
        {
            // Premier atome sélectionné
            FirstSelectedAtom = clickedAtom;
            Debug.Log($"Premier atome : {elementName}");
        }
        else if (SecondSelectedAtom == null && clickedAtom != FirstSelectedAtom)
        {
            // Deuxième atome sélectionné
            SecondSelectedAtom = clickedAtom;
            Debug.Log($"Deuxième atome : {elementName}");
            
            // Vérifie si l\'association est possible
            CheckPossibleInteraction();
        }
        else
        {
            // Reset si on clique sur un troisième atome
            ResetAtomSelection();
            FirstSelectedAtom = clickedAtom;
            Debug.Log($"Reset - Premier atome : {elementName}");
        }
    }
    
    private void CheckPossibleInteraction()
    {
        if (FirstSelectedAtom == null || SecondSelectedAtom == null) return; 
        
        string first = FirstSelectedAtom.elementName;
        string second = SecondSelectedAtom.elementName;
        
        // Vérifie si ces deux éléments peuvent s\'associer
        List<string> firstAssociations = GetAssociatedElements(first);
        List<string> secondAssociations = GetAssociatedElements(second);
        
        if (firstAssociations.Any(a => ElementsChimiques.MemeElement(a, second)) ||
            secondAssociations.Any(a => ElementsChimiques.MemeElement(a, first)))
        {
            Debug.Log($"Association possible entre {first} et {second} !");
            // Ici on va ajouter la logique de formation de molécule
            StartMoleculeInteraction();
        }
        else
        {
            Debug.Log($"Association impossible entre {first} et {second}");
            ResetAtomSelection();
        }
    }
    
    private void StartMoleculeInteraction()
    {
        // Active le mode \"déplacement\" sur les deux atomes
        if (FirstSelectedAtom != null)
        {
            MakeDraggable(FirstSelectedAtom.gameObject);
        }
        if (SecondSelectedAtom != null)
        {
            MakeDraggable(SecondSelectedAtom.gameObject);
        }
        
        Debug.Log("Les molécules sont maintenant déplaçables ! Rapprochez-les pour créer une liaison.");
    }
    
    private void MakeDraggable(GameObject atom)
    {
        // Ajoute le composant de déplacement s\'il n\'existe pas
        if (atom.GetComponent<DraggableAtom>() == null)
        {
            atom.AddComponent<DraggableAtom>();
        }
    }
    
    public void ResetAtomSelection()
    {
        FirstSelectedAtom = null;
        SecondSelectedAtom = null;
        Debug.Log("Sélection d\'atomes réinitialisée");
    }
    
    private void HighlightAssociatedElements(string selectedElement)
    {
        List<string> associatedElements = GetAssociatedElements(selectedElement);
        
        Debug.Log($"Éléments associés à {selectedElement}: {string.Join(", ", associatedElements)}");
        
        // Fait clignoter l'élément sélectionné LUI-MÊME
        if (currentSelectedElement != null)
        {
            currentSelectedElement.StartHighlight();
            Debug.Log($"Début du clignotement pour l'élément sélectionné : {currentSelectedElement.elementName}");
        }
        
        // Fait clignoter tous les éléments compatibles
        foreach (AtomClickable element in allElements)
        {
            if (element != currentSelectedElement && associatedElements.Any(a => ElementsChimiques.MemeElement(a, element.elementName)))
            {
                element.StartHighlight();
                Debug.Log($"Début du clignotement pour : {element.elementName}");
            }
        }
    }
    
    private void StopAllHighlighting()
    {
        foreach (AtomClickable element in allElements)
        {
            element.StopHighlight();
        }
    }
    
    // Méthode pour désélectionner (utile pour un bouton "Clear" par exemple)
    public void ClearSelection()
    {
        if (currentSelectedElement != null)
        {
            currentSelectedElement.ResetSelection();
            currentSelectedElement = null;
        }
        StopAllHighlighting();
    }
}