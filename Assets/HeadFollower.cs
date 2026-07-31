using UnityEngine;

public class HeadFollower : MonoBehaviour
{
    public Transform vrCamera;

    void Update()
    {
        // La tête du modèle suit la caméra VR
        transform.position = vrCamera.position;
        transform.rotation = vrCamera.rotation;
    }
}
