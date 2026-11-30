using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;

public class IonBondSystem : MonoBehaviour
{
    [Header("Configuration des distances")]
    [SerializeField] private float distanceAttraction = 4f;
    [SerializeField] private float distanceTransfertElectron = 2.5f;
    [SerializeField] private float distanceReseauCristallin = 3.5f;
    [SerializeField] private float forceElectrostatique = 8f;
    [SerializeField] private float vitesseMax = 2.5f;
    
    [Header("Animation du transfert d'électrons")]
    [SerializeField] private GameObject prefabElectron;
    [SerializeField] private float dureeTransfertElectron = 2.0f;
    [SerializeField] private AnimationCurve courbeTransfertElectron = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private float hauteurTrajectoireElectron = 2f;
    
    [Header("Liaisons électrostatiques")]
    [SerializeField] private Material materiauLiaisonIonique;
    [SerializeField] private Color couleurLiaisonIonique = Color.yellow;
    [SerializeField] private float epaisseurLiaisonIonique = 0.08f;
    [SerializeField] private float intensitePulsation = 0.5f;
    
    [Header("Formation de cristaux")]
    [SerializeField] private bool activerFormationCristaux = true;
    [SerializeField] private int nombreMinIonsPourCristal = 4;
    [SerializeField] private float vitesseFormationCristal = 2f;
    [SerializeField] private float espacementReseauCristallin = 2.5f;
    
    [Header("Gestion des atomes")]
    [SerializeField] private GameObject prefabAtomeIonique;
    [SerializeField] private Transform pointSpawn1;
    [SerializeField] private Transform pointSpawn2;
    
    [Header("Interface utilisateur")]
    [SerializeField] private float tailleNomMolecule = 6f;
    [SerializeField] private float decalageVerticalNom = 1f;
    [SerializeField] private string nomObjetLabelAtome = "NameText";

    // Listes de gestion
    private List<IonAtomController> atomes = new List<IonAtomController>();
    private List<LiaisonIonique> liaisonsIoniques = new List<LiaisonIonique>();
    private List<CristalIonique> cristaux = new List<CristalIonique>();
    
    // Système de transfert d'électrons
    private Queue<TransfertElectron> transfertsEnAttente = new Queue<TransfertElectron>();
    private List<TransfertElectron> transfertsEnCours = new List<TransfertElectron>();

    [System.Serializable]
    public class LiaisonIonique
    {
        public IonAtomController cation;           // Ion positif
        public IonAtomController anion;            // Ion négatif
        public GameObject liaisonVisuelle;        // LineRenderer en pointillés
        public float forceElectrostatique;        // Force de la liaison
        public bool estActive = false;
        public Coroutine animationPulsation;
        
        public LiaisonIonique(IonAtomController cation, IonAtomController anion)
        {
            this.cation = cation;
            this.anion = anion;
            this.forceElectrostatique = CalculerForceElectrostatique();
        }
        
        private float CalculerForceElectrostatique()
        {
            // Loi de Coulomb simplifiée : F = k * |q1 * q2| / r²
            float k = 8.99f; // Constante de Coulomb simplifiée
            float distance = Vector3.Distance(cation.GetNoyauPosition(), anion.GetNoyauPosition());
            if (distance < 0.1f) distance = 0.1f; // Éviter division par zéro
            
            return k * Mathf.Abs(cation.chargeFormelle * anion.chargeFormelle) / (distance * distance);
        }
    }
    
    public class TransfertElectron
    {
        public IonAtomController donneur;
        public IonAtomController accepteur;
        public GameObject electronVisuel;
        public bool estTermine = false;
        public float tempsDebut;
        
        public TransfertElectron(IonAtomController donneur, IonAtomController accepteur)
        {
            this.donneur = donneur;
            this.accepteur = accepteur;
            this.tempsDebut = Time.time;
        }
    }
    
    public class CristalIonique
    {
        public List<IonAtomController> ions = new List<IonAtomController>();
        public List<IonAtomController> cations = new List<IonAtomController>();
        public List<IonAtomController> anions = new List<IonAtomController>();
        public string typeReseau = "cubique";
        public Vector3 centreGeometrique;
        public GameObject nomCristal;
        public bool formationTerminee = false;
        
        public void AjouterIon(IonAtomController ion)
        {
            if (!ions.Contains(ion))
            {
                ions.Add(ion);
                if (ion.chargeFormelle > 0)
                    cations.Add(ion);
                else if (ion.chargeFormelle < 0)
                    anions.Add(ion);
            }
        }
        
        public Vector3 CalculerCentre()
        {
            if (ions.Count == 0) return Vector3.zero;
            Vector3 centre = Vector3.zero;
            foreach (var ion in ions)
                centre += ion.GetNoyauPosition();
            centreGeometrique = centre / ions.Count;
            return centreGeometrique;
        }
    }

    void Start()
    {
        // Créer matériau de liaison si non assigné
        if (materiauLiaisonIonique == null)
        {
            materiauLiaisonIonique = new Material(TrouverShaderCompatible());
            materiauLiaisonIonique.color = couleurLiaisonIonique;
            materiauLiaisonIonique.EnableKeyword("_EMISSION");
            materiauLiaisonIonique.SetColor("_EmissionColor", couleurLiaisonIonique * 0.3f);
        }
    }

    // Le shader "Standard" n'existe pas en URP : on prend le premier shader disponible
    static Shader TrouverShaderCompatible()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Standard");
        return shader;
    }

    void Update()
    {
        TrouverAtomesScene();
        GererAttractionsEtTransferts();
        GererLiaisonsElectrostatiques();
        GererInputsUtilisateur();
        
        if (activerFormationCristaux)
            GererFormationCristaux();
            
        // Traiter les transferts d'électrons en cours
        TraiterTransfertsElectrons();
    }

    void TrouverAtomesScene()
    {
        IonAtomController[] atomesTrouves = FindObjectsOfType<IonAtomController>();
        foreach (var atome in atomesTrouves)
        {
            if (!atomes.Contains(atome)) 
                atomes.Add(atome);
        }
        atomes.RemoveAll(a => a == null);
    }

    void GererAttractionsEtTransferts()
    {
        for (int i = 0; i < atomes.Count; i++)
        {
            for (int j = i + 1; j < atomes.Count; j++)
            {
                IonAtomController atome1 = atomes[i];
                IonAtomController atome2 = atomes[j];
                
                if (atome1 == null || atome2 == null) continue;
                
                float distance = Vector3.Distance(atome1.GetNoyauPosition(), atome2.GetNoyauPosition());
                
                // Évaluer potentiel de liaison ionique
                if (!atome1.estIon && !atome2.estIon && atome1.PeutFormerLiaisonIonique(atome2))
                {
                    if (distance <= distanceTransfertElectron)
                    {
                        InitierTransfertElectronique(atome1, atome2);
                    }
                    else if (distance <= distanceAttraction)
                    {
                        // Attraction pré-ionique
                        AppliquerAttractionPreIonique(atome1, atome2, distance);
                    }
                }
            }
        }
    }

    void AppliquerAttractionPreIonique(IonAtomController atome1, IonAtomController atome2, float distance)
    {
        // Activer mode attraction visuel
        atome1.ActiverModeAttraction(true);
        atome2.ActiverModeAttraction(true);
        
        // Appliquer force d'attraction
        Vector3 direction1 = (atome2.GetNoyauPosition() - atome1.GetNoyauPosition()).normalized;
        Vector3 direction2 = -direction1;
        
        float facteurForce = Mathf.Lerp(forceElectrostatique * 0.3f, forceElectrostatique,
            1f - ((distance - distanceTransfertElectron) / (distanceAttraction - distanceTransfertElectron)));
        
        Rigidbody rb1 = atome1.GetComponent<Rigidbody>();
        Rigidbody rb2 = atome2.GetComponent<Rigidbody>();
        
        if (rb1 != null && !rb1.isKinematic)
            rb1.velocity = Vector3.ClampMagnitude(rb1.velocity + direction1 * facteurForce * Time.deltaTime, vitesseMax);
        
        if (rb2 != null && !rb2.isKinematic)
            rb2.velocity = Vector3.ClampMagnitude(rb2.velocity + direction2 * facteurForce * Time.deltaTime, vitesseMax);
    }

    void InitierTransfertElectronique(IonAtomController atome1, IonAtomController atome2)
    {
        // Déterminer qui donne et qui reçoit
        IonAtomController donneur = atome1.electronegativity < atome2.electronegativity ? atome1 : atome2;
        IonAtomController accepteur = atome1.electronegativity > atome2.electronegativity ? atome1 : atome2;
        
        // Vérifier si un des deux atomes est déjà impliqué dans un transfert (en cours ou en attente)
        bool dejaEnCours = transfertsEnCours.Concat(transfertsEnAttente).Any(t =>
            t.donneur == donneur || t.accepteur == donneur ||
            t.donneur == accepteur || t.accepteur == accepteur);
        
        if (!dejaEnCours)
        {
            TransfertElectron transfert = new TransfertElectron(donneur, accepteur);
            transfertsEnAttente.Enqueue(transfert);
        }
    }

    void TraiterTransfertsElectrons()
    {
        // Commencer nouveaux transferts
        while (transfertsEnAttente.Count > 0 && transfertsEnCours.Count < 3) // Limiter les transferts simultanés
        {
            TransfertElectron transfert = transfertsEnAttente.Dequeue();
            transfertsEnCours.Add(transfert);
            StartCoroutine(AnimerTransfertElectronique(transfert));
        }
        
        // Nettoyer les transferts terminés
        transfertsEnCours.RemoveAll(t => t.estTermine);
    }

    IEnumerator AnimerTransfertElectronique(TransfertElectron transfert)
    {
        // Créer électron visuel
        if (prefabElectron != null)
            transfert.electronVisuel = Instantiate(prefabElectron);
        else
        {
            transfert.electronVisuel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            transfert.electronVisuel.transform.localScale = Vector3.one * 0.04f;   // atomes de ~25 cm
            transfert.electronVisuel.GetComponent<Renderer>().material.color = Color.yellow;
            transfert.electronVisuel.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
            transfert.electronVisuel.GetComponent<Renderer>().material.SetColor("_EmissionColor", Color.yellow);
            
            // Supprimer le collider
            Collider col = transfert.electronVisuel.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }
        
        // Désactiver l'attraction visuelle
        transfert.donneur.ActiverModeAttraction(false);
        transfert.accepteur.ActiverModeAttraction(false);
        
        // Animation du transfert
        Vector3 positionDepart = transfert.donneur.GetNoyauPosition();
        Vector3 positionArrivee = transfert.accepteur.GetNoyauPosition();

        float tempsEcoule = 0f;
        while (tempsEcoule < dureeTransfertElectron)
        {
            // Un des atomes a été détruit pendant l'animation : on annule le transfert
            if (transfert.donneur == null || transfert.accepteur == null)
            {
                if (transfert.electronVisuel != null) Destroy(transfert.electronVisuel);
                transfert.estTermine = true;
                yield break;
            }

            float progression = courbeTransfertElectron.Evaluate(tempsEcoule / dureeTransfertElectron);
            
            // Position avec trajectoire courbe
            Vector3 positionActuelle = Vector3.Lerp(positionDepart, positionArrivee, progression);
            float hauteur = Mathf.Sin(progression * Mathf.PI) * hauteurTrajectoireElectron;
            positionActuelle += Vector3.up * hauteur;
            
            transfert.electronVisuel.transform.position = positionActuelle;
            
            // Rotation de l'électron
            transfert.electronVisuel.transform.Rotate(Vector3.forward * 720f * Time.deltaTime);
            
            tempsEcoule += Time.deltaTime;
            yield return null;
        }
        
        // Effet d'absorption
        yield return StartCoroutine(EffetAbsorptionElectron(transfert));

        // Finaliser le transfert ionique (si les deux atomes existent encore)
        if (transfert.donneur != null && transfert.accepteur != null)
            FinalisarTransfertIonique(transfert);
        
        transfert.estTermine = true;
    }

    IEnumerator EffetAbsorptionElectron(TransfertElectron transfert)
    {
        if (transfert.electronVisuel == null) yield break;
        
        Vector3 tailleInitiale = transfert.electronVisuel.transform.localScale;
        float dureeAbsorption = 0.5f;
        float tempsEcoule = 0f;
        
        while (tempsEcoule < dureeAbsorption)
        {
            if (transfert.accepteur == null) break;

            float progression = tempsEcoule / dureeAbsorption;
            float facteurTaille = Mathf.Lerp(1f, 0f, progression);
            
            transfert.electronVisuel.transform.localScale = tailleInitiale * facteurTaille;
            transfert.electronVisuel.transform.position = transfert.accepteur.GetNoyauPosition();
            
            tempsEcoule += Time.deltaTime;
            yield return null;
        }
        
        // Créer effet flash à l'absorption
        if (transfert.accepteur != null)
            CreerEffetFlashAbsorption(transfert.accepteur);
        
        if (transfert.electronVisuel != null)
            Destroy(transfert.electronVisuel);
    }

    void CreerEffetFlashAbsorption(IonAtomController accepteur)
    {
        GameObject flash = new GameObject("FlashAbsorption");
        flash.transform.position = accepteur.GetNoyauPosition();
        
        Light lumiereFlash = flash.AddComponent<Light>();
        lumiereFlash.type = LightType.Point;
        lumiereFlash.color = Color.white;
        lumiereFlash.intensity = 3f;
        lumiereFlash.range = 5f;
        
        StartCoroutine(AnimerFlash(flash, lumiereFlash));
    }

    IEnumerator AnimerFlash(GameObject flash, Light lumiere)
    {
        float duree = 0.3f;
        float intensiteMax = lumiere.intensity;
        float tempsEcoule = 0f;
        
        while (tempsEcoule < duree)
        {
            float progression = tempsEcoule / duree;
            lumiere.intensity = Mathf.Lerp(intensiteMax, 0f, progression);
            tempsEcoule += Time.deltaTime;
            yield return null;
        }
        
        Destroy(flash);
    }

    void FinalisarTransfertIonique(TransfertElectron transfert)
    {
        // Transformer les atomes en ions
        int chargeDonneur = transfert.donneur.GetChargePreferee(transfert.accepteur);
        int chargeAccepteur = transfert.accepteur.GetChargePreferee(transfert.donneur);
        
        transfert.donneur.TransformerEnIon(chargeDonneur);
        transfert.accepteur.TransformerEnIon(chargeAccepteur);
        
        // Masquer les noms individuels d'atomes
        MasquerNomAtome(transfert.donneur);
        MasquerNomAtome(transfert.accepteur);
        
        // Créer liaison électrostatique
        LiaisonIonique liaison = new LiaisonIonique(transfert.donneur, transfert.accepteur);
        CreerLiaisonElectrostatiqueVisuelle(liaison);
        liaisonsIoniques.Add(liaison);
        
        Debug.Log($"Liaison ionique formée entre {transfert.donneur.elementSymbol}⁺ et {transfert.accepteur.elementSymbol}⁻");
    }

    void GererLiaisonsElectrostatiques()
    {
        foreach (var liaison in liaisonsIoniques.ToList())
        {
            if (liaison.cation == null || liaison.anion == null)
            {
                SupprimerLiaisonIonique(liaison);
                continue;
            }
            
            float distance = Vector3.Distance(liaison.cation.GetNoyauPosition(), liaison.anion.GetNoyauPosition());
            
            // Maintenir la liaison
            MettreAJourLiaisonVisuelle(liaison);
            AppliquerForceElectrostatique(liaison, distance);
            
            // Rompre si trop loin
            if (distance > distanceAttraction * 2f)
            {
                RompreLiaisonIonique(liaison);
            }
        }
    }

    void CreerLiaisonElectrostatiqueVisuelle(LiaisonIonique liaison)
    {
        GameObject liaisonObj = new GameObject($"LiaisonIonique_{liaison.cation.elementSymbol}_{liaison.anion.elementSymbol}");
        LineRenderer ligne = liaisonObj.AddComponent<LineRenderer>();
        
        // Configuration de la ligne
        ligne.material = materiauLiaisonIonique;
        ligne.startWidth = epaisseurLiaisonIonique;
        ligne.endWidth = epaisseurLiaisonIonique;
        ligne.endColor = couleurLiaisonIonique;
        ligne.positionCount = 2;
        
        // Propriétés spéciales pour liaison ionique (pointillés via shader ou texture)
        ligne.textureMode = LineTextureMode.Tile;
        
        liaison.liaisonVisuelle = liaisonObj;
        liaison.estActive = true;
        
        // Démarrer animation de pulsation
        liaison.animationPulsation = StartCoroutine(AnimerPulsationLiaison(ligne));
    }

    IEnumerator AnimerPulsationLiaison(LineRenderer ligne)
    {
        Color couleurOriginale = ligne.endColor;
        float intensiteOriginale = ligne.widthMultiplier;
        
        while (ligne != null)
        {
            float pulsation = Mathf.Sin(Time.time * 3f) * intensitePulsation + 1f;
            
            ligne.endColor = couleurOriginale * pulsation;
            ligne.widthMultiplier = intensiteOriginale * (0.8f + pulsation * 0.2f);
            
            yield return null;
        }
    }

    void MettreAJourLiaisonVisuelle(LiaisonIonique liaison)
    {
        if (liaison.liaisonVisuelle == null) return;
        
        LineRenderer ligne = liaison.liaisonVisuelle.GetComponent<LineRenderer>();
        if (ligne != null)
        {
            ligne.SetPosition(0, liaison.cation.GetNoyauPosition());
            ligne.SetPosition(1, liaison.anion.GetNoyauPosition());
        }
    }

    void AppliquerForceElectrostatique(LiaisonIonique liaison, float distance)
    {
        if (distance < 0.1f) return; // Éviter forces infinies
        
        // Calculer force électrostatique (attraction)
        Vector3 direction = (liaison.anion.GetNoyauPosition() - liaison.cation.GetNoyauPosition()).normalized;
        float force = liaison.forceElectrostatique * Time.deltaTime;
        
        Rigidbody rbCation = liaison.cation.GetComponent<Rigidbody>();
        Rigidbody rbAnion = liaison.anion.GetComponent<Rigidbody>();
        
        if (rbCation != null && !rbCation.isKinematic)
            rbCation.AddForce(direction * force);
        
        if (rbAnion != null && !rbAnion.isKinematic)
            rbAnion.AddForce(-direction * force);
    }

    void GererFormationCristaux()
    {
        // Rechercher groupes d'ions proches pour formation de cristaux
        List<IonAtomController> ionsLibres = atomes.Where(a => a.estIon && !EstDansCristal(a)).ToList();
        
        foreach (var ion in ionsLibres)
        {
            List<IonAtomController> ionsProches = TrouverIonsProches(ion, distanceReseauCristallin);
            
            if (ionsProches.Count >= nombreMinIonsPourCristal)
            {
                // Vérifier équilibre des charges
                if (VerifierEquilibreCharges(ionsProches))
                {
                    CreerCristal(ionsProches);
                }
            }
        }
        
        // Mettre à jour cristaux existants
        foreach (var cristal in cristaux.ToList())
        {
            MettreAJourCristal(cristal);
        }
    }

    bool EstDansCristal(IonAtomController ion)
    {
        return cristaux.Any(c => c.ions.Contains(ion));
    }

    List<IonAtomController> TrouverIonsProches(IonAtomController ionCentre, float rayonRecherche)
    {
        List<IonAtomController> ionsProches = new List<IonAtomController>();
        Vector3 positionCentre = ionCentre.GetNoyauPosition();
        
        foreach (var autreIon in atomes)
        {
            if (autreIon == ionCentre || !autreIon.estIon) continue;
            
            float distance = Vector3.Distance(positionCentre, autreIon.GetNoyauPosition());
            if (distance <= rayonRecherche)
            {
                ionsProches.Add(autreIon);
            }
        }
        
        ionsProches.Add(ionCentre); // Inclure l'ion central
        return ionsProches;
    }

    bool VerifierEquilibreCharges(List<IonAtomController> ions)
    {
        int chargeTotal = 0;
        foreach (var ion in ions)
            chargeTotal += ion.chargeFormelle;
        
        return chargeTotal == 0; // Le cristal doit être électriquement neutre
    }

    void CreerCristal(List<IonAtomController> ions)
    {
        CristalIonique nouveauCristal = new CristalIonique();
        
        foreach (var ion in ions)
            nouveauCristal.AjouterIon(ion);
        
        nouveauCristal.CalculerCentre();
        cristaux.Add(nouveauCristal);
        
        StartCoroutine(AnimerFormationCristal(nouveauCristal));
        CreerNomCristal(nouveauCristal);
        
        Debug.Log($"Cristal formé avec {nouveauCristal.ions.Count} ions");
    }

    IEnumerator AnimerFormationCristal(CristalIonique cristal)
    {
        Vector3 centre = cristal.CalculerCentre();
        
        // Bloquer les ions pendant la formation
        foreach (var ion in cristal.ions)
            ion.BloquerPosition();
        
        // Animer le déplacement vers les positions du réseau
        for (int i = 0; i < cristal.ions.Count; i++)
        {
            Vector3 positionReseau = CalculerPositionReseau(centre, i, cristal.ions.Count);
            yield return StartCoroutine(AnimerVersPosition(cristal.ions[i], positionReseau));
            yield return new WaitForSeconds(0.1f);
        }
        
        cristal.formationTerminee = true;
    }

    Vector3 CalculerPositionReseau(Vector3 centre, int index, int totalIons)
    {
        // Arrangement cubique simple pour l'exemple
        int coteMax = Mathf.CeilToInt(Mathf.Pow(totalIons, 1f/3f));
        
        int x = index % coteMax;
        int y = (index / coteMax) % coteMax;
        int z = index / (coteMax * coteMax);
        
        Vector3 offset = new Vector3(x, y, z) * espacementReseauCristallin;
        offset -= Vector3.one * espacementReseauCristallin * (coteMax - 1) * 0.5f; // Centrer
        
        return centre + offset;
    }

    IEnumerator AnimerVersPosition(IonAtomController ion, Vector3 positionCible)
    {
        Vector3 positionDepart = ion.transform.position;
        float duree = 1f / vitesseFormationCristal;
        float tempsEcoule = 0f;
        
        while (tempsEcoule < duree)
        {
            float progression = Mathf.SmoothStep(0f, 1f, tempsEcoule / duree);
            ion.transform.position = Vector3.Lerp(positionDepart, positionCible, progression);
            
            tempsEcoule += Time.deltaTime;
            yield return null;
        }
        
        ion.transform.position = positionCible;
    }

    void MettreAJourCristal(CristalIonique cristal)
    {
        if (cristal.nomCristal != null)
        {
            Vector3 centre = cristal.CalculerCentre();
            cristal.nomCristal.transform.position = centre + Vector3.up * decalageVerticalNom;
            cristal.nomCristal.transform.LookAt(Camera.main.transform);
            cristal.nomCristal.transform.Rotate(0, 180, 0);
        }
        
        // Vérifier intégrité du cristal
        cristal.ions.RemoveAll(ion => ion == null);
        if (cristal.ions.Count < nombreMinIonsPourCristal)
        {
            DetruireCristal(cristal);
        }
    }

    void CreerNomCristal(CristalIonique cristal)
    {
        string nomFormule = GenerarFormuleCristal(cristal);
        
        GameObject nomObj = new GameObject("NomCristal");
        TextMeshPro textMesh = nomObj.AddComponent<TextMeshPro>();
        textMesh.text = nomFormule;
        textMesh.fontSize = tailleNomMolecule;
        textMesh.color = Color.white;
        textMesh.alignment = TextAlignmentOptions.Center;
        
        cristal.nomCristal = nomObj;
    }

    string GenerarFormuleCristal(CristalIonique cristal)
    {
        Dictionary<string, int> compteurElements = new Dictionary<string, int>();
        
        foreach (var ion in cristal.ions)
        {
            string symbole = ion.elementSymbol;
            if (compteurElements.ContainsKey(symbole))
                compteurElements[symbole]++;
            else
                compteurElements[symbole] = 1;
        }
        
        // Simplifier la formule (trouver le PGCD)
        List<int> compteurs = compteurElements.Values.ToList();
        int pgcd = compteurs.Aggregate((a, b) => PGCD(a, b));
        
        string formule = "";
        foreach (var pair in compteurElements.OrderBy(p => p.Key))
        {
            formule += pair.Key;
            int nombre = pair.Value / pgcd;
            if (nombre > 1)
                formule += $"<sub>{nombre}</sub>";
        }
        
        return formule;
    }

    int PGCD(int a, int b)
    {
        while (b != 0)
        {
            int temp = b;
            b = a % b;
            a = temp;
        }
        return a;
    }

    void RompreLiaisonIonique(LiaisonIonique liaison)
    {
        if (liaison.animationPulsation != null)
            StopCoroutine(liaison.animationPulsation);
        
        if (liaison.liaisonVisuelle != null)
            Destroy(liaison.liaisonVisuelle);
        
        // Restaurer noms individuels si pas dans cristal
        if (!EstDansCristal(liaison.cation))
            AfficherNomAtome(liaison.cation);
        if (!EstDansCristal(liaison.anion))
            AfficherNomAtome(liaison.anion);
        
        liaisonsIoniques.Remove(liaison);
    }

    void SupprimerLiaisonIonique(LiaisonIonique liaison)
    {
        RompreLiaisonIonique(liaison);
    }

    void DetruireCristal(CristalIonique cristal)
    {
        // Débloquer les ions
        foreach (var ion in cristal.ions)
        {
            if (ion != null)
            {
                ion.DebloquerPosition();
                AfficherNomAtome(ion);
            }
        }
        
        if (cristal.nomCristal != null)
            Destroy(cristal.nomCristal);
        
        cristaux.Remove(cristal);
    }

    void GererInputsUtilisateur()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                IonAtomController atome = hit.collider.GetComponent<IonAtomController>();
                if (atome != null)
                {
                    StartCoroutine(DetecterDoubleClick(atome));
                    return;
                }
                CreerAtomeAPosition(hit.point);
            }
        }
        
        // Raccourcis clavier
        if (Input.GetKeyDown(KeyCode.R))
            RestaurerTousAtomes();
        
        if (Input.GetKeyDown(KeyCode.C))
            ViderToutesLiaisons();
    }

    IEnumerator DetecterDoubleClick(IonAtomController atomeClique)
    {
        float tempsAttente = 0.3f;
        bool doubleClicDetecte = false;
        float tempsDebut = Time.time;
        
        while (Time.time - tempsDebut < tempsAttente)
        {
            if (Input.GetMouseButtonDown(0))
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    IonAtomController atomeSecondClic = hit.collider.GetComponent<IonAtomController>();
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
            CreerPaireAntagoniste(atomeClique.transform.position);
        }
    }

    void CreerAtomeAPosition(Vector3 position)
    {
        if (prefabAtomeIonique != null)
        {
            GameObject nouvelAtome = Instantiate(prefabAtomeIonique, position, Quaternion.identity);
            IonAtomController controller = nouvelAtome.GetComponent<IonAtomController>();
            if (controller == null) 
                controller = nouvelAtome.AddComponent<IonAtomController>();
            
            atomes.Add(controller);
            Debug.Log($"Nouvel atome ionique créé : {controller.elementSymbol} à {position}");
        }
    }

    void CreerPaireAntagoniste(Vector3 centrePosition)
    {
        Vector3 pos1 = centrePosition + Vector3.left * 3f;
        Vector3 pos2 = centrePosition + Vector3.right * 3f;
        
        CreerAtomeAPosition(pos1);
        CreerAtomeAPosition(pos2);
    }

    void MasquerNomAtome(IonAtomController atome)
    {
        if (atome == null) return;
        Transform labelTransform = TrouverEnfantProfond(atome.transform, nomObjetLabelAtome);
        if (labelTransform != null)
            labelTransform.gameObject.SetActive(false);
    }

    void AfficherNomAtome(IonAtomController atome)
    {
        if (atome == null) return;
        Transform labelTransform = TrouverEnfantProfond(atome.transform, nomObjetLabelAtome);
        if (labelTransform != null)
            labelTransform.gameObject.SetActive(true);
    }

    Transform TrouverEnfantProfond(Transform parent, string nom)
    {
        foreach (Transform enfant in parent)
        {
            if (enfant.name == nom)
                return enfant;
            Transform resultat = TrouverEnfantProfond(enfant, nom);
            if (resultat != null)
                return resultat;
        }
        return null;
    }

    // ============ API PUBLIQUE ============

    public void RestaurerTousAtomes()
    {
        Debug.Log("Restauration de tous les atomes à l'état neutre");

        // Arrêter toutes les animations (transferts, cristaux, pulsations) avant de toucher aux atomes
        StopAllCoroutines();

        // Arrêter tous les transferts
        transfertsEnAttente.Clear();
        foreach (var transfert in transfertsEnCours)
        {
            transfert.estTermine = true;
            if (transfert.electronVisuel != null)
                Destroy(transfert.electronVisuel);
        }
        transfertsEnCours.Clear();
        
        // Détruire tous les cristaux
        foreach (var cristal in cristaux.ToList())
            DetruireCristal(cristal);
        
        // Rompre toutes les liaisons
        foreach (var liaison in liaisonsIoniques.ToList())
            RompreLiaisonIonique(liaison);
        
        // Restaurer tous les atomes
        foreach (var atome in atomes)
        {
            if (atome != null)
            {
                atome.RestaurerEtatNeutre();
                atome.DebloquerPosition();
                atome.ActiverModeAttraction(false);
                AfficherNomAtome(atome);
            }
        }
    }

    public void ViderToutesLiaisons()
    {
        Debug.Log("Suppression de toutes les liaisons ioniques");
        
        foreach (var liaison in liaisonsIoniques.ToList())
            RompreLiaisonIonique(liaison);
        
        foreach (var cristal in cristaux.ToList())
            DetruireCristal(cristal);
    }

    public int NombreAtomes() => atomes.Count;
    public int NombreLiaisonsIoniques() => liaisonsIoniques.Count;
    public int NombreCristaux() => cristaux.Count;
}
