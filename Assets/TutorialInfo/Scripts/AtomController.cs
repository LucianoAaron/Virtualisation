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

    private Light lumiereNoyau;
    private RotationCouches[] couchesElectrons;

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
                lumiereNoyau.range = 3f;
                lumiereNoyau.intensity = 1f;
            }
        }

        AppliquerCouleurNormale();
    }

    void SauvegarderMateriauxOriginaux()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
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

    void AjouterEffetSelection() { /* inchangé */ }
    void RetirerEffetSelection() { /* inchangé */ }
    public void ActiverModeAttraction(bool activer) { /* inchangé */ }
    public void ActiverModeLiaison(bool activer) { /* inchangé */ }
    void AppliquerCouleurNormale() => AppliquerCouleur(couleurNormale);
    void AppliquerCouleurAttraction() => AppliquerCouleur(couleurAttraction);
    void AppliquerCouleurLiaison() => AppliquerCouleur(couleurLiaison);
    void AppliquerCouleur(Color c) { /* inchangé */ }

    // 🔑 Méthodes utiles pour CovalentBondSystem
    public Vector3 GetNoyauPosition() => noyau != null ? noyau.position : transform.position;
    public Transform GetNoyauTransform() => noyau != null ? noyau : transform;
    public void BloquerPosition() => estLie = true;
    public void DebloquerPosition() => estLie = false;
    public void ActiverInteractionSouris(bool activer) => peutEtreDeplaceALaSouris = activer;
}
