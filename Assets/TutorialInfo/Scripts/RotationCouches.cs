using UnityEngine;

public class RotationCouches : MonoBehaviour
{
    public Transform noyau;  // Assigne le Noyau dans l'inspecteur
    public float vitesseRotation = 50f;

    // Applique une couleur d'émission aux électrons de cette couche (Built-in et URP utilisent _EmissionColor)
    internal void ChangerCouleurEmission(Color couleur)
    {
        foreach (Renderer rend in GetComponentsInChildren<Renderer>())
        {
            Material mat = rend.material;
            if (mat == null || !mat.HasProperty("_EmissionColor")) continue;

            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", couleur * 0.5f);
        }
    }

    // Retire l'émission ajoutée par ChangerCouleurEmission
    internal void RetirerEmission()
    {
        foreach (Renderer rend in GetComponentsInChildren<Renderer>())
        {
            Material mat = rend.material;
            if (mat == null || !mat.HasProperty("_EmissionColor")) continue;

            mat.SetColor("_EmissionColor", Color.black);
            mat.DisableKeyword("_EMISSION");
        }
    }

    void Update()
    {
        if (noyau == null) return;

        // Faire tourner cette couche autour du noyau
        transform.RotateAround(noyau.position, Vector3.up, vitesseRotation * Time.deltaTime);
    }
}
