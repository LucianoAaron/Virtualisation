using UnityEngine;

public class HandFollower : MonoBehaviour
{
    public Transform vrHand;

    void Update()
    {
        transform.position = vrHand.position;
        transform.rotation = vrHand.rotation;
    }
}
