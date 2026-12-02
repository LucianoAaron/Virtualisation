using UnityEngine;

public class HydrogenAtomController : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private Transform noyau;
    [SerializeField] private Transform[] electrons;
    
    [Header("États Visuels")]
    [SerializeField] private Color couleurNormale = Color.red;
    [SerializeField] private Color couleurAttraction = Color.blue;
    [SerializeField] private Color couleurLiaison = Color.green;
    
    // États internes
    private bool enModeAttraction = false;
    private bool enModeLiaison = false;
    private bool peutEtreDeplaceALaSouris = true;
    
    // Composants
    private Rigidbody rb;
    private bool estSelectionne = false;
    private Camera cameraJeu;
    private Vector3 offsetSouris;
    private Material[] materiauxOriginaux;
    
    // Effets visuels
    private Light lumiereNoyau;
    private RotationCouches[] couchesElectrons;
    
    void Start()
    {
        InitialiserAtome();
    }
    
    void InitialiserAtome()
    {
        cameraJeu = Camera.main;
        
        // Configurer le Rigidbody
        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.useGravity = false;
        rb.drag = 2f;
        rb.angularDrag = 5f;
        
        // Ajouter un collider pour l'interaction
        if (GetComponent<Collider>() == null)
        {
            SphereCollider col = gameObject.AddComponent<SphereCollider>();
            col.radius = 1.5f;
            col.isTrigger = false; // Solide pour les clics
        }
        
        // Trouver automatiquement le noyau et les électrons
        if (noyau == null)
        {
            noyau = transform.Find("Nucleus");
            if (noyau == null)
            {
                // Chercher dans les enfants
                Transform[] enfants = GetComponentsInChildren<Transform>();
                foreach (var enfant in enfants)
                {
                    if (enfant.name.ToLower().Contains("nucleus") || enfant.name.ToLower().Contains("noyau"))
                    {
                        noyau = enfant;
                        break;
                    }
                }
            }
        }
        
        // Trouver les couches d'électrons
        couchesElectrons = GetComponentsInChildren<RotationCouches>();
        if (electrons == null || electrons.Length == 0)
        {
            electrons = new Transform[couchesElectrons.Length];
            for (int i = 0; i < couchesElectrons.Length; i++)
            {
                electrons[i] = couchesElectrons[i].transform;
            }
        }
        
        // Sauvegarder les matériaux d'origine
        SauvegarderMateriauxOriginaux();
        
        // Configurer la lumière du noyau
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
            {
                materiauxOriginaux[i] = new Material(renderers[i].material);
            }
        }
    }
    
    void Update()
    {
        if (peutEtreDeplaceALaSouris)
        {
            GererInteractionSouris();
        }
    }
    
    void GererInteractionSouris()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = cameraJeu.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;
            
            if (Physics.Raycast(ray, out hit))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    SelectionnerAtome();
                }
            }
        }
        
        if (Input.GetMouseButtonUp(0) && estSelectionne)
        {
            DeselectionnerAtome();
        }
        
        if (estSelectionne && Input.GetMouseButton(0))
        {
            DeplacerAvecSouris();
        }
    }
    
    void SelectionnerAtome()
    {
        estSelectionne = true;
        
        Ray ray = cameraJeu.ScreenPointToRay(Input.mousePosition);
        Plane planDeplacement = new Plane(Vector3.up, transform.position);
        
        if (planDeplacement.Raycast(ray, out float distance))
        {
            Vector3 pointSouris = ray.GetPoint(distance);
            offsetSouris = transform.position - pointSouris;
        }
        
        AjouterEffetSelection();
        Debug.Log($"Atome {name} sélectionné");
    }
    
    void DeselectionnerAtome()
    {
        estSelectionne = false;
        RetirerEffetSelection();
    }
    
    void DeplacerAvecSouris()
    {
        Ray ray = cameraJeu.ScreenPointToRay(Input.mousePosition);
        Plane planDeplacement = new Plane(Vector3.up, transform.position);
        
        if (planDeplacement.Raycast(ray, out float distance))
        {
            Vector3 nouvellePosition = ray.GetPoint(distance) + offsetSouris;
            
            if (rb != null)
            {
                rb.MovePosition(Vector3.Lerp(transform.position, nouvellePosition, Time.deltaTime * 8f));
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, nouvellePosition, Time.deltaTime * 8f);
            }
        }
    }
    
    void AjouterEffetSelection()
    {
        if (lumiereNoyau != null)
        {
            lumiereNoyau.color = Color.yellow;
            lumiereNoyau.intensity = 2f;
        }
        
        // Ajouter émission jaune
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (var renderer in renderers)
        {
            if (renderer.material != null)
            {
                renderer.material.EnableKeyword("_EMISSION");
                renderer.material.SetColor("_EmissionColor", Color.yellow * 0.3f);
            }
        }
    }
    
    void RetirerEffetSelection()
    {
        // Restaurer les couleurs selon l'état actuel
        if (enModeLiaison)
        {
            AppliquerCouleurLiaison();
        }
        else if (enModeAttraction)
        {
            AppliquerCouleurAttraction();
        }
        else
        {
            AppliquerCouleurNormale();
        }
    }
    
    public void ActiverModeAttraction(bool activer)
    {
        enModeAttraction = activer;
        
        if (activer)
        {
            AppliquerCouleurAttraction();
            
            // Accélérer légèrement la rotation des électrons
            foreach (var couche in couchesElectrons)
            {
                couche.vitesseRotation *= 1.2f;
            }
            
            Debug.Log($"Atome {name} en mode attraction");
        }
        else if (!enModeLiaison)
        {
            AppliquerCouleurNormale();
            
            // Restaurer la vitesse normale
            foreach (var couche in couchesElectrons)
            {
                couche.vitesseRotation /= 1.2f;
            }
        }
    }
    
    public void ActiverModeLiaison(bool activer)
    {
        enModeLiaison = activer;
        
        if (activer)
        {
            AppliquerCouleurLiaison();
            
            // Ralentir la rotation des électrons
            foreach (var couche in couchesElectrons)
            {
                couche.vitesseRotation *= 0.6f;
            }
            
            Debug.Log($"Atome {name} en mode liaison");
        }
        else
        {
            AppliquerCouleurNormale();
            
            // Restaurer la vitesse normale
            foreach (var couche in couchesElectrons)
            {
                couche.vitesseRotation /= 0.6f;
            }
        }
    }
    
    void AppliquerCouleurNormale()
    {
        AppliquerCouleur(couleurNormale);
    }
    
    void AppliquerCouleurAttraction()
    {
        AppliquerCouleur(couleurAttraction);
    }
    
    void AppliquerCouleurLiaison()
    {
        AppliquerCouleur(couleurLiaison);
    }
    
    void AppliquerCouleur(Color couleur)
    {
        // Appliquer au noyau
        if (noyau != null)
        {
            Renderer noyauRenderer = noyau.GetComponent<Renderer>();
            if (noyauRenderer != null && noyauRenderer.material != null)
            {
                noyauRenderer.material.color = couleur;
            }
            
            if (lumiereNoyau != null && !estSelectionne)
            {
                lumiereNoyau.color = couleur;
                lumiereNoyau.intensity = 1f;
            }
        }
        
        // Appliquer aux électrons
        foreach (var couche in couchesElectrons)
        {
            couche.ChangerCouleurEmission(couleur);
        }
    }
    
    // Méthodes publiques pour le système de liaison
    public Vector3 GetNoyauPosition()
    {
        return noyau != null ? noyau.position : transform.position;
    }
    
    public Transform GetNoyauTransform()
    {
        return noyau != null ? noyau : transform;
    }
    
    public bool EstEnModeAttraction()
    {
        return enModeAttraction;
    }
    
    public bool EstEnModeLiaison()
    {
        return enModeLiaison;
    }
    
    public void ActiverInteractionSouris(bool activer)
    {
        peutEtreDeplaceALaSouris = activer;
    }
}
