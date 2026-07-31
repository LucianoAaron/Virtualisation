using System;
using UnityEngine;

public class RotationCouches : MonoBehaviour
{
    public Transform noyau;  // Assigne le Noyau dans l'inspecteur
    public float vitesseRotation = 50f;

    internal void ChangerCouleurEmission(Color couleur)
    {
        throw new NotImplementedException();
    }

    void Update()
    {
        if (noyau == null) return;

        // Faire tourner cette couche autour du noyau
        transform.RotateAround(noyau.position, Vector3.up, vitesseRotation * Time.deltaTime);
    }
}
