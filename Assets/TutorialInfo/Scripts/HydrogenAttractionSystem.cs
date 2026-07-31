using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class HydrogenAttractionSystem : MonoBehaviour
{
    [Header("Configuration des Distances")]
    [SerializeField] private float distanceAttraction = 3f;    // Distance pour commencer l'attraction
    [SerializeField] private float distanceLiaison = 1f;       // Distance pour créer la liaison visuelle
    [SerializeField] private float forceAttraction = 5f;       // Force d'attraction entre noyaux
    [SerializeField] private float vitesseMax = 3f;            // Vitesse maximum d'approche

    [Header("Prefab et Matériaux")]
    [SerializeField] private GameObject prefabLiaison;         // Prefab cylindre pour liaison
    [SerializeField] private Material materiauLiaison;
    [SerializeField] private Color couleurLiaison = Color.white;
    [SerializeField] private float epaisseurLiaison = 0.15f;

    // ✅ Nouveaux réglages robustes (compatibles par défaut)
    private enum CylinderAxis { Y, Z, X }
    [Header("Options robustesse (laisser tel quel si tout va bien)")]
    [SerializeField] private CylinderAxis axeCylindre = CylinderAxis.Y; // Orientation locale du mesh du cylindre
    [SerializeField] private float offsetBordAtome = 0f;                // Décale chaque bout pour tangenter visuellement les noyaux (0 = pile centre à centre)
    [SerializeField] private bool figerAtomesApresLiaison = true;       // Figer complètement les atomes après liaison

    [Header("Gestion des Atomes")]
    [SerializeField] private GameObject prefabAtomeH;          // Prefab atome hydrogène
    [SerializeField] private Transform pointSpawn1;            // Position spawn atome 1
    [SerializeField] private Transform pointSpawn2;            // Position spawn atome 2

    // Listes des atomes dans la scène
    private List<HydrogenAtomController> atomesH = new List<HydrogenAtomController>();
    private List<LiaisonData> liaisons = new List<LiaisonData>();

    // Classe pour stocker les données de liaison
    [System.Serializable]
    public class LiaisonData
    {
        public HydrogenAtomController atome1;
        public HydrogenAtomController atome2;
        public GameObject liaisonVisuelle;
        public bool estFormee = false;
        public bool enAttraction = false;

        public LiaisonData(HydrogenAtomController a1, HydrogenAtomController a2)
        {
            atome1 = a1;
            atome2 = a2;
        }
    }

    void Start()
    {
        if (pointSpawn1 == null)
        {
            pointSpawn1 = new GameObject("SpawnPoint1").transform;
            pointSpawn1.position = new Vector3(-2, 0, 0);
        }

        if (pointSpawn2 == null)
        {
            pointSpawn2 = new GameObject("SpawnPoint2").transform;
            pointSpawn2.position = new Vector3(2, 0, 0);
        }
    }

    void Update()
    {
        TrouverAtomesScene();
        GererAttractionsEtLiaisons();
        GererInputs();
    }

    void GererInputs()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit))
            {
                HydrogenAtomController atome = hit.collider.GetComponent<HydrogenAtomController>();
                if (atome != null)
                {
                    StartCoroutine(DetecterDoubleClick(atome));
                    return;
                }

                // Clic dans le vide mais on a quand même frappé un collider "sol" : créer à cet endroit
                CreerAtomeAPosition(hit.point);
                return;
            }

            // Si rien n'est touché, on peut ignorer, ou instancier à un plan par défaut si tu en as un
            // CreerAtomeAPosition(Vector3.zero); // (optionnel)
        }
    }

    IEnumerator DetecterDoubleClick(HydrogenAtomController atomeClique)
    {
        float tempsAttente = 0.3f;
        bool doubleClicDetecte = false;
        float tempsDebut = Time.time;

        while (Time.time - tempsDebut < tempsAttente)
        {
            if (Input.GetMouseButtonDown(0))
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                RaycastHit hit;

                if (Physics.Raycast(ray, out hit))
                {
                    HydrogenAtomController atomeSecondClic = hit.collider.GetComponent<HydrogenAtomController>();
                    if (atomeSecondClic == atomeClique)
                    {
                        doubleClicDetecte = true;
                        break;
                    }
                }
            }
            yield return null;
        }

        if (doubleClicDetecte)
        {
            CreerPaireAtomes(atomeClique.transform.position);
            Debug.Log("Double-clic détecté - Création d'une paire d'atomes H");
        }
    }

    void CreerAtomeAPosition(Vector3 position)
    {
        if (prefabAtomeH != null)
        {
            GameObject nouvelAtome = Instantiate(prefabAtomeH, position, Quaternion.identity);
            HydrogenAtomController controller = nouvelAtome.GetComponent<HydrogenAtomController>();
            if (controller == null)
            {
                controller = nouvelAtome.AddComponent<HydrogenAtomController>();
            }

            atomesH.Add(controller);
            Debug.Log($"Nouvel atome H créé à {position}");
        }
    }

    void CreerPaireAtomes(Vector3 centrePosition)
    {
        Vector3 pos1 = centrePosition + Vector3.left * 2f;
        Vector3 pos2 = centrePosition + Vector3.right * 2f;

        CreerAtomeAPosition(pos1);
        CreerAtomeAPosition(pos2);
    }

    void TrouverAtomesScene()
    {
        HydrogenAtomController[] atomesTouves = FindObjectsOfType<HydrogenAtomController>();

        foreach (var atome in atomesTouves)
        {
            if (!atomesH.Contains(atome))
            {
                atomesH.Add(atome);
            }
        }

        atomesH.RemoveAll(atome => atome == null);
    }

    void GererAttractionsEtLiaisons()
    {
        for (int i = 0; i < atomesH.Count; i++)
        {
            for (int j = i + 1; j < atomesH.Count; j++)
            {
                HydrogenAtomController atome1 = atomesH[i];
                HydrogenAtomController atome2 = atomesH[j];

                if (atome1 == null || atome2 == null) continue;

                float distance = Vector3.Distance(atome1.GetNoyauPosition(), atome2.GetNoyauPosition());

                LiaisonData liaison = TrouverOuCreerLiaison(atome1, atome2);

                GererPaireAtomes(liaison, distance);
            }
        }
    }

    LiaisonData TrouverOuCreerLiaison(HydrogenAtomController a1, HydrogenAtomController a2)
    {
        foreach (var liaison in liaisons)
        {
            if ((liaison.atome1 == a1 && liaison.atome2 == a2) ||
                (liaison.atome1 == a2 && liaison.atome2 == a1))
            {
                return liaison;
            }
        }

        LiaisonData nouvelleLiaison = new LiaisonData(a1, a2);
        liaisons.Add(nouvelleLiaison);
        return nouvelleLiaison;
    }

    void GererPaireAtomes(LiaisonData liaison, float distance)
    {
        if (distance <= distanceAttraction && distance > distanceLiaison && !liaison.estFormee)
        {
            if (!liaison.enAttraction)
            {
                liaison.enAttraction = true;
                Debug.Log("Début d'attraction entre les noyaux");

                liaison.atome1.ActiverModeAttraction(true);
                liaison.atome2.ActiverModeAttraction(true);
            }

            AppliquerAttractionNoyaux(liaison, distance);
        }
        else if (distance <= distanceLiaison && !liaison.estFormee)
        {
            FormerLiaison(liaison);
        }
        else if (liaison.estFormee)
        {
            MaintienLiaison(liaison, distance);
        }
        else if (distance > distanceAttraction && liaison.enAttraction)
        {
            ArreterAttraction(liaison);
        }
    }

    void AppliquerAttractionNoyaux(LiaisonData liaison, float distance)
    {
        Transform noyau1 = liaison.atome1.GetNoyauTransform();
        Transform noyau2 = liaison.atome2.GetNoyauTransform();

        Vector3 direction1vers2 = (noyau2.position - noyau1.position).normalized;
        Vector3 direction2vers1 = -direction1vers2;

        float facteurForce = Mathf.Lerp(
            forceAttraction,
            forceAttraction * 2f,
            1f - ((distance - distanceLiaison) / Mathf.Max(0.0001f, (distanceAttraction - distanceLiaison)))
        );

        Rigidbody rb1 = liaison.atome1.GetComponent<Rigidbody>();
        Rigidbody rb2 = liaison.atome2.GetComponent<Rigidbody>();

        if (rb1 != null && !rb1.isKinematic)
        {
            rb1.velocity = Vector3.ClampMagnitude(rb1.velocity + direction1vers2 * facteurForce * Time.deltaTime, vitesseMax);
        }
        else if (rb1 == null)
        {
            liaison.atome1.transform.position += direction1vers2 * facteurForce * Time.deltaTime;
        }

        if (rb2 != null && !rb2.isKinematic)
        {
            rb2.velocity = Vector3.ClampMagnitude(rb2.velocity + direction2vers1 * facteurForce * Time.deltaTime, vitesseMax);
        }
        else if (rb2 == null)
        {
            liaison.atome2.transform.position += direction2vers1 * facteurForce * Time.deltaTime;
        }
    }

    void FormerLiaison(LiaisonData liaison)
    {
        liaison.estFormee = true;
        liaison.enAttraction = false;

        Debug.Log("Formation de liaison H-H");

        CreerLiaisonVisuelle(liaison);

        liaison.atome1.ActiverModeLiaison(true);
        liaison.atome2.ActiverModeLiaison(true);
        liaison.atome1.ActiverModeAttraction(false);
        liaison.atome2.ActiverModeAttraction(false);

        // 🔒 Figer *dur* les atomes une fois liés
        if (figerAtomesApresLiaison)
        {
            FigerAtome(liaison.atome1);
            FigerAtome(liaison.atome2);
        }
        else
        {
            // Au minimum, on calme les vitesses
            Rigidbody rb1 = liaison.atome1.GetComponent<Rigidbody>();
            Rigidbody rb2 = liaison.atome2.GetComponent<Rigidbody>();
            if (rb1 != null) rb1.velocity *= 0.1f;
            if (rb2 != null) rb2.velocity *= 0.1f;
        }
    }

    void CreerLiaisonVisuelle(LiaisonData liaison)
    {
        Vector3 pos1 = liaison.atome1.GetNoyauPosition();
        Vector3 pos2 = liaison.atome2.GetNoyauPosition();
        Vector3 centre = (pos1 + pos2) / 2f;

        if (prefabLiaison != null)
        {
            liaison.liaisonVisuelle = Instantiate(prefabLiaison, centre, Quaternion.identity);
        }
        else
        {
            liaison.liaisonVisuelle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liaison.liaisonVisuelle.transform.position = centre;
        }

        liaison.liaisonVisuelle.name = "Liaison_H_H";

        // ❌ Désactiver tous les colliders pour éviter toute répulsion
        Collider[] cols = liaison.liaisonVisuelle.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

        // Matériau
        Renderer renderer = liaison.liaisonVisuelle.GetComponent<Renderer>();
        if (renderer == null)
            renderer = liaison.liaisonVisuelle.GetComponentInChildren<Renderer>(true);

        if (renderer != null)
        {
            if (materiauLiaison != null)
            {
                renderer.material = materiauLiaison;
            }
            else
            {
                Material mat = new Material(Shader.Find("Standard"));
                mat.color = couleurLiaison;
                mat.SetFloat("_Metallic", 0.5f);
                mat.SetFloat("_Smoothness", 0.8f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", couleurLiaison * 0.3f);
                renderer.material = mat;
            }
        }

        MettreAJourLiaisonVisuelle(liaison);
    }

    void MaintienLiaison(LiaisonData liaison, float distance)
    {
        if (liaison.liaisonVisuelle != null)
        {
            MettreAJourLiaisonVisuelle(liaison);
        }

        // Exemple de rupture si trop éloignés (garde ta logique si besoin)
        if (distance > distanceAttraction * 1.5f)
        {
            RompreLiaison(liaison);
        }
    }

    // ✅ Version robuste : ancre chaque bout sur les atomes, gère l'axe du prefab
    void MettreAJourLiaisonVisuelle(LiaisonData liaison)
    {
        if (liaison.liaisonVisuelle == null) return;

        Vector3 pos1 = liaison.atome1.GetNoyauPosition();
        Vector3 pos2 = liaison.atome2.GetNoyauPosition();

        // Décalage optionnel pour "coller" visuellement aux noyaux (utile si tes atomes ont un rayon)
        Vector3 dir = (pos2 - pos1);
        float dist = dir.magnitude;
        if (dist < 1e-6f) return;
        Vector3 u = dir / dist;

        Vector3 p1 = pos1 + u * offsetBordAtome;
        Vector3 p2 = pos2 - u * offsetBordAtome;

        Vector3 centre = (p1 + p2) * 0.5f;
        float longueur = Vector3.Distance(p1, p2);

        Transform t = liaison.liaisonVisuelle.transform;
        t.position = centre;

        // Orientation selon l’axe réel du mesh
        switch (axeCylindre)
        {
            case CylinderAxis.Y:
                t.rotation = Quaternion.FromToRotation(Vector3.up, u);
                // Y = demi-hauteur
                t.localScale = new Vector3(epaisseurLiaison, longueur * 0.5f, epaisseurLiaison);
                break;

            case CylinderAxis.Z:
                t.rotation = Quaternion.LookRotation(u, Vector3.up);
                // Z = demi-longueur
                t.localScale = new Vector3(epaisseurLiaison, epaisseurLiaison, longueur * 0.5f);
                break;

            case CylinderAxis.X:
                t.rotation = Quaternion.FromToRotation(Vector3.right, u);
                // X = demi-longueur
                t.localScale = new Vector3(longueur * 0.5f, epaisseurLiaison, epaisseurLiaison);
                break;
        }
    }

    void ArreterAttraction(LiaisonData liaison)
    {
        liaison.enAttraction = false;

        liaison.atome1.ActiverModeAttraction(false);
        liaison.atome2.ActiverModeAttraction(false);

        Debug.Log("Arrêt de l'attraction");
    }

    void RompreLiaison(LiaisonData liaison)
    {
        Debug.Log("Rupture de liaison H-H");

        liaison.estFormee = false;
        liaison.enAttraction = false;

        if (liaison.liaisonVisuelle != null)
        {
            Destroy(liaison.liaisonVisuelle);
        }

        // ✅ Défiger les atomes après rupture (si on les avait figés)
        if (figerAtomesApresLiaison)
        {
            DefigerAtome(liaison.atome1);
            DefigerAtome(liaison.atome2);
        }

        liaison.atome1.ActiverModeLiaison(false);
        liaison.atome2.ActiverModeLiaison(false);

        liaisons.Remove(liaison);
    }

    // Utilitaires
    private void FigerAtome(HydrogenAtomController atome)
    {
        Rigidbody rb = atome.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeAll; // verrouillage dur
        }
    }

    private void DefigerAtome(HydrogenAtomController atome)
    {
        Rigidbody rb = atome.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.None;
            // On ne force pas useGravity ici pour respecter ta config de scène
        }
    }

    // Méthodes publiques
    public void CreerNouveauAtome(Vector3 position)
    {
        CreerAtomeAPosition(position);
    }

    public void CreerPaireAtomes()
    {
        CreerPaireAtomes(Vector3.zero);
    }

    public int NombreAtomes()
    {
        return atomesH.Count;
    }

    public int NombreLiaisons()
    {
        return liaisons.Count;
    }
}
