using UnityEngine;
using System.Collections.Generic;

public class AtomManager : MonoBehaviour
{
    [Header("Configuration de base")]
    public Transform SpawnPoint;
    public GameObject[] atomPrefabs; // Liste de tes modèles 3D
    public string[] elementNames;    // Doit être dans le même ordre que les prefabs

    [Header("Configuration multi-éléments")]
    public int maxActiveAtoms = 4; // Limite à 4 éléments simultanés
    public float spacingBetweenAtoms = 3f; // Distance entre les éléments

    // Liste des éléments actuellement actifs
    private List<GameObject> activeAtoms = new List<GameObject>();
    
    [Header("Bond Management")]
    public Material simpleBondMaterial;
    public Material doubleBondMaterial;
    public Material tripleBondMaterial;
    public Material ionicBondMaterial;
    public Material hydrogenBondMaterial;
    
    private Dictionary<AtomClickable, BondSelectionUI.BondType> atomBondTypes = new Dictionary<AtomClickable, BondSelectionUI.BondType>();

    // SUPPRIME [System.Obsolete] ici aussi
    public void ShowAtomByName(string name)
    {
        // NOUVEAU : Si on est en mode visualisation, on nettoie la scène avant d'afficher un nouvel atome.
        if (MenuManager.Instance != null && MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.AtomVisualization)
        {
            ClearAllActiveAtoms();
        }

        // Chercher l'index correspondant
        for (int i = 0; i < elementNames.Length; i++)
        {
            if (elementNames[i] == name)
            {
                ShowAtom(i, name);
                return;
            }
        }

        Debug.LogWarning("Élément non trouvé : " + name);
    }

    private void ShowAtom(int index, string elementName)
    {
        // Vérifier si on a atteint la limite
        if (activeAtoms.Count >= maxActiveAtoms)
        {
            Debug.Log($"Limite atteinte ({maxActiveAtoms} éléments). Suppression du premier élément.");
            RemoveOldestAtom();
        }

        // Calculer la position de spawn
        Vector3 spawnPosition = CalculateSpawnPosition();
        Debug.Log($"Position calculée pour {elementName}: {spawnPosition}");

        // Instantier l'élément
        GameObject newAtom = Instantiate(atomPrefabs[index], spawnPosition, Quaternion.identity);

        // NOUVEAU : Tentative de correction automatique du pivot
        Renderer atomRenderer = newAtom.GetComponentInChildren<Renderer>();
        if (atomRenderer != null)
        {
            Vector3 visualCenter = atomRenderer.bounds.center;
            Vector3 rootPosition = newAtom.transform.position;
            Vector3 offset = visualCenter - rootPosition;
            
            // On déplace l'objet racine pour que son centre visuel soit à la position de spawn
            newAtom.transform.position = spawnPosition - offset;
            Debug.Log($"Pivot de {elementName} corrigé. Offset de {offset}. Nouvelle position: {newAtom.transform.position}");
        }
        else
        {
            // Fallback si pas de renderer, on utilise l'ancienne méthode
            newAtom.transform.position = spawnPosition;
        }

        Debug.Log($"Position finale de {elementName}: {newAtom.transform.position}");

        // CORRECTION : Stabiliser l'élément s'il a un Rigidbody
        Rigidbody rb = newAtom.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;        // Arrêter tout mouvement
            rb.angularVelocity = Vector3.zero; // Arrêter toute rotation
        }
        
        // Si l'élément a un Collider et qu'on veut éviter les collisions
        Collider col = newAtom.GetComponent<Collider>();
        if (col != null)
        {
        }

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

        Debug.Log($"Élément '{elementName}' ajouté. Total d'éléments actifs : {activeAtoms.Count}");
    }

    private Vector3 CalculateSpawnPosition()
    {
        Vector3 basePosition = SpawnPoint.position;
        
        // Tous les éléments apparaissent au même point
        return basePosition;
    }

    private void RemoveOldestAtom()
    {
        if (activeAtoms.Count > 0)
        {
            GameObject oldestAtom = activeAtoms[0];
            activeAtoms.RemoveAt(0);
            
            if (oldestAtom != null)
            {
                Debug.Log($"Suppression de l'élément : {oldestAtom.name}");
                Destroy(oldestAtom);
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
                Destroy(atom);
            }
        }
        
        activeAtoms.Clear();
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
        return activeAtoms.Count >= maxActiveAtoms;
    }

    // Méthode pour supprimer un élément spécifique
    public void RemoveAtom(GameObject atom)
    {
        if (activeAtoms.Contains(atom))
        {
            activeAtoms.Remove(atom);
            Destroy(atom);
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