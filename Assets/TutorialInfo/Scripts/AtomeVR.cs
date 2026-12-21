using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Prépare un atome qui vient d'apparaître pour la VR (appelé par AtomManager) :
///  1. recentre et met à l'échelle le visuel (beaucoup de prefabs ont le noyau décalé de plusieurs mètres
///     et des tailles incohérentes) ;
///  2. agrandit le collider pour qu'on puisse l'attraper (2 cm de rayon dans les prefabs) ;
///  3. règle la prise : pas de lancer au lâcher, l'atome reste là où on le pose ;
///  4. en mode liaison, donne à l'atome le script de chimie du type de liaison choisi
///     (AtomController pour la covalente, IonAtomController pour l'ionique).
/// </summary>
[DisallowMultipleComponent]
public class AtomeVR : MonoBehaviour
{
    const float RayonPriseMin = 0.08f;      // m : rayon minimal du collider de prise
    const float TailleParCouche = 0.045f;   // m de diamètre ajoutés par couche électronique
    const float TailleBase = 0.13f;         // m : diamètre visuel d'un atome à 0 couche

    XRGrabInteractable prise;
    Rigidbody corps;

    /// <summary>Rayon visuel de l'atome (m), une fois préparé : sert à placer les étiquettes au-dessus.</summary>
    public float RayonVisuel { get; private set; } = 0.12f;

    /// <summary>Pour les tests sans casque : fait comme si une main tenait l'atome.</summary>
    [System.NonSerialized] public bool tenuSimule;
    /// <summary>Vrai quand une main (manette) tient l'atome.</summary>
    public bool EstTenu => tenuSimule || (prise != null && prise.isSelected);
    /// <summary>Orientation de la main qui tient l'atome (identité sinon) : sert à faire tourner la molécule avec la main.</summary>
    public Quaternion RotationMain =>
        prise != null && prise.isSelected ? prise.firstInteractorSelecting.GetAttachTransform(prise).rotation : Quaternion.identity;

    public static AtomeVR Preparer(GameObject atome, MenuManager.EAppMode mode, MenuManager.EBondType typeLiaison)
    {
        AtomeVR vr = atome.GetComponent<AtomeVR>();
        if (vr == null) vr = atome.AddComponent<AtomeVR>();
        // Pas d'ombre projetée : le toit met déjà la salle à l'ombre du soleil, elles ne se voyaient pas et coûtaient cher
        foreach (var r in atome.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        float rayonVisuel = vr.NormaliserVisuel();
        vr.RayonVisuel = rayonVisuel;
        vr.PreparerEtiquette();
        vr.ConfigurerPrise(rayonVisuel);
        if (mode == MenuManager.EAppMode.Bonding_AtomSelection)
            vr.ConfigurerChimie(typeLiaison);
        return vr;
    }

    // ---------- 1. Visuel ----------

    /// Recentre le noyau sur le pivot, ramène l'atome à une taille cohérente ; renvoie le rayon visuel (m).
    float NormaliserVisuel()
    {
        var rendus = GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.bounds.size.sqrMagnitude > 0f && !EstEtiquette(r.name)).ToList();
        if (rendus.Count == 0) return RayonPriseMin;

        Renderer noyau = rendus.FirstOrDefault(r => Contient(r.name, "noyau", "nucleus")) ?? rendus[0];
        Vector3 decalage = noyau.bounds.center - transform.position;
        if (decalage.magnitude > 0.005f)
            foreach (Transform enfant in transform)
                enfant.position -= decalage;

        var couches = rendus.Where(r => Contient(r.name, "couche", "shell", "orbit")).ToList();
        Bounds b = Englober(couches.Count > 0 ? couches : rendus);
        float diametre = Mathf.Max(b.size.x, b.size.z);
        float cible = TailleBase + TailleParCouche * Mathf.Max(1, couches.Count);
        if (diametre > 0f && (diametre > cible * 1.3f || diametre < cible * 0.7f))
        {
            transform.localScale *= cible / diametre;
            diametre = cible;
        }
        return diametre / 2f;
    }

    /// <summary>
    /// Met l'étiquette de nom sur un pivot centré sur le texte, qui se tourne vers le joueur.
    /// Le pivot s'appelle "NameText" quand le prefab n'en a pas : les systèmes de liaison le masquent alors
    /// pendant qu'une étiquette de molécule est affichée (avant, seuls quelques prefabs avaient cet objet).
    /// </summary>
    void PreparerEtiquette()
    {
        var texte = GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => Contient(r.name, "nom_atome"));
        if (texte == null || texte.GetComponentInParent<EtiquetteFaceJoueur>() != null) return;

        bool dansNameText = false;
        for (var t = texte.transform.parent; t != null && t != transform; t = t.parent)
            if (t.name == "NameText") dansNameText = true;

        var pivot = new GameObject(dansNameText ? "PivotNom" : "NameText").transform;
        pivot.SetParent(texte.transform.parent, false);
        pivot.position = texte.bounds.center;
        pivot.rotation = Quaternion.identity;   // orientation d'origine du texte (lisible depuis +Z)
        texte.transform.SetParent(pivot, true);
        pivot.gameObject.AddComponent<EtiquetteFaceJoueur>();
    }

    static bool EstEtiquette(string nom) => Contient(nom, "nom_atome", "nametext", "label");
    static bool Contient(string nom, params string[] mots) => mots.Any(m => nom.ToLowerInvariant().Contains(m));

    static Bounds Englober(List<MeshRenderer> rendus)
    {
        Bounds b = rendus[0].bounds;
        foreach (var r in rendus) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------- 2 & 3. Prise ----------

    void ConfigurerPrise(float rayonVisuel)
    {
        prise = GetComponent<XRGrabInteractable>();
        corps = GetComponent<Rigidbody>();

        // Le collider existant est déjà enregistré par l'interactable : on le redimensionne plutôt que d'en ajouter un
        float rayon = Mathf.Max(RayonPriseMin, rayonVisuel * 0.8f);
        float echelle = Mathf.Max(Mathf.Abs(transform.lossyScale.x), 1e-4f);
        Collider col = GetComponent<Collider>();
        if (col is SphereCollider sphere) { sphere.center = Vector3.zero; sphere.radius = rayon / echelle; }
        else if (col is BoxCollider boite) { boite.center = Vector3.zero; boite.size = Vector3.one * (2f * rayon / echelle); }
        else if (col == null) Debug.LogWarning($"[AtomeVR] {name} n'a pas de collider : il ne pourra pas être attrapé.");

        if (corps != null)
        {
            corps.useGravity = false;
            corps.drag = 2f;
            corps.angularDrag = 5f;
            corps.velocity = Vector3.zero;
            corps.angularVelocity = Vector3.zero;
        }

        if (prise != null)
        {
            prise.throwOnDetach = false;   // sans gravité ni frottement, un atome lancé partait à l'infini
            prise.selectExited.RemoveListener(AuLacher);
            prise.selectExited.AddListener(AuLacher);
        }
    }

    // Appelé après que l'XR Interaction Toolkit a restauré l'état physique d'avant la prise
    void AuLacher(SelectExitEventArgs args)
    {
        if (corps == null) return;
        // Lâché dans la corbeille : l'atome est retiré
        if (Corbeille.Contient(transform.position)) { Corbeille.Jeter(gameObject); return; }
        bool fige = EstLie();
        corps.isKinematic = fige;
        corps.constraints = fige ? RigidbodyConstraints.FreezeAll : RigidbodyConstraints.None;
        if (!fige)
        {
            corps.velocity = Vector3.zero;
            corps.angularVelocity = Vector3.zero;
        }
        if (!fige) TesterRetour();
    }

    // ---------- Retour à sa place ----------

    /// <summary>Endroit où l'atome est apparu (posé par AtomManager).</summary>
    [System.NonSerialized] public Vector3? Origine;

    const float DistanceRetourVisualisation = 0.6f;   // m : en visualisation, au-delà l'atome revient se montrer
    const float DistancePerdu = 5f;                    // m : dans tous les modes, un atome lancé trop loin revient
    const float DureeRetour = 0.6f;

    /// <summary>Vrai pendant que l'atome revient à sa place (pour les tests).</summary>
    public bool EnRetour { get; private set; }

    void TesterRetour()
    {
        if (!Origine.HasValue) return;
        float d = Vector3.Distance(transform.position, Origine.Value);
        bool visualisation = MenuManager.Instance != null && MenuManager.Instance.GetCurrentMode() == MenuManager.EAppMode.AtomVisualization;
        bool perdu = d > DistancePerdu || transform.position.y < 0.05f;   // trop loin, ou passé sous le sol
        if ((visualisation && d > DistanceRetourVisualisation) || perdu)
            StartCoroutine(Revenir());
    }

    System.Collections.IEnumerator Revenir()
    {
        EnRetour = true;
        Vector3 depart = transform.position;
        for (float t = 0f; t < DureeRetour; t += Time.deltaTime)
        {
            if (EstTenu) { EnRetour = false; yield break; }   // repris en main : on le laisse
            transform.position = Vector3.Lerp(depart, Origine.Value, Mathf.SmoothStep(0f, 1f, t / DureeRetour));
            if (corps != null && !corps.isKinematic) { corps.velocity = Vector3.zero; corps.angularVelocity = Vector3.zero; }
            yield return null;
        }
        transform.position = Origine.Value;
        EnRetour = false;
    }

    // Un atome lié reste figé (comme le fait CovalentBondSystem) ; une liaison rompue pendant la prise le libère
    bool EstLie()
    {
        var covalent = GetComponent<AtomController>();
        if (covalent != null && covalent.enabled) return covalent.liaisonsActives > 0;
        return corps.isKinematic && corps.constraints == RigidbodyConstraints.FreezeAll;
    }

    void OnDestroy()
    {
        if (prise != null) prise.selectExited.RemoveListener(AuLacher);
    }

    // ---------- 4. Chimie ----------

    void ConfigurerChimie(MenuManager.EBondType type)
    {
        var clic = GetComponent<AtomClickable>();
        string nomElement = clic != null ? clic.elementName : name;
        // Toutes les données chimiques viennent de la fiche unique des éléments
        // (les prefabs ont des valeurs fausses : symbole du niobium "Ni", valence du fer 3…)
        ElementChimique element = ElementsChimiques.Trouver(nomElement);
        if (element == null)
        {
            Debug.LogWarning($"[AtomeVR] '{nomElement}' est absent de la fiche des éléments : pas de chimie pour cet atome.");
            return;
        }

        switch (type)
        {
            case MenuManager.EBondType.Covalent:
            case MenuManager.EBondType.Hydrogen:   // on construit d'abord les molécules (covalentes), puis on les approche
            case MenuManager.EBondType.Reaction:   // idem : les réactifs sont des molécules covalentes
                Retirer<IonAtomController>();
                if (GetComponent<AtomController>() == null)
                {
                    var c = gameObject.AddComponent<AtomController>();
                    c.valence = Mathf.Max(1, element.ValenceCovalente);
                }
                break;

            case MenuManager.EBondType.Ionic:
                Retirer<AtomController>();
                if (GetComponent<IonAtomController>() == null)
                {
                    if (!element.Ionique)
                    {
                        Debug.LogWarning($"[AtomeVR] {element.Nom} ne forme pas d'ion dans le jeu : il ne participera pas aux liaisons ioniques.");
                        break;
                    }
                    var ion = gameObject.AddComponent<IonAtomController>();
                    ion.elementName = nomElement;
                    ion.elementSymbol = element.Symbole;
                    ion.electronegativity = element.Electronegativite;
                    ion.electronsValence = element.ElectronsValence > 0 ? element.ElectronsValence : 2;
                    ion.chargesStables = element.Charges;
                    ion.rayonAtomique = element.RayonAtomique;
                    ion.rayonIonique = element.RayonIonique;
                }
                break;

        }
        AjouterIndicateur();
    }

    // Indicateur « liaisons possibles / électrons à céder » sous l'atome
    void AjouterIndicateur()
    {
        if (GetComponent<IndicateurValence>() == null) gameObject.AddComponent<IndicateurValence>();
    }

    void Retirer<T>() where T : MonoBehaviour
    {
        var comp = GetComponent<T>();
        if (comp == null) return;
        comp.enabled = false;   // Destroy n'agit qu'en fin d'image : on le neutralise tout de suite
        Destroy(comp);
    }
}
