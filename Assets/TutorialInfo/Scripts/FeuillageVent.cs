using UnityEngine;

/// <summary>Couronne d'arbre de la cour : balancement lent et irrégulier, comme sous une petite brise.</summary>
public class FeuillageVent : MonoBehaviour
{
    [Tooltip("Inclinaison maximale, en degrés")] public float amplitude = 1.3f;
    [Tooltip("Rapidité de la brise")] public float vitesse = 0.35f;

    Quaternion depart;
    float graine;

    void Awake()
    {
        depart = transform.localRotation;
        graine = Random.value * 100f;
    }

    void Update()
    {
        float t = Time.time * vitesse;
        float x = Mathf.PerlinNoise(graine, t) * 2f - 1f;
        float z = Mathf.PerlinNoise(t, graine + 37f) * 2f - 1f;
        transform.localRotation = depart * Quaternion.Euler(x * amplitude, 0f, z * amplitude);
    }
}
