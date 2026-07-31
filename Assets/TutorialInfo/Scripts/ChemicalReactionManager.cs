using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChemicalReactionManager : MonoBehaviour
{
    public static ChemicalReactionManager Instance;
    
    [Header("Configuration des réactions")]
    public float animationDuration = 2f;
    public Color reactionColor = Color.yellow;
    
    // Dictionnaire des formules chimiques
    private Dictionary<string, string> reactions = new Dictionary<string, string>();
    
    void Awake()
    {
        Instance = this;
        InitializeReactions();
    }
    
    private void InitializeReactions()
    {
        // Définit les réactions possibles (clé = éléments triés, valeur = résultat)
        reactions["Hydrogen+Oxygen"] = "H₂O (Eau)";
        reactions["Hydrogen+Chlore"] = "HCl (Acide chlorhydrique)";
        reactions["Carbone+Oxygen"] = "CO₂ (Dioxyde de carbone)";
        reactions["Hydrogen+Azote"] = "NH₃ (Ammoniac)";
        
        // Ajoute les combinaisons inverses
        reactions["Oxygen+Hydrogen"] = "H₂O (Eau)";
        reactions["Chlore+Hydrogen"] = "HCl (Acide chlorhydrique)";
        reactions["Oxygen+Carbone"] = "CO₂ (Dioxyde de carbone)";
        reactions["Azote+Hydrogen"] = "NH₃ (Ammoniac)";
    }
    
    public void CreateMolecule(string element1, string element2, Vector3 position, GameObject atom1, GameObject atom2)
    {
        string reactionKey = element1 + "+" + element2;
        
        if (reactions.ContainsKey(reactionKey))
        {
            string moleculeName = reactions[reactionKey];
            Debug.Log($"Réaction chimique : {element1} + {element2} = {moleculeName}");
            
            StartCoroutine(PlayReactionAnimation(atom1, atom2, position, moleculeName));
        }
        else
        {
            Debug.Log($"Aucune réaction définie pour {element1} + {element2}");
            // Remet les atomes à leur place ou les détruit
            ResetAtoms(atom1, atom2);
        }
    }
    
    private IEnumerator PlayReactionAnimation(GameObject atom1, GameObject atom2, Vector3 contactPoint, string resultMolecule)
    {
        Debug.Log($"Début de l'animation de réaction pour {resultMolecule}");
        
        // === PHASE 1 : Rapprochement des atomes ===
        float elapsedTime = 0f;
        Vector3 atom1StartPos = atom1.transform.position;
        Vector3 atom2StartPos = atom2.transform.position;
        
        while (elapsedTime < animationDuration * 0.3f)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / (animationDuration * 0.3f);
            
            // Rapproche les atomes vers le point de contact
            atom1.transform.position = Vector3.Lerp(atom1StartPos, contactPoint, progress);
            atom2.transform.position = Vector3.Lerp(atom2StartPos, contactPoint, progress);
            
            yield return null;
        }
        
        // === PHASE 2 : Flash lumineux ===
        CreateReactionEffect(contactPoint);
        
        // Change la couleur des atomes temporairement
        Renderer renderer1 = atom1.GetComponent<Renderer>();
        Renderer renderer2 = atom2.GetComponent<Renderer>();
        Color original1 = renderer1 ? renderer1.material.color : Color.white;
        Color original2 = renderer2 ? renderer2.material.color : Color.white;
        
        if (renderer1) renderer1.material.color = reactionColor;
        if (renderer2) renderer2.material.color = reactionColor;
        
        yield return new WaitForSeconds(0.5f);
        
        // === PHASE 3 : Formation de la nouvelle molécule ===
        CreateResultMolecule(contactPoint, resultMolecule);
        
        // === PHASE 4 : Nettoyage ===
        yield return new WaitForSeconds(0.5f);
        
        // Détruit les atomes originaux
        Destroy(atom1);
        Destroy(atom2);
        
        // Reset le système de sélection
        if (ElementAssociationManager.Instance != null)
        {
            ElementAssociationManager.Instance.ResetAtomSelection();
        }
        
        Debug.Log("Animation de réaction terminée !");
    }
    
    private void CreateReactionEffect(Vector3 position)
    {
        // Crée un effet visuel simple (sphère qui grossit et disparaît)
        GameObject effect = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        effect.transform.position = position;
        effect.transform.localScale = Vector3.zero;
        
        Renderer effectRenderer = effect.GetComponent<Renderer>();
        if (effectRenderer != null)
        {
            effectRenderer.material.color = reactionColor;
        }
        
        StartCoroutine(AnimateEffect(effect));
    }
    
    private IEnumerator AnimateEffect(GameObject effect)
    {
        float duration = 1f;
        float elapsedTime = 0f;
        
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / duration;
            
            // Grossit puis rétrécit
            float scale = Mathf.Sin(progress * Mathf.PI) * 2f;
            effect.transform.localScale = Vector3.one * scale;
            
            // Devient transparent
            Renderer renderer = effect.GetComponent<Renderer>();
            if (renderer != null)
            {
                Color color = renderer.material.color;
                color.a = 1f - progress;
                renderer.material.color = color;
            }
            
            yield return null;
        }
        
        Destroy(effect);
    }
    
    private void CreateResultMolecule(Vector3 position, string moleculeName)
    {
        // Crée un objet texte pour afficher le résultat
        GameObject result = new GameObject($"Molecule_{moleculeName}");
        result.transform.position = position + Vector3.up * 2f;
        
        // Ajoute un TextMesh pour afficher le nom
        TextMesh textMesh = result.AddComponent<TextMesh>();
        textMesh.text = moleculeName;
        textMesh.fontSize = 20;
        textMesh.color = Color.green;
        textMesh.anchor = TextAnchor.MiddleCenter;
        
        // Optionnel : fait disparaître le texte après quelques secondes
        StartCoroutine(FadeOutText(result, 5f));
        
        Debug.Log($"Molécule créée : {moleculeName} à la position {position}");
    }
    
    private IEnumerator FadeOutText(GameObject textObject, float delay)
    {
        yield return new WaitForSeconds(delay);
        
        TextMesh textMesh = textObject.GetComponent<TextMesh>();
        float duration = 2f;
        float elapsedTime = 0f;
        Color originalColor = textMesh.color;
        
        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            float alpha = 1f - (elapsedTime / duration);
            textMesh.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
            yield return null;
        }
        
        Destroy(textObject);
    }
    
    private void ResetAtoms(GameObject atom1, GameObject atom2)
    {
        // Remet les couleurs originales et supprime les composants de déplacement
        DraggableAtom drag1 = atom1.GetComponent<DraggableAtom>();
        DraggableAtom drag2 = atom2.GetComponent<DraggableAtom>();
        
        if (drag1) Destroy(drag1);
        if (drag2) Destroy(drag2);
        
        Debug.Log("Atomes remis à l'état normal - pas de réaction possible");
    }
}