using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ElementHighlighter : MonoBehaviour
{
    public static ElementHighlighter Instance;
    
    [Header("Configuration du clignotement")]
    public Color highlightColor = Color.green;
    public float blinkSpeed = 1f; // Vitesse de clignotement
    
    private Dictionary<AtomClickable, Coroutine> blinkingElements = new Dictionary<AtomClickable, Coroutine>();
    private Dictionary<AtomClickable, Color> originalColors = new Dictionary<AtomClickable, Color>();
    private Dictionary<AtomClickable, Color> couleurs = new Dictionary<AtomClickable, Color>();

    /// <summary>Fait clignoter la case dans une couleur choisie (vert : covalente, orange : ionique…).</summary>
    public void StartBlinking(AtomClickable element, Color couleur)
    {
        StartBlinking(element);
        if (blinkingElements.ContainsKey(element)) couleurs[element] = couleur;
    }

    /// <summary>Couleur de clignotement de la case (null si elle ne clignote pas).</summary>
    public Color? CouleurDe(AtomClickable element) =>
        !blinkingElements.ContainsKey(element) ? (Color?)null : couleurs.TryGetValue(element, out var c) ? c : highlightColor;

    void Awake()
    {
        Instance = this;
    }

    public void StartBlinking(AtomClickable element)
    {
        
        // Si l'élément clignote déjà, on arrête d'abord
        if (blinkingElements.ContainsKey(element))
        {
            StopBlinking(element);
        }
        
        // Sauvegarde la couleur originale
        if (element.elementRenderer != null)
        {
            originalColors[element] = element.elementRenderer.material.color;
        }
        else
        {
            Debug.LogError($"Pas de renderer pour {element.elementName}!");
            return;
        }
        
        // Démarre la coroutine de clignotement
        Coroutine blinkRoutine = StartCoroutine(BlinkElement(element));
        blinkingElements[element] = blinkRoutine;
    }
    
    public void StopBlinking(AtomClickable element)
    {
        if (blinkingElements.ContainsKey(element))
        {
            // Arrête la coroutine
            StopCoroutine(blinkingElements[element]);
            blinkingElements.Remove(element);
            couleurs.Remove(element);
            
            // Remet la couleur originale
            if (originalColors.ContainsKey(element) && element.elementRenderer != null)
            {
                element.elementRenderer.material.color = originalColors[element];
                originalColors.Remove(element);
            }
        }
    }

    // ✅ Nouvelle méthode pour arrêter plusieurs éléments
    public void StopAllBlinking(List<AtomClickable> elementsToStop)
    {
        foreach (AtomClickable element in elementsToStop)
        {
            StopBlinking(element);
        }
    }

    public bool IsBlinking(AtomClickable element)
    {
        return blinkingElements.ContainsKey(element);
    }
    
    private IEnumerator BlinkElement(AtomClickable element)
    {
        if (element.elementRenderer == null) yield break;
        
        Color originalColor = originalColors[element];
        
        while (true)
        {
            // Change vers la couleur de surbrillance
            element.elementRenderer.material.color = couleurs.TryGetValue(element, out var c) ? c : highlightColor;
            yield return new WaitForSeconds(0.5f / blinkSpeed);
            
            // Retourne à la couleur originale
            element.elementRenderer.material.color = originalColor;
            yield return new WaitForSeconds(0.5f / blinkSpeed);
        }
    }
}
