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
        public GameObject liaisonVisuelle;        // points jaunes qui pulsent entre les deux ions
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

        MettreAJourEtiquettes();
    }

    // ============ ÉTIQUETTES DES COMPOSÉS ============

    private readonly List<TextMeshPro> etiquettes = new List<TextMeshPro>();
    private bool nettoyageEnCours;

    // Les groupes et leurs textes sont recalculés 10 fois par seconde (ou dès qu'une liaison change) ; seule la position suit chaque image
    private readonly List<List<Transform>> placesEtiquettes = new List<List<Transform>>();
    private float prochainesEtiquettes;
    private int signatureEtiquettes = -1;

    void MettreAJourEtiquettes()
    {
        int signature = liaisonsIoniques.Count * 1000 + cristaux.Count;
        if (Time.time >= prochainesEtiquettes || signature != signatureEtiquettes)
        {
            prochainesEtiquettes = Time.time + 0.1f;
            signatureEtiquettes = signature;
            RecalculerEtiquettes();
        }
        for (int i = 0; i < placesEtiquettes.Count && i < etiquettes.Count; i++)
            if (etiquettes[i] != null && etiquettes[i].gameObject.activeSelf) EtiquetteChimie.Placer(etiquettes[i], placesEtiquettes[i]);
    }

    /// <summary>Une étiquette par cristal, et une par groupe d'ions liés hors cristal : formule, nom, charge.</summary>
    void RecalculerEtiquettes()
    {
        var groupes = new List<(List<IonAtomController> ions, bool cristal)>();
        var places = new HashSet<IonAtomController>();
        foreach (var cristal in cristaux)
        {
            var ions = cristal.ions.Where(i => i != null).ToList();
            if (ions.Count == 0) continue;
            groupes.Add((ions, true));
            places.UnionWith(ions);
        }
        foreach (var liaison in liaisonsIoniques)
        {
            if (liaison.cation == null || liaison.anion == null || places.Contains(liaison.cation)) continue;
            // Parcours des ions reliés entre eux par des liaisons ioniques
            var groupe = new List<IonAtomController>();
            var aVoir = new Queue<IonAtomController>(new[] { liaison.cation });
            places.Add(liaison.cation);
            while (aVoir.Count > 0)
            {
                var ion = aVoir.Dequeue();
                groupe.Add(ion);
                foreach (var l in liaisonsIoniques)
                {
                    if (l.cation == null || l.anion == null) continue;
                    var autre = l.cation == ion ? l.anion : l.anion == ion ? l.cation : null;
                    if (autre != null && places.Add(autre)) aVoir.Enqueue(autre);
                }
            }
            groupes.Add((groupe, false));
        }

        for (int i = 0; i < groupes.Count; i++)
        {
            if (i == etiquettes.Count) etiquettes.Add(EtiquetteChimie.CreerAvecFond("EtiquetteIonique", 1));
            var t = etiquettes[i];
            if (t == null) { t = etiquettes[i] = EtiquetteChimie.CreerAvecFond("EtiquetteIonique", 1); }
            string texte = EtiquetteChimie.TexteIonique(
                groupes[i].ions.Select(ion => (ElementsChimiques.Trouver(ion.elementName) ?? ElementsChimiques.Trouver(ion.elementSymbol), ion.chargeFormelle)),
                groupes[i].cristal);
            if (t.text != texte) t.text = texte;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            if (i == placesEtiquettes.Count) placesEtiquettes.Add(new List<Transform>());
            placesEtiquettes[i].Clear();
            foreach (var ion in groupes[i].ions) placesEtiquettes[i].Add(ion.transform);
        }
        if (placesEtiquettes.Count > groupes.Count) placesEtiquettes.RemoveRange(groupes.Count, placesEtiquettes.Count - groupes.Count);
        for (int i = groupes.Count; i < etiquettes.Count; i++)
            if (etiquettes[i] != null && etiquettes[i].gameObject.activeSelf) etiquettes[i].gameObject.SetActive(false);
    }

    /// <summary>Textes des étiquettes visibles (pour les tests).</summary>
    public List<string> TextesEtiquettes() =>
        etiquettes.Where(t => t != null && t.gameObject.activeSelf).Select(t => t.text).ToList();

    void OnDestroy()
    {
        foreach (var t in etiquettes) if (t != null) Destroy(t.gameObject);
    }

    void TrouverAtomesScene()
    {
        foreach (var atome in IonAtomController.Tous)
            if (atome != null && atome.gameObject.activeInHierarchy && !atomes.Contains(atome)) atomes.Add(atome);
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
                
                // Évaluer potentiel de liaison ionique (un électron à la fois, tant que chacun peut encore
                // céder / recevoir : Mg peut se lier à deux Cl, O à deux Na…)
                var paire = (Mathf.Min(atome1.GetInstanceID(), atome2.GetInstanceID()), Mathf.Max(atome1.GetInstanceID(), atome2.GetInstanceID()));
                if (!SontLies(atome1, atome2) && atome1.PeutFormerLiaisonIonique(atome2))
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
                else if (!SontLies(atome1, atome2) && distance <= distanceTransfertElectron && !EnTransfert(atome1, atome2))
                {
                    // Le joueur colle deux atomes qui ne peuvent pas se lier : on explique pourquoi (une fois par rapprochement).
                    // Seulement après un court contact, et pas entre deux ions d'un même cristal : un Cl qui frôle
                    // un Cl⁻ déjà placé en allant vers l'aluminium n'est pas une erreur.
                    if (!refusSignales.Contains(paire) && !contactsRefus.ContainsKey(paire)) contactsRefus[paire] = Time.time;
                    else if (!refusSignales.Contains(paire) && Time.time - contactsRefus[paire] >= CovalentBondSystem.DelaiRefus &&
                             !GroupeDe(atome1).Contains(atome2) && !AttendUnPartenaire(atome1) && !AttendUnPartenaire(atome2))
                    {
                        refusSignales.Add(paire);
                        contactsRefus.Remove(paire);
                        RefusSignales++;
                        Debug.Log($"[IonBondSystem] Refus : {atome1.elementSymbol} – {atome2.elementSymbol}");
                        Vector3 milieu = (atome1.GetNoyauPosition() + atome2.GetNoyauPosition()) * 0.5f;
                        ExplicationLiaison.Afficher(ExplicationsChimie.IoniqueImpossible(atome1, atome2), milieu);
                        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Refus, milieu, atome1.gameObject, atome2.gameObject);
                    }
                }
                else contactsRefus.Remove(paire);
                if (distance > distanceAttraction) refusSignales.Remove(paire);
            }
        }
    }

    private readonly HashSet<(int, int)> refusSignales = new HashSet<(int, int)>();
    private readonly Dictionary<(int, int), float> contactsRefus = new Dictionary<(int, int), float>();
    /// <summary>Rapprochements refusés depuis le lancement (comptés comme erreurs dans les défis).</summary>
    public int RefusSignales;

    /// <summary>
    /// L'atome a juste à côté un partenaire avec qui il peut encore se lier (ex. un Cl qui attend que l'aluminium,
    /// occupé avec un autre Cl, lui prenne un électron) : s'il touche un ion en attendant, ce n'est pas une erreur.
    /// </summary>
    bool AttendUnPartenaire(IonAtomController a) =>
        atomes.Any(x => x != null && x != a && !SontLies(a, x) &&
                        (a.PeutFormerLiaisonIonique(x) || x.PeutFormerLiaisonIonique(a)) &&
                        Vector3.Distance(a.GetNoyauPosition(), x.GetNoyauPosition()) <= distanceAttraction);

    // Boucles simples plutôt que LINQ : appelées pour chaque paire d'atomes, à chaque image
    bool SontLies(IonAtomController a, IonAtomController b)
    {
        foreach (var l in liaisonsIoniques)
            if ((l.cation == a && l.anion == b) || (l.cation == b && l.anion == a)) return true;
        return false;
    }

    bool EnTransfert(IonAtomController a, IonAtomController b)
    {
        foreach (var t in transfertsEnCours) if (t.donneur == a || t.accepteur == a || t.donneur == b || t.accepteur == b) return true;
        foreach (var t in transfertsEnAttente) if (t.donneur == a || t.accepteur == a || t.donneur == b || t.accepteur == b) return true;
        return false;
    }

    /// <summary>Ions reliés (directement ou non) à cet ion par des liaisons ioniques, lui compris.</summary>
    public List<IonAtomController> GroupeDe(IonAtomController depart)
    {
        var groupe = new List<IonAtomController>();
        var aVoir = new Queue<IonAtomController>(new[] { depart });
        var vus = new HashSet<IonAtomController> { depart };
        while (aVoir.Count > 0)
        {
            var ion = aVoir.Dequeue();
            groupe.Add(ion);
            foreach (var l in liaisonsIoniques)
            {
                var autre = l.cation == ion ? l.anion : l.anion == ion ? l.cation : null;
                if (autre != null && vus.Add(autre)) aVoir.Enqueue(autre);
            }
        }
        return groupe;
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
        lumiereFlash.cullingMask = DecorAllege.MasqueLueur;
        lumiereFlash.range = 0.8f;   // éclair local (à 5 m, il illuminait toute la salle)
        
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
        // Un électron passe du donneur à l'accepteur
        if (!transfert.donneur.PeutDonner || !transfert.accepteur.PeutRecevoir) return;
        transfert.donneur.TransformerEnIon(transfert.donneur.chargeFormelle + 1);
        transfert.accepteur.TransformerEnIon(transfert.accepteur.chargeFormelle - 1);
        
        // Masquer les noms individuels d'atomes
        MasquerNomAtome(transfert.donneur);
        MasquerNomAtome(transfert.accepteur);
        
        // Créer liaison électrostatique
        LiaisonIonique liaison = new LiaisonIonique(transfert.donneur, transfert.accepteur);
        CreerLiaisonElectrostatiqueVisuelle(liaison);
        liaisonsIoniques.Add(liaison);

        Vector3 milieu = (transfert.donneur.GetNoyauPosition() + transfert.accepteur.GetNoyauPosition()) * 0.5f;
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.LiaisonIonique, milieu,
            transfert.donneur.gameObject, transfert.accepteur.gameObject);
        ExplicationLiaison.Afficher(ExplicationsChimie.Ionique(transfert.donneur, transfert.accepteur, GroupeDe(transfert.donneur)), milieu);
        
        Debug.Log($"Liaison ionique formée entre {transfert.donneur.elementSymbol}⁺ et {transfert.accepteur.elementSymbol}⁻");
    }

    void GererLiaisonsElectrostatiques()
    {
        if (liaisonsIoniques.Count == 0) return;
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

    // Liaison ionique en pointillés jaunes qui pulsent : ce n'est pas un partage d'électrons (bâtons de la covalente),
    // mais une attraction entre deux ions de charges opposées. (Avant : un trait continu.)
    const int PointsLiaisonIonique = 8;
    static Material materiauPointsIoniques;

    void CreerLiaisonElectrostatiqueVisuelle(LiaisonIonique liaison)
    {
        GameObject liaisonObj = new GameObject($"LiaisonIonique_{liaison.cation.elementSymbol}_{liaison.anion.elementSymbol}");
        if (materiauPointsIoniques == null)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var jaune = new Color(1f, 0.85f, 0.2f);
            materiauPointsIoniques = new Material(lit) { color = jaune };
            if (materiauPointsIoniques.HasProperty("_BaseColor")) materiauPointsIoniques.SetColor("_BaseColor", jaune);
        }
        for (int i = 0; i < PointsLiaisonIonique; i++)
        {
            var point = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            point.name = "PointLiaisonIonique";
            Destroy(point.GetComponent<Collider>());
            var rendu = point.GetComponent<Renderer>();
            rendu.sharedMaterial = materiauPointsIoniques;
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            point.transform.SetParent(liaisonObj.transform, false);
            point.transform.localScale = Vector3.one * 0.026f;
        }

        liaison.liaisonVisuelle = liaisonObj;
        liaison.estActive = true;
        MettreAJourLiaisonVisuelle(liaison);

        // Démarrer animation de pulsation
        liaison.animationPulsation = StartCoroutine(AnimerPulsationLiaison(liaisonObj.transform));
    }

    IEnumerator AnimerPulsationLiaison(Transform points)
    {
        while (points != null)
        {
            float pulsation = 1f + Mathf.Sin(Time.time * 4f) * 0.25f;
            foreach (Transform p in points) p.localScale = Vector3.one * 0.026f * pulsation;
            yield return null;
        }
    }

    void MettreAJourLiaisonVisuelle(LiaisonIonique liaison)
    {
        if (liaison.liaisonVisuelle == null || liaison.cation == null || liaison.anion == null) return;
        Vector3 a = liaison.cation.GetNoyauPosition(), b = liaison.anion.GetNoyauPosition();
        int i = 0, n = liaison.liaisonVisuelle.transform.childCount;
        foreach (Transform p in liaison.liaisonVisuelle.transform)
            p.position = Vector3.Lerp(a, b, 0.15f + 0.7f * i++ / Mathf.Max(1, n - 1));   // la surface des atomes reste libre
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
        var ionsLibres = tamponIonsLibres;
        ionsLibres.Clear();
        foreach (var a in atomes) if (a.estIon && !EstDansCristal(a)) ionsLibres.Add(a);
        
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
        if (cristaux.Count > 0)
        foreach (var cristal in cristaux.ToList())
        {
            MettreAJourCristal(cristal);
        }
    }

    bool EstDansCristal(IonAtomController ion)
    {
        foreach (var c in cristaux) if (c.ions.Contains(ion)) return true;
        return false;
    }

    // Listes réutilisées à chaque image (CreerCristal recopie les ions qu'on lui donne)
    private readonly List<IonAtomController> tamponIonsLibres = new List<IonAtomController>();
    private readonly List<IonAtomController> tamponIonsProches = new List<IonAtomController>();

    List<IonAtomController> TrouverIonsProches(IonAtomController ionCentre, float rayonRecherche)
    {
        var ionsProches = tamponIonsProches;
        ionsProches.Clear();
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
        // Le nom du cristal est affiché par MettreAJourEtiquettes (même style que les autres composés)
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.MoleculeComplete, nouveauCristal.CalculerCentre(),
            nouveauCristal.ions.Select(i => i.gameObject).ToArray());
        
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
        if (!nettoyageEnCours && liaison.cation != null && liaison.anion != null)
            RetourSensoriel.Jouer(RetourSensoriel.Evenement.Rupture,
                (liaison.cation.GetNoyauPosition() + liaison.anion.GetNoyauPosition()) * 0.5f,
                liaison.cation.gameObject, liaison.anion.gameObject);

        if (liaison.animationPulsation != null)
            StopCoroutine(liaison.animationPulsation);
        
        if (liaison.liaisonVisuelle != null)
            Destroy(liaison.liaisonVisuelle);
        
        liaisonsIoniques.Remove(liaison);

        // L'électron revient : les ions redeviennent (un peu plus) neutres et peuvent refaire une liaison.
        // (Avant : ils restaient ions pour toujours et ne pouvaient plus jamais se lier.)
        if (!nettoyageEnCours && liaison.cation != null && liaison.anion != null)
        {
            if (liaison.cation.chargeFormelle > 0) liaison.cation.TransformerEnIon(liaison.cation.chargeFormelle - 1);
            if (liaison.anion.chargeFormelle < 0) liaison.anion.TransformerEnIon(liaison.anion.chargeFormelle + 1);
        }

        // Restaurer les noms des atomes qui ne sont plus liés du tout (ni cristal, ni autre liaison)
        foreach (var ion in new[] { liaison.cation, liaison.anion })
            if (ion != null && !EstDansCristal(ion) && !liaisonsIoniques.Any(l => l.cation == ion || l.anion == ion))
                AfficherNomAtome(ion);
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
        
        // Rompre toutes les liaisons (sans le son de rupture)
        nettoyageEnCours = true;
        foreach (var liaison in liaisonsIoniques.ToList())
            RompreLiaisonIonique(liaison);
        nettoyageEnCours = false;
        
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
        
        nettoyageEnCours = true;
        foreach (var liaison in liaisonsIoniques.ToList())
            RompreLiaisonIonique(liaison);
        nettoyageEnCours = false;
        
        foreach (var cristal in cristaux.ToList())
            DetruireCristal(cristal);
    }

    public int NombreAtomes() => atomes.Count;
    public int NombreLiaisonsIoniques() => liaisonsIoniques.Count;
    public int NombreCristaux() => cristaux.Count;
}
