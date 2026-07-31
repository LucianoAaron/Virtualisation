using UnityEngine;

public class TorsoFollower : MonoBehaviour
{
    public Transform vrCamera;
    public float yOffset = -0.5f; // Ajuste pour placer le torse sous la tête

    void Update()
    {
        Vector3 newPos = vrCamera.position;
        newPos.y += yOffset;
        transform.position = newPos;

        // Le torse s'aligne avec la direction de la caméra (sans basculer en haut/bas)
        Vector3 lookDir = vrCamera.forward;
        lookDir.y = 0; 
        transform.forward = lookDir;
    }
}
