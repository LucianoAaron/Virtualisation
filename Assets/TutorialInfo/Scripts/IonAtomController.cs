using System.Linq;
using UnityEngine;
using System.Collections;

public class IonAtomController : MonoBehaviour
{
    [Header("Propriétés atomiques de base")]
    public string elementName = "Sodium";
    public string elementSymbol = "Na";
    public float electronegativity = 0.9f;      // Échelle de Pauling
    public int electronsValence = 1;            // Électrons de valence
    
    [Header("Propriétés ioniques")]
    public int chargeFormelle = 0;              // Charge actuelle de l'ion
    public int[] chargesStables = {1};          // Charges stables possibles
    public bool estIon = false;                 // État ionique actuel
    public float rayonAtomique = 1.86f;         // Rayon atomique de base
    public float rayonIonique = 1.02f;          // Rayon quand ionisé
    
    [Header("Couleurs et effets visuels")]
    [SerializeField] private Color couleurNeutre = Color.white;
    [SerializeField] private Color couleurCation = Color.red;
    [SerializeField] private Color couleurAnion = Color.blue;
    [SerializeField] private Color couleurAttraction = Color.yellow;
    
    [Header("Références visuelles")]
    [SerializeField] private Transform noyau;
    [SerializeField] private Transform[] couchesElectrons;
    [SerializeField] private ParticleSystem effetCharge;
    [SerializeField] private Light lumiereAtome;
    
    // État visuel et interaction
    private bool enModeAttraction = false;
    private bool peutEtreDeplaceALaSouris = true;
    private bool estSelectionne = false;
    private bool estLiePar = false;
    
    // Composants Unity
    private Rigidbody rb;
    private Camera cameraJeu;
    private Vector3 offsetSouris;
    private Material[] materiauxOriginaux;
    private Renderer[] renderers;
    private Coroutine animationEnCours;
    private Vector3 echelleInitiale;            // Échelle du prefab à l'état neutre

    /// <summary>Atomes présents : les systèmes de liaison les relisent à chaque image (FindObjectsOfType coûtait cher sur le Quest).</summary>
    public static readonly System.Collections.Generic.List<IonAtomController> Tous = new System.Collections.Generic.List<IonAtomController>();
    void Awake() => Tous.Add(this);
    void OnDestroy() => Tous.Remove(this);

    void Start()
    {
        InitialiserAtome();
    }

    void InitialiserAtome()
    {
        cameraJeu = Camera.main;
        echelleInitiale = transform.localScale;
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
            col.radius = rayonAtomique;
            col.isTrigger = false;
        }

        // Références aux composants visuels
        if (noyau == null)
            noyau = transform.Find("Nucleus") ?? transform;
        
        if (couchesElectrons == null || couchesElectrons.Length == 0)
        {
            RotationCouches[] rotationCouches = GetComponentsInChildren<RotationCouches>();
            couchesElectrons = new Transform[rotationCouches.Length];
            for (int i = 0; i < rotationCouches.Length; i++)
                couchesElectrons[i] = rotationCouches[i].transform;
        }

        // Configuration de la lumière
        if (lumiereAtome == null && noyau != null)
        {
            lumiereAtome = noyau.GetComponent<Light>();
            if (lumiereAtome == null)
            {
                lumiereAtome = noyau.gameObject.AddComponent<Light>();
                lumiereAtome.type = LightType.Point;
                lumiereAtome.range = 0.35f;   // lueur autour de l'atome (à 4 m, elle teintait toute la salle)
                lumiereAtome.intensity = 0.5f;
            }
            lumiereAtome.cullingMask = DecorAllege.MasqueLueur;   // n'éclaire pas les murs (calcul inutile sur toute l'image)
        }

        // Sauvegarder matériaux originaux
        SauvegarderMateriauxOriginaux();
        AppliquerCouleur(couleurNeutre);
        
        // Plus d'effet de particules créé ici : sans matériau, ses particules d'1 m s'affichaient en rose/violet
        // et filaient à plus de 200 m à travers les murs (le « rayon laser » vu dans le casque).
        // La couleur et la lueur de l'ion montrent déjà sa charge.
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
        if (peutEtreDeplaceALaSouris && !estLiePar)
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
        if (lumiereAtome != null)
            lumiereAtome.intensity = 1.5f;
        transform.localScale *= 1.1f;
    }

    void RetirerEffetSelection()
    {
        if (lumiereAtome != null)
            lumiereAtome.intensity = estIon ? 1.0f : 0.5f;
        transform.localScale /= 1.1f;
    }

    // ============ MÉTHODES POUR LIAISONS IONIQUES ============

    public void ActiverModeAttraction(bool activer)
    {
        enModeAttraction = activer;
        if (activer)
            AppliquerCouleur(couleurAttraction);
        else if (estIon)
            AppliquerCouleur(chargeFormelle > 0 ? couleurCation : couleurAnion);
        else
            AppliquerCouleur(couleurNeutre);
    }

    public void TransformerEnIon(int nouvelleCharge)
    {
        // Appel possible avant Start() (atome tout juste instancié)
        if (echelleInitiale == Vector3.zero)
            echelleInitiale = transform.localScale;

        if (animationEnCours != null)
            StopCoroutine(animationEnCours);
            
        animationEnCours = StartCoroutine(AnimerTransformationIonique(nouvelleCharge));
    }

    IEnumerator AnimerTransformationIonique(int nouvelleCharge)
    {
        int ancienneCharge = chargeFormelle;
        chargeFormelle = nouvelleCharge;
        estIon = (chargeFormelle != 0);
        
        // Animation de changement de taille (relative à l'échelle du prefab)
        // Le rayon ionique réel est utilisé : cation plus petit, anion plus gros que l'atome neutre
        Vector3 tailleInitiale = transform.localScale;
        float ratio = estIon ? rayonIonique / rayonAtomique : 1f;
        Vector3 nouvelleTaille = echelleInitiale * ratio;
        
        // Animation de couleur et taille
        Color couleurInitiale = GetCouleurActuelle();
        Color nouvelleCouleur = estIon ? 
            (chargeFormelle > 0 ? couleurCation : couleurAnion) : 
            couleurNeutre;
        
        float dureeAnimation = 1.5f;
        float tempsEcoule = 0f;
        
        while (tempsEcoule < dureeAnimation)
        {
            float progression = tempsEcoule / dureeAnimation;
            
            // Courbe d'animation non-linéaire
            float courbe = Mathf.SmoothStep(0f, 1f, progression);
            
            // Interpoler la taille
            transform.localScale = Vector3.Lerp(tailleInitiale, nouvelleTaille, courbe);
            
            // Interpoler la couleur
            Color couleurActuelle = Color.Lerp(couleurInitiale, nouvelleCouleur, courbe);
            AppliquerCouleur(couleurActuelle);
            
            // Effet de lueur pendant la transformation
            if (lumiereAtome != null)
            {
                float intensiteLueur = Mathf.Sin(progression * Mathf.PI) * 2f + 0.5f;
                lumiereAtome.intensity = intensiteLueur;
            }
            
            tempsEcoule += Time.deltaTime;
            yield return null;
        }
        
        // Finaliser
        transform.localScale = nouvelleTaille;
        AppliquerCouleur(nouvelleCouleur);
        
        if (lumiereAtome != null)
            lumiereAtome.intensity = estIon ? 1.0f : 0.5f;
        
        // Activer l'effet de particules pour les ions
        ActiverEffetCharge(estIon);
        
        // Le collider suit déjà la nouvelle taille via localScale (ratio rayonIonique / rayonAtomique).
        // L'ancien code lui donnait en plus le rayon ionique brut (1,02 pour Na⁺, 1,81 pour Cl⁻),
        // soit un collider d'environ 1 à 2 m autour d'un atome de 27 cm.
    }

    void ConfigurerEffetParticules()
    {
        if (effetCharge == null) return;
        
        var main = effetCharge.main;
        main.loop = true;
        main.startLifetime = 2f;
        main.startSpeed = 0.5f;
        main.maxParticles = 20;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        
        var emission = effetCharge.emission;
        emission.enabled = false;
        emission.rateOverTime = 10;
        
        var shape = effetCharge.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.5f;
        
        var velocityOverLifetime = effetCharge.velocityOverLifetime;
        velocityOverLifetime.enabled = true;
        velocityOverLifetime.radial = 1f;
    }

    void ActiverEffetCharge(bool activer)
    {
        if (effetCharge == null) return;
        
        var emission = effetCharge.emission;
        emission.enabled = activer && estIon;
        
        if (activer && estIon)
        {
            var main = effetCharge.main;
            Color couleurParticules = chargeFormelle > 0 ? 
                new Color(1f, 0.3f, 0.3f, 0.7f) : // Rouge pour cation
                new Color(0.3f, 0.3f, 1f, 0.7f);   // Bleu pour anion
            main.startColor = couleurParticules;
        }
    }

    void AppliquerCouleur(Color couleur)
    {
        if (renderers == null) return;
        
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].material != null)
            {
                renderers[i].material.color = couleur;
                
                // Effet émissif pour les ions
                if (estIon)
                {
                    renderers[i].material.EnableKeyword("_EMISSION");
                    renderers[i].material.SetColor("_EmissionColor", couleur * 0.3f);
                }
                else
                {
                    renderers[i].material.DisableKeyword("_EMISSION");
                }
            }
        }
        
        // Couleur de la lumière
        if (lumiereAtome != null)
            lumiereAtome.color = couleur;
    }

    Color GetCouleurActuelle()
    {
        if (renderers != null && renderers.Length > 0 && renderers[0] != null)
            return renderers[0].material.color;
        return couleurNeutre;
    }

    // ============ API PUBLIQUE ============

    public Vector3 GetNoyauPosition() => noyau != null ? noyau.position : transform.position;
    public Transform GetNoyauTransform() => noyau != null ? noyau : transform;
    
    public void BloquerPosition() 
    { 
        estLiePar = true;
        peutEtreDeplaceALaSouris = false;
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.constraints = RigidbodyConstraints.FreezeAll;
        }
    }
    
    public void DebloquerPosition() 
    { 
        estLiePar = false;
        peutEtreDeplaceALaSouris = true;
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.None;
        }
    }
    
    public void ActiverInteractionSouris(bool activer) => peutEtreDeplaceALaSouris = activer;
    
    // Charges extrêmes que l'élément peut atteindre (ex. fer : +3 ; oxygène : -2)
    public int ChargeMax => chargesStables != null && chargesStables.Any(c => c > 0) ? chargesStables.Max() : 0;
    public int ChargeMin => chargesStables != null && chargesStables.Any(c => c < 0) ? chargesStables.Min() : 0;
    /// <summary>Peut encore céder un électron (métal pas encore à sa charge maximale).</summary>
    public bool PeutDonner => chargeFormelle >= 0 && chargeFormelle < ChargeMax;
    /// <summary>Peut encore recevoir un électron (non-métal pas encore à sa charge minimale).</summary>
    public bool PeutRecevoir => chargeFormelle <= 0 && chargeFormelle > ChargeMin;

    /// <summary>Écart d'électronégativité minimal pour qu'un électron passe d'un atome à l'autre dans le jeu.</summary>
    public const float EcartMinimal = 0.5f;

    /// <summary>
    /// Règle du programme : un métal (qui cède des électrons) avec un non-métal (qui en reçoit).
    /// Les électrons passent un par un : un Mg peut en céder un à chacun de deux Cl (MgCl₂).
    /// (Avant : il fallait Δχ ≥ 1,7, si bien que FeCl₂, CuCl₂, ZnCl₂, AlCl₃ ou AgCl ne se formaient jamais,
    ///  et un ion ne pouvait plus faire d'autre liaison.)
    /// </summary>
    public bool PeutFormerLiaisonIonique(IonAtomController autre)
    {
        if (autre == null || autre == this) return false;
        var donneur = electronegativity <= autre.electronegativity ? this : autre;
        var accepteur = donneur == this ? autre : this;
        return donneur.PeutDonner && accepteur.PeutRecevoir &&
               accepteur.electronegativity - donneur.electronegativity >= EcartMinimal;
    }
    
    public int GetChargePreferee(IonAtomController autre)
    {
        // Retourner la charge stable qui maximise la stabilité
        if (electronegativity < autre.electronegativity)
        {
            // Cet atome donne des électrons (devient cation)
            foreach (int charge in chargesStables)
                if (charge > 0) return charge;
        }
        else
        {
            // Cet atome reçoit des électrons (devient anion)
            foreach (int charge in chargesStables)
                if (charge < 0) return charge;
        }
        return 0;
    }
    
    public float GetRayonEffectif() => estIon ? rayonIonique : rayonAtomique;
    
    public void RestaurerEtatNeutre()
    {
        if (animationEnCours != null)
            StopCoroutine(animationEnCours);
        TransformerEnIon(0);
    }
}
