using UnityEngine;

public class InteractiveBond : MonoBehaviour
{
    public AtomClickable otherAtom; // L'autre atome avec lequel on doit se lier
    public float bondDistance = 0.5f; // La distance à laquelle la liaison se forme

    private bool isBonded = false;

    void Update()
    {
        if (isBonded) return; // Déjà lié, on ne fait rien.

        if (otherAtom == null)
        {
            Debug.LogWarning($"[InteractiveBond] sur {gameObject.name}: 'otherAtom' n'est pas défini. Le script ne peut pas fonctionner.");
            return;
        }

        // Calculer la distance
        float distance = Vector3.Distance(this.transform.position, otherAtom.transform.position);
        Debug.Log($"[InteractiveBond] sur {gameObject.name}: Distance avec {otherAtom.name} = {distance}m. (Objectif: < {bondDistance}m)");


        // Vérifier si on est assez proche pour se lier
        if (distance < bondDistance)
        {
            isBonded = true; // Empêcher de déclencher la liaison plusieurs fois
            Debug.Log($"[InteractiveBond] DISTANCE ATTEINTE! Liaison en cours...");

            // Le CovalentBondSystem va détecter la proximité et gérer la liaison.
            // On désactive ce script pour qu'il ne s'exécute plus.
            Destroy(this);
        }
    }
}
