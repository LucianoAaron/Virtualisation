using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Garde le joueur au sol. Le déplacement au joystick n'appliquait pas de gravité et la capsule du joueur
/// (CharacterController) montait sur ce qu'elle touchait (pied de chaise, livre, atome, corbeille…) : on avait
/// l'impression de flotter au-dessus des objets, sans jamais redescendre.
///  - la gravité est activée et la capsule ne gravit plus ni marche ni pente ;
///  - les objets qu'on attrape (atomes, livres…) et la corbeille ne la bloquent plus : on passe à travers ;
///  - le labo est de plain-pied : la hauteur du joueur reste celle du départ, quoi qu'il arrive.
/// Créé automatiquement au chargement de la scène s'il y a un CharacterController.
/// </summary>
[DefaultExecutionOrder(900)]   // après le déplacement (Update) et avant les étiquettes
public class SolJoueur : MonoBehaviour
{
    public const float MarcheMax = 0.05f;   // m : un joint de carrelage, pas un pied de chaise
    public const float PenteMax = 20f;      // degrés

    CharacterController capsule;
    float hauteurSol;
    float prochainBalayage;

    public static SolJoueur Instance { get; private set; }
    /// <summary>Hauteur imposée au XR Origin (m).</summary>
    public float HauteurSol => hauteurSol;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        var cc = FindObjectOfType<CharacterController>();
        if (cc != null && cc.GetComponent<SolJoueur>() == null) cc.gameObject.AddComponent<SolJoueur>();
    }

    void Awake()
    {
        Instance = this;
        capsule = GetComponent<CharacterController>();
        hauteurSol = transform.position.y;
        capsule.stepOffset = Mathf.Min(capsule.stepOffset, MarcheMax);
        capsule.slopeLimit = Mathf.Min(capsule.slopeLimit, PenteMax);
        foreach (var d in FindObjectsOfType<ContinuousMoveProviderBase>(true))
            d.useGravity = true;
    }

    void Update()
    {
        // Les objets attrapables apparaissent au fil de l'activité : on les écarte de la capsule régulièrement
        if (Time.time < prochainBalayage) return;
        prochainBalayage = Time.time + 0.5f;
        IgnorerObjets();
    }

    /// <summary>La capsule du joueur traverse les objets qu'on peut attraper et la corbeille.</summary>
    public void IgnorerObjets()
    {
        if (capsule == null) return;
        foreach (var i in FindObjectsOfType<XRBaseInteractable>())
        {
            if (!(i is XRGrabInteractable) && i.GetComponentInParent<AtomeVR>() == null) continue;
            foreach (var c in i.GetComponentsInChildren<Collider>(true)) Ignorer(c);
        }
        var corbeille = GameObject.Find("Corbeille");
        if (corbeille != null)
            foreach (var c in corbeille.GetComponentsInChildren<Collider>(true)) Ignorer(c);
    }

    void Ignorer(Collider c)
    {
        if (c != null && c != capsule && !c.isTrigger) Physics.IgnoreCollision(capsule, c, true);
    }

    void LateUpdate()
    {
        // Plain-pied : si la capsule a quand même été soulevée (ou enfoncée), elle revient à la hauteur du sol
        if (capsule == null || Mathf.Abs(transform.position.y - hauteurSol) < 0.002f) return;
        bool actif = capsule.enabled;
        capsule.enabled = false;
        var p = transform.position;
        transform.position = new Vector3(p.x, hauteurSol, p.z);
        capsule.enabled = actif;
    }
}
