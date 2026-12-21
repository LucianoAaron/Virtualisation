using UnityEngine;

public class AtomController : MonoBehaviour
{
    [Header("Propriétés atomiques")]
    public int valence = 1;           // Nombre d'électrons de valence pour déterminer l'ordre des liaisons
    public int liaisonsActives = 0;   // Nombre de liaisons actuellement formées
    public float prioriteLiaison = 1f; // Force de liaison/électronégativité, plus élevée = plus stable
    public bool estLie = false;       // Indique si l'atome est verrouillé par une liaison

    [Header("Références visuelles")]
    [SerializeField] private Transform noyau;
    [SerializeField] private Transform[] electrons;
    [SerializeField] private Color couleurNormale = Color.red;
    [SerializeField] private Color couleurAttraction = Color.blue;
    [SerializeField] private Color couleurLiaison = Color.green;

    private bool enModeAttraction = false;
    private bool enModeLiaison = false;
    private bool peutEtreDeplaceALaSouris = true;

    private Rigidbody rb;
    private bool estSelectionne = false;
    private Camera cameraJeu;
    private Vector3 offsetSouris;
    private Material[] materiauxOriginaux;
    private Renderer[] renderers;

    private Light lumiereNoyau;
    private RotationCouches[] couchesElectrons;
    private float[] vitessesRotationInitiales;

    /// <summary>Atomes présents : les systèmes de liaison les relisent à chaque image (FindObjectsOfType coûtait cher sur le Quest).</summary>
    public static readonly System.Collections.Generic.List<AtomController> Tous = new System.Collections.Generic.List<AtomController>();
    void Awake() => Tous.Add(this);
    void OnDestroy() => Tous.Remove(this);

    void Start()
    {
        InitialiserAtome();
    }

    void InitialiserAtome()
    {
        cameraJeu = Camera.main;
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.useGravity = false;
        rb.drag = 2f;
        rb.angularDrag = 5f;

        if (GetComponent<Collider>() == null)
        {
            SphereCollider col = gameObject.AddComponent<SphereCollider>();
            col.radius = 1.5f;
            col.isTrigger = false;
        }

        if (noyau == null)
        {
            noyau = transform.Find("Nucleus") ?? transform;
        }

        couchesElectrons = GetComponentsInChildren<RotationCouches>();
        vitessesRotationInitiales = new float[couchesElectrons.Length];
        for (int i = 0; i < couchesElectrons.Length; i++)
            vitessesRotationInitiales[i] = couchesElectrons[i].vitesseRotation;

        if (electrons == null || electrons.Length == 0)
        {
            electrons = new Transform[couchesElectrons.Length];
            for (int i = 0; i < couchesElectrons.Length; i++)
                electrons[i] = couchesElectrons[i].transform;
        }

        SauvegarderMateriauxOriginaux();

        if (noyau != null)
        {
            lumiereNoyau = noyau.GetComponent<Light>();
            if (lumiereNoyau == null)
            {
                lumiereNoyau = noyau.gameObject.AddComponent<Light>();
                lumiereNoyau.type = LightType.Point;
                lumiereNoyau.range = 0.35f;   // lueur autour de l'atome (à 3 m, elle teintait toute la salle)
                lumiereNoyau.intensity = 1f;
            }
            lumiereNoyau.cullingMask = DecorAllege.MasqueLueur;   // n'éclaire pas les murs (calcul inutile sur toute l'image)
        }

        AppliquerEtatVisuel();
    }

    void SauvegarderMateriauxOriginaux()
    {
        renderers = GetComponentsInChildren<Renderer>();
        materiauxOriginaux = new Material[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].material != null)
                materiauxOriginaux[i] = new Material(renderers[i].material);
        }
    }

    void Update()
    {
        if (peutEtreDeplaceALaSouris && !estLie)
            GererInteractionSouris();
    }

    void GererInteractionSouris()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = cameraJeu.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                    SelectionnerAtome();
            }
        }

        if (Input.GetMouseButtonUp(0) && estSelectionne)
            DeselectionnerAtome();

        if (estSelectionne && Input.GetMouseButton(0))
            DeplacerAvecSouris();
    }

    void SelectionnerAtome()
    {
        estSelectionne = true;
        Ray ray = cameraJeu.ScreenPointToRay(Input.mousePosition);
        Plane plan = new Plane(Vector3.up, transform.position);
        if (plan.Raycast(ray, out float distance))
        {
            Vector3 pointSouris = ray.GetPoint(distance);
            offsetSouris = transform.position - pointSouris;
        }
        AjouterEffetSelection();
    }

    void DeselectionnerAtome()
    {
        estSelectionne = false;
        RetirerEffetSelection();
    }

    void DeplacerAvecSouris()
    {
        Ray ray = cameraJeu.ScreenPointToRay(Input.mousePosition);
        Plane plan = new Plane(Vector3.up, transform.position);
        if (plan.Raycast(ray, out float distance))
        {
            Vector3 nouvellePos = ray.GetPoint(distance) + offsetSouris;
            if (rb != null)
                rb.MovePosition(Vector3.Lerp(transform.position, nouvellePos, Time.deltaTime * 8f));
            else
                transform.position = Vector3.Lerp(transform.position, nouvellePos, Time.deltaTime * 8f);
        }
    }

    void AjouterEffetSelection()
    {
        if (lumiereNoyau != null)
        {
            lumiereNoyau.color = Color.yellow;
            lumiereNoyau.intensity = 2f;
        }
    }

    void RetirerEffetSelection() => AppliquerEtatVisuel();

    public void ActiverModeAttraction(bool activer)
    {
        if (enModeAttraction == activer) return;
        enModeAttraction = activer;
        AppliquerEtatVisuel();
    }

    public void ActiverModeLiaison(bool activer)
    {
        if (enModeLiaison == activer) return;
        enModeLiaison = activer;
        AppliquerEtatVisuel();
    }

    // Priorité d'affichage : liaison > attraction > normal
    void AppliquerEtatVisuel()
    {
        // Pas encore initialisé (appelé avant Start) : l'état sera appliqué à l'initialisation
        if (renderers == null || couchesElectrons == null) return;

        if (enModeLiaison) AppliquerCouleurLiaison();
        else if (enModeAttraction) AppliquerCouleurAttraction();
        else AppliquerCouleurNormale();

        // Électrons plus rapides en attraction, plus lents une fois liés
        float facteurVitesse = enModeLiaison ? 0.6f : (enModeAttraction ? 1.2f : 1f);
        for (int i = 0; i < couchesElectrons.Length; i++)
        {
            if (couchesElectrons[i] != null)
                couchesElectrons[i].vitesseRotation = vitessesRotationInitiales[i] * facteurVitesse;
        }
    }

    void AppliquerCouleurNormale()
    {
        RestaurerMateriauxOriginaux();
        foreach (var couche in couchesElectrons)
            if (couche != null) couche.RetirerEmission();

        if (lumiereNoyau != null)
        {
            lumiereNoyau.color = couleurNormale;
            lumiereNoyau.intensity = 1f;
        }
    }

    void AppliquerCouleurAttraction() => AppliquerCouleur(couleurAttraction);
    void AppliquerCouleurLiaison() => AppliquerCouleur(couleurLiaison);

    // Ajoute une lueur colorée sans écraser la couleur propre à l'élément
    void AppliquerCouleur(Color c)
    {
        foreach (Renderer rend in renderers)
        {
            if (rend == null) continue;
            Material mat = rend.material;
            if (!mat.HasProperty("_EmissionColor")) continue;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", c * 0.5f);
        }

        foreach (var couche in couchesElectrons)
            if (couche != null) couche.ChangerCouleurEmission(c);

        if (lumiereNoyau != null && !estSelectionne)
        {
            lumiereNoyau.color = c;
            lumiereNoyau.intensity = 1.5f;
        }
    }

    void RestaurerMateriauxOriginaux()
    {
        if (renderers == null || materiauxOriginaux == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && materiauxOriginaux[i] != null)
                renderers[i].material.CopyPropertiesFromMaterial(materiauxOriginaux[i]);
        }
    }

    // 🔑 Méthodes utiles pour CovalentBondSystem
    public Vector3 GetNoyauPosition() => noyau != null ? noyau.position : transform.position;
    public Transform GetNoyauTransform() => noyau != null ? noyau : transform;
    public void BloquerPosition() => estLie = true;
    public void DebloquerPosition() => estLie = false;
    public void ActiverInteractionSouris(bool activer) => peutEtreDeplaceALaSouris = activer;
}
