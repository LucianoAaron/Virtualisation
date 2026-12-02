using UnityEngine;

/// <summary>
/// Garde l'étiquette de nom d'un atome (mesh "Nom_Atome_…" des prefabs) lisible : elle se tourne vers le joueur
/// autour de l'axe vertical. Sans cela, le texte n'était lisible que vu de derrière l'atome (il apparaissait
/// en miroir face au joueur) et tournait avec les couches électroniques.
/// Ajouté par AtomeVR sur un pivot placé au centre du texte.
/// </summary>
public class EtiquetteFaceJoueur : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 versJoueur = cam.transform.position - transform.position;
        versJoueur.y = 0f;
        // Le texte des prefabs se lit depuis son axe +Z : on oriente cet axe vers le joueur
        if (versJoueur.sqrMagnitude > 1e-6f)
            transform.rotation = Quaternion.LookRotation(versJoueur, Vector3.up);
    }
}
