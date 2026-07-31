using UnityEngine;

public class DraggableAtom : MonoBehaviour
{
    private bool isDragging = false;
    private Vector3 offset;
    private Camera mainCamera;
    
    [Header("Configuration")]
    public float interactionDistance = 2f; // Distance pour déclencher la réaction
    
    private AtomClickable atomClickable;

    [System.Obsolete]
    void Start()
    {
        mainCamera = Camera.main;
        if (mainCamera == null)
            mainCamera = FindObjectOfType<Camera>();
            
        atomClickable = GetComponent<AtomClickable>();
        
        // Change la couleur pour indiquer que c'est déplaçable
        if (atomClickable != null && atomClickable.elementRenderer != null)
        {
            atomClickable.elementRenderer.material.color = Color.cyan;
        }
        
        Debug.Log($"{gameObject.name} est maintenant déplaçable !");
    }

    void OnMouseDown()
    {
        if (mainCamera == null) return;
        
        isDragging = true;
        
        // Calcule l'offset entre la souris et l'objet
        Vector3 mousePos = Input.mousePosition;
        mousePos.z = mainCamera.WorldToScreenPoint(transform.position).z;
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(mousePos);
        offset = transform.position - worldPos;
    }

    [System.Obsolete]
    void OnMouseDrag()
    {
        if (!isDragging || mainCamera == null) return;
        
        // Déplace l'objet avec la souris
        Vector3 mousePos = Input.mousePosition;
        mousePos.z = mainCamera.WorldToScreenPoint(transform.position).z;
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(mousePos);
        transform.position = worldPos + offset;
        
        // Vérifie les interactions possibles
        CheckForInteractions();
    }

    void OnMouseUp()
    {
        isDragging = false;
    }

    [System.Obsolete]
    private void CheckForInteractions()
    {
        // Trouve tous les autres atomes déplaçables
        DraggableAtom[] otherAtoms = FindObjectsOfType<DraggableAtom>();
        
        foreach (DraggableAtom other in otherAtoms)
        {
            if (other == this) continue;
            
            float distance = Vector3.Distance(transform.position, other.transform.position);
            
            if (distance <= interactionDistance)
            {
                Debug.Log($"Contact détecté entre {gameObject.name} et {other.gameObject.name} !");
                TriggerChemicalReaction(other);
                return;
            }
        }
    }
    
    private void TriggerChemicalReaction(DraggableAtom otherAtom)
    {
        // Empêche les interactions multiples
        isDragging = false;
        otherAtom.isDragging = false;
        
        // Informe le manager de la réaction
        if (ElementAssociationManager.Instance != null)
        {
            string element1 = atomClickable != null ? atomClickable.elementName : gameObject.name;
            string element2 = otherAtom.atomClickable != null ? otherAtom.atomClickable.elementName : otherAtom.gameObject.name;
            
            // Trouve le point de contact
            Vector3 contactPoint = (transform.position + otherAtom.transform.position) / 2f;
            
            // Déclenche la réaction chimique
            ChemicalReactionManager.Instance?.CreateMolecule(element1, element2, contactPoint, gameObject, otherAtom.gameObject);
        }
    }
}