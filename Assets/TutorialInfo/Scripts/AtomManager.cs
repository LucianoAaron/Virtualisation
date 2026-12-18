using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class AtomManager : MonoBehaviour
{
    [Header("Configuration de base")]
    public Transform SpawnPoint;
    public GameObject[] atomPrefabs; // Liste de tes modèles 3D
    public string[] elementNames;    // Doit être dans le même ordre que les prefabs

    [Header("Configuration multi-éléments")]
    public int maxActiveAtoms = 4; // Limite à 4 éléments simultanés
    public float spacingBetweenAtoms = 3f; // Distance entre les éléments

    [Tooltip("Écart (m) entre deux atomes en mode liaison. Doit dépasser la distance d'attraction (1 m) " +
             "pour que les atomes ne se lient pas tout seuls à l'apparition : c'est le joueur qui les rapproche.")]
    public float ecartEmplacementsLiaison = 1.2f;

    // Liste des éléments actuellement actifs
    private List<GameObject> activeAtoms = new List<GameObject>();
    // Emplacement occupé par chaque atome (index d'emplacement -> atome)
    private readonly Dictionary<int, GameObject> emplacements = new Dictionary<int, GameObject>();
    
    [Header("Bond Management")]
    public Material simpleBondMaterial;
    public Material doubleBondMaterial;
    public Material tripleBondMaterial;
    public Material ionicBondMaterial;
    public Material hydrogenBondMaterial;
    
    private Dictionary<AtomClickable, BondSelectionUI.BondType> atomBondTypes = new Dictionary<AtomClickable, BondSelectionUI.BondType>();

    // SUPPRIME [System.Obsolete] ici aussi
    /// <summary>Prefab de l'atome d'un élément (null s'il n'existe pas).</summary>
    public GameObject PrefabDe(ElementChimique e)
    {
        if (e == null) return null;
        int i = System.Array.FindIndex(elementNames, n => ElementsChimiques.Trouver(n) == e);
        return i >= 0 && i < atomPrefabs.Length ? atomPrefabs[i] : null;
    }

    public void ShowAtomByName(string name)
    {

        // NOUVEAU : Si on est en mode visualisation, on nettoie la scène avant d'afficher un nouvel atome.
        if (MenuManager.Instance != null && MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.AtomVisualization)
        {
            ClearAllActiveAtoms();
        }

        // Chercher l'index correspondant : nom exact d'abord, puis le même élément sous un autre nom
        // (la case "Neodym" et la liste "Neodyme" désignent le même élément : la case ne faisait rien apparaître)
        int index = System.Array.IndexOf(elementNames, name);
        if (index < 0)
            index = System.Array.FindIndex(elementNames, n => ElementsChimiques.MemeElement(n, name));
        if (index >= 0 && index < atomPrefabs.Length && atomPrefabs[index] != null)
        {
            ShowAtom(index, name);
            return;
        }

        Debug.LogWarning("Élément non trouvé : " + name);
    }

    private void ShowAtom(int index, string elementName)
    {
        // Vérifier si on a atteint la limite
        if (activeAtoms.Count >= LimiteAtomes)
        {
            Debug.Log($"Limite atteinte ({LimiteAtomes} éléments). Suppression du premier élément.");
            RemoveOldestAtom();
        }

        // Choisir un emplacement libre et calculer la position de spawn
        int emplacement = PremierEmplacementLibre();
        Vector3 spawnPosition = CalculateSpawnPosition(emplacement);

        // Instantier l'élément
        GameObject newAtom = Instantiate(atomPrefabs[index], spawnPosition, Quaternion.identity);
        emplacements[emplacement] = newAtom;

        // Préparation VR : noyau recentré sur le pivot, taille cohérente, collider de prise,
        // pas de lancer au lâcher, script de chimie du type de liaison choisi.
        // (Remplace l'ancienne correction de pivot, qui se basait sur le premier renderer :
        //  un sprite vide au pivot dans la plupart des prefabs, donc aucune correction.)
        var menu = MenuManager.Instance;
        var vr = AtomeVR.Preparer(newAtom,
            menu != null ? menu.GetCurrentMode() : MenuManager.EAppMode.None,
            menu != null ? menu.GetCurrentBondType() : MenuManager.EBondType.Covalent);
        newAtom.transform.position = spawnPosition;
        vr.Origine = spawnPosition;   // l'atome y revient s'il est lâché loin (voir AtomeVR)

        Debug.Log($"Position finale de {elementName}: {newAtom.transform.position} (emplacement {emplacement})");

        // Parent à ce manager pour garder la hiérarchie propre
        newAtom.transform.SetParent(this.transform);

        // Donner un nom unique pour le debugging
        newAtom.name = $"{elementName}_{activeAtoms.Count + 1}";

        // Ajouter à la liste des éléments actifs
        activeAtoms.Add(newAtom);
        
        // Enregistrer l'atome pour le système de liaisons
        AtomClickable atomScript = newAtom.GetComponent<AtomClickable>();
        if (atomScript != null)
        {
            RegisterAtom(atomScript);
        }

        // Mode visualisation : fiche d'identité de l'élément à côté de l'atome
        if (menu != null && menu.GetCurrentMode() == MenuManager.EAppMode.AtomVisualization)
            FicheElement.Afficher(ElementsChimiques.Trouver(elementName), newAtom.transform);

        Debug.Log($"Élément '{elementName}' ajouté. Total d'éléments actifs : {activeAtoms.Count}");
    }

    // Emplacements alternés de part et d'autre du point d'apparition : 0 -> -½ écart, 1 -> +½, 2 -> -1½, 3 -> +1½…
    // En visualisation, un seul atome : au centre.
    private Vector3 CalculateSpawnPosition(int emplacement)
    {
        Vector3 basePosition = SpawnPoint.position;
        bool modeLiaison = MenuManager.Instance != null &&
                           MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.Bonding_AtomSelection;
        if (!modeLiaison) return basePosition;

        // Mode liaison : jusqu'à 8 atomes (CH₄, C₂H₆, deux molécules d'eau…) sur deux rangées de quatre,
        // la 2e rangée plus près du joueur, au même écart que d'habitude : aucune liaison spontanée.
        // Mode Réactions : deux rangées de cinq (CH₄ + 2 O₂ = 9 atomes) ; il y a plus de 7 m libres de chaque côté.
        bool reaction = MenuManager.Instance.GetCurrentBondType() == MenuManager.EBondType.Reaction;
        int[] colonnes = reaction ? new[] { 2, 3, 1, 4, 0 } : new[] { 1, 2, 0, 3 };   // le centre d'abord
        int n = colonnes.Length;
        int colonne = colonnes[emplacement % n], rangee = (emplacement / n) % 2;
        return basePosition + SpawnPoint.right * ((colonne - (n - 1) / 2f) * ecartEmplacementsLiaison)
                            + SpawnPoint.forward * (rangee * ecartEmplacementsLiaison);
    }

    /// <summary>
    /// Endroits libres où les prochains atomes apparaîtront quand on touche le tableau, dans l'ordre où ils serviront
    /// (pour que le panneau d'explication ne les cache pas).
    /// En mode Réactions, les molécules ont leurs propres emplacements (voir ReactionsChimiques).
    /// </summary>
    public IEnumerable<Vector3> EmplacementsApparition()
    {
        if (SpawnPoint == null) yield break;
        var menu = MenuManager.Instance;
        if (menu == null || menu.GetCurrentMode() != MenuManager.EAppMode.Bonding_AtomSelection) { yield return SpawnPoint.position; yield break; }
        if (menu.GetCurrentBondType() == MenuManager.EBondType.Reaction) yield break;
        for (int i = 0; i < 8; i++)
            if (!emplacements.TryGetValue(i, out GameObject occupant) || occupant == null)
                yield return CalculateSpawnPosition(i);
    }

    /// <summary>
    /// Nombre d'atomes à la fois : 8 en mode liaison (avant : 4, si bien que CH₄ — 5 atomes — était impossible),
    /// sinon maxActiveAtoms.
    /// </summary>
    int LimiteAtomes => MenuManager.Instance != null && MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.Bonding_AtomSelection
        ? Mathf.Max(MenuManager.Instance.GetCurrentBondType() == MenuManager.EBondType.Reaction ? 16 : 8, maxActiveAtoms) : maxActiveAtoms;

    private int PremierEmplacementLibre()
    {
        for (int i = 0; ; i++)
            if (!emplacements.TryGetValue(i, out GameObject occupant) || occupant == null)
                return i;
    }

    // Destroy n'agit qu'en fin d'image : on retire d'abord l'atome de la physique, sinon le nouvel atome
    // qui apparaît au même endroit (mode visualisation) le chevauche et se fait repousser.
    private static void DetruireAtome(GameObject atome)
    {
        if (atome == null) return;
        atome.SetActive(false);
        Destroy(atome);
    }

    // Destroy n'agit qu'en fin d'image : on libère l'emplacement tout de suite
    private void LibererEmplacement(GameObject atome)
    {
        foreach (var kv in emplacements.Where(kv => kv.Value == atome).ToList())
            emplacements.Remove(kv.Key);
    }

    private void RemoveOldestAtom()
    {
        if (activeAtoms.Count > 0)
        {
            GameObject oldestAtom = activeAtoms[0];
            activeAtoms.RemoveAt(0);
            
            LibererEmplacement(oldestAtom);
            if (oldestAtom != null)
            {
                Debug.Log($"Suppression de l'élément : {oldestAtom.name}");
                DetruireAtome(oldestAtom);
            }
        }
    }

    public void HideAllAtoms()
    {
        // Méthode originale pour masquer les prefabs (conservée pour compatibilité)
        foreach (GameObject atom in atomPrefabs)
        {
            if (atom != null)
                atom.SetActive(false);
        }
    }

    // NOUVELLE MÉTHODE : Supprimer tous les éléments actifs
    public void ClearAllActiveAtoms()
    {
        Debug.Log("Suppression de tous les éléments actifs");
        
        foreach (GameObject atom in activeAtoms)
        {
            if (atom != null)
            {
                DetruireAtome(atom);
            }
        }
        
        activeAtoms.Clear();
        emplacements.Clear();
        FicheElement.Masquer();
        LiaisonsHydrogene.ToutEffacer();
        ExplicationLiaison.Masquer();
    }

    // Méthodes utilitaires pour obtenir des informations sur les éléments actifs
    public List<GameObject> GetActiveAtoms()
    {
        return new List<GameObject>(activeAtoms);
    }

    public int GetActiveAtomCount()
    {
        return activeAtoms.Count;
    }

    public bool HasMaxAtoms()
    {
        return activeAtoms.Count >= LimiteAtomes;
    }

    // Méthode pour supprimer un élément spécifique
    /// <summary>Fait apparaître un atome à une position donnée (molécules toutes prêtes du mode Réactions).</summary>
    public GameObject AjouterAtomeA(string nom, Vector3 position)
    {
        int avant = activeAtoms.Count;
        ShowAtomByName(nom);
        if (activeAtoms.Count == 0 || activeAtoms.Count < avant) return null;
        var atome = activeAtoms[activeAtoms.Count - 1];
        if (atome == null) return null;
        atome.transform.position = position;
        var vr = atome.GetComponent<AtomeVR>();
        if (vr != null) vr.Origine = position;
        return atome;
    }

    public void RemoveAtom(GameObject atom)
    {
        if (activeAtoms.Contains(atom))
        {
            activeAtoms.Remove(atom);
            LibererEmplacement(atom);
            DetruireAtome(atom);
            Debug.Log($"Élément supprimé. Total d'éléments actifs : {activeAtoms.Count}");
        }
    }
    
    // NOUVELLES MÉTHODES pour le système de liaisons
    public void RegisterAtom(AtomClickable atom)
    {
        if (!atomBondTypes.ContainsKey(atom))
        {
            atomBondTypes[atom] = BondSelectionUI.BondType.Simple; // Type par défaut
        }
    }
    
    public void SetAtomBondType(AtomClickable atom, BondSelectionUI.BondType bondType)
    {
        if (atomBondTypes.ContainsKey(atom))
        {
            atomBondTypes[atom] = bondType;
            atom.SetBondType(bondType);
            
            Debug.Log($"Type de liaison {bondType} assigné à {atom.elementName}");
        }
    }
    
    public BondSelectionUI.BondType GetAtomBondType(AtomClickable atom)
    {
        return atomBondTypes.ContainsKey(atom) ? atomBondTypes[atom] : BondSelectionUI.BondType.Simple;
    }

    // Méthode de debug (optionnelle)
    void Update()
    {
        // Appuyez sur 'C' pour vider tous les éléments actifs
        if (Input.GetKeyDown(KeyCode.C))
        {
            ClearAllActiveAtoms();
        }
        
        // Appuyez sur 'I' pour afficher les informations des éléments actifs
        if (Input.GetKeyDown(KeyCode.I))
        {
            Debug.Log($"Éléments actifs : {activeAtoms.Count}/{maxActiveAtoms}");
            for (int i = 0; i < activeAtoms.Count; i++)
            {
                if (activeAtoms[i] != null)
                {
                    Debug.Log($"  {i}: {activeAtoms[i].name}");
                }
            }
        }
    }
}