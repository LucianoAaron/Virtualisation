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

    public static AtomeVR Preparer(GameObject atome, MenuManager.EAppMode mode, MenuManager.EBondType typeLiaison)
    {
        AtomeVR vr = atome.GetComponent<AtomeVR>();
        if (vr == null) vr = atome.AddComponent<AtomeVR>();
        float rayonVisuel = vr.NormaliserVisuel();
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
        bool fige = EstLie();
        corps.isKinematic = fige;
        corps.constraints = fige ? RigidbodyConstraints.FreezeAll : RigidbodyConstraints.None;
        if (!fige)
        {
            corps.velocity = Vector3.zero;
            corps.angularVelocity = Vector3.zero;
        }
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
        var atome = GetComponent<Atom>();
        string nomElement = clic != null ? clic.elementName : name;

        switch (type)
        {
            case MenuManager.EBondType.Covalent:
                Retirer<IonAtomController>();
                if (GetComponent<AtomController>() == null)
                {
                    var c = gameObject.AddComponent<AtomController>();
                    c.valence = atome != null && atome.maxBonds > 0 ? atome.maxBonds : 1;
                }
                break;

            case MenuManager.EBondType.Ionic:
                Retirer<AtomController>();
                var ion = GetComponent<IonAtomController>();
                if (ion == null)
                {
                    if (!DonneesIoniques.TryGetValue(nomElement, out var d))
                    {
                        Debug.LogWarning($"[AtomeVR] Pas de données ioniques pour '{nomElement}' : il ne participera pas aux liaisons ioniques.");
                        break;
                    }
                    ion = gameObject.AddComponent<IonAtomController>();
                    ion.elementName = nomElement;
                    ion.elementSymbol = d.symbole;
                    ion.electronegativity = d.electronegativite;
                    ion.electronsValence = d.valence;
                    ion.chargesStables = d.charges;
                    ion.rayonAtomique = d.rayonAtomique;
                    ion.rayonIonique = d.rayonIonique;
                }
                break;

            case MenuManager.EBondType.Hydrogen:
                Debug.LogWarning("[AtomeVR] Les liaisons hydrogène n'ont pas encore de système dans la scène.");
                break;
        }
    }

    void Retirer<T>() where T : MonoBehaviour
    {
        var comp = GetComponent<T>();
        if (comp == null) return;
        comp.enabled = false;   // Destroy n'agit qu'en fin d'image : on le neutralise tout de suite
        Destroy(comp);
    }

    // Électronégativité de Pauling, électrons de valence, charges stables, rayons atomique/ionique (pm).
    // Seul le rapport des rayons compte (changement de taille à l'ionisation).
    struct Ionique
    {
        public string symbole; public float electronegativite; public int valence; public int[] charges;
        public float rayonAtomique, rayonIonique;
        public Ionique(string s, float e, int v, int[] c, float ra, float ri)
        { symbole = s; electronegativite = e; valence = v; charges = c; rayonAtomique = ra; rayonIonique = ri; }
    }

    static readonly Dictionary<string, Ionique> DonneesIoniques = new Dictionary<string, Ionique>
    {
        { "Lithium",   new Ionique("Li", 0.98f, 1, new[] { 1 },  152, 76) },
        { "Sodium",    new Ionique("Na", 0.93f, 1, new[] { 1 },  186, 102) },
        { "Potassium", new Ionique("K",  0.82f, 1, new[] { 1 },  227, 138) },
        { "Magnesium", new Ionique("Mg", 1.31f, 2, new[] { 2 },  160, 72) },
        { "Calcium",   new Ionique("Ca", 1.00f, 2, new[] { 2 },  197, 100) },
        { "Aluminium", new Ionique("Al", 1.61f, 3, new[] { 3 },  143, 54) },
        { "Zinc",      new Ionique("Zn", 1.65f, 2, new[] { 2 },  134, 74) },
        { "Fer",       new Ionique("Fe", 1.83f, 2, new[] { 2, 3 }, 126, 78) },
        { "Cuivre",    new Ionique("Cu", 1.90f, 1, new[] { 2, 1 }, 128, 73) },
        { "Plomb",     new Ionique("Pb", 2.33f, 4, new[] { 2 },  175, 119) },
        { "Fluor",     new Ionique("F",  3.98f, 7, new[] { -1 }, 64, 133) },
        { "Chlore",    new Ionique("Cl", 3.16f, 7, new[] { -1 }, 99, 181) },
        { "Brome",     new Ionique("Br", 2.96f, 7, new[] { -1 }, 114, 196) },
        { "Iode",      new Ionique("I",  2.66f, 7, new[] { -1 }, 133, 220) },
        { "Oxygen",    new Ionique("O",  3.44f, 6, new[] { -2 }, 66, 140) },
        { "Soufre",    new Ionique("S",  2.58f, 6, new[] { -2 }, 104, 184) },
    };
}
