using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Corbeille du mode liaison : on y lâche un atome dont on ne veut plus, il disparaît (ses liaisons se défont).
/// Visible seulement en mode liaison (et en défi). C'est une vraie poubelle de bureau : le modèle des poubelles du labo,
/// en rouge et un peu plus grande pour qu'on la distingue du décor, posée au sol à un endroit libre, à côté des atomes.
/// Elle a une boîte de collision et se déplace à la main (elle reste debout) ; une fois déplacée, elle garde sa place.
/// </summary>
public class Corbeille : MonoBehaviour
{
    const float Hauteur = 0.45f;     // m : corbeille posée au sol, ouverture à 45 cm
    const float HauteurPose = Hauteur / 2f; // m : centre de la corbeille au-dessus du sol
    const float MargeLacher = 0.35f; // m : on peut lâcher l'atome jusqu'à 35 cm au-dessus de l'ouverture
    static readonly Color Rouge = new Color(0.62f, 0.11f, 0.10f);

    static Corbeille instance;
    float rayon = 0.22f;             // m, d'après le modèle
    Rigidbody corps;
    Transform etiquette;
    bool deplacee;                   // le joueur l'a posée ailleurs : on ne la replace plus

    public static bool Visible => instance != null && instance.gameObject.activeSelf;
    public static Vector3 Position => instance != null ? instance.transform.position : Vector3.zero;
    /// <summary>La corbeille (pour les tests).</summary>
    public static Corbeille Instance => instance;

    /// <summary>Montre la corbeille à côté de la zone des atomes (ou là où le joueur l'a laissée).</summary>
    public static void Montrer(Transform pointApparition)
    {
        if (pointApparition == null) return;
        if (instance == null) instance = Construire();
        if (!instance.deplacee || instance.transform.position.y < -1f) instance.Placer(pointApparition);
        instance.gameObject.SetActive(true);
    }

    public static void Masquer()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    /// <summary>Vrai si ce point est dans la corbeille (un peu au-dessus compte aussi : on lâche par le haut).</summary>
    public static bool Contient(Vector3 p)
    {
        if (!Visible) return false;
        Vector3 c = instance.transform.position;
        Vector2 horizontal = new Vector2(p.x - c.x, p.z - c.z);
        return horizontal.magnitude < instance.rayon + 0.08f && p.y > c.y - Hauteur / 2f - 0.05f && p.y < c.y + Hauteur / 2f + MargeLacher;
    }

    /// <summary>Jette l'atome : il est retiré de la scène (les systèmes de liaison défont ses liaisons).</summary>
    public static void Jeter(GameObject atome)
    {
        var am = FindObjectOfType<AtomManager>();
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Rupture, atome.transform.position, atome);
        // Mode Réactions : on manipule des molécules entières, c'est toute la molécule qui part à la corbeille
        var cov = ReactionsChimiques.ModeActif ? FindObjectOfType<CovalentBondSystem>() : null;
        var molecule = cov != null && atome.GetComponent<AtomController>() != null ? cov.MoleculeDe(atome.GetComponent<AtomController>()) : null;
        if (molecule != null && am != null)
        {
            foreach (var a in molecule.atoms.Where(a => a != null && a.gameObject != atome).Select(a => a.gameObject).ToList())
                am.RemoveAtom(a);
        }
        if (am != null && am.GetActiveAtoms().Contains(atome)) am.RemoveAtom(atome);
        else Destroy(atome);
        Debug.Log($"[Corbeille] {atome.name} jeté.");
    }

    static Corbeille Construire()
    {
        var go = new GameObject("Corbeille");
        var c = go.AddComponent<Corbeille>();
        var modele = new GameObject("Modele").transform;
        modele.SetParent(go.transform, false);
        Vector3 taille = ConstruireModele(modele) ?? ConstruireCylindre(modele);
        c.rayon = Mathf.Max(taille.x, taille.z) / 2f;
        foreach (var r in modele.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Boîte de collision : posée sur le sol, heurte les meubles, se prend à la main
        var boite = go.AddComponent<BoxCollider>();
        boite.size = taille;
        c.corps = go.AddComponent<Rigidbody>();
        c.corps.mass = 2f;
        c.corps.drag = 0.5f;
        c.corps.angularDrag = 2f;
        c.corps.interpolation = RigidbodyInterpolation.Interpolate;
        c.corps.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;   // reste debout
        var prise = go.AddComponent<XRGrabInteractable>();
        prise.movementType = XRBaseInteractable.MovementType.VelocityTracking;   // bloquée par les meubles et les murs
        prise.useDynamicAttach = true;   // on la prend là où on la touche
        prise.throwOnDetach = false;
        prise.selectExited.AddListener(_ => c.PoseeParLeJoueur());

        var etiquette = EtiquetteChimie.CreerAvecFond("EtiquetteCorbeille", 0);
        etiquette.fontSize = 0.4f;
        etiquette.text = "<b>Corbeille</b>\n<size=70%>lâche ici un atome à retirer</size>";
        etiquette.transform.SetParent(go.transform, false);
        etiquette.transform.localPosition = Vector3.up * (taille.y / 2f + 0.05f);
        c.etiquette = etiquette.transform;
        return c;
    }

    /// <summary>
    /// Copie le modèle des poubelles du labo (meshes partagés, pas de copie en mémoire), en rouge, à la hauteur voulue,
    /// centré sur l'objet. Renvoie sa taille, ou null si le labo n'en contient pas.
    /// </summary>
    static Vector3? ConstruireModele(Transform modele)
    {
        var pieces = FindObjectsOfType<MeshFilter>().Where(f => f.sharedMesh != null && f.name.StartsWith("Fusion_Poubelle_1_")).ToList();
        if (pieces.Count == 0)   // scène non allégée : les pièces d'origine
            pieces = FindObjectsOfType<MeshFilter>().Where(f => f.sharedMesh != null && f.name.StartsWith("Office_Bin_Team3_Sanchez_Office_Bin")).ToList();
        if (pieces.Count == 0) return null;
        // Les pièces d'une seule poubelle : celles proches de la première
        Vector3 centre0 = pieces[0].GetComponent<Renderer>().bounds.center;
        pieces = pieces.Where(f => Vector3.Distance(f.GetComponent<Renderer>().bounds.center, centre0) < 0.3f).ToList();
        Bounds b = pieces[0].GetComponent<Renderer>().bounds;
        foreach (var f in pieces) b.Encapsulate(f.GetComponent<Renderer>().bounds);
        float echelle = Hauteur / Mathf.Max(0.01f, b.size.y);
        foreach (var f in pieces)
        {
            var piece = new GameObject(f.name.Replace("Fusion_Poubelle_1_", "")).transform;
            piece.SetParent(modele, false);
            piece.localPosition = (f.transform.position - b.center) * echelle;
            piece.localRotation = f.transform.rotation;
            piece.localScale = f.transform.lossyScale * echelle;
            piece.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            var mats = f.GetComponent<Renderer>().sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && !mats[i].name.Contains("Frame")) mats[i] = Teinte(mats[i]);   // le tissu en rouge, le cerclage reste gris
            piece.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }
        return b.size * echelle;
    }

    static Material teinte;

    // Le tissu d'origine est presque noir : une teinte ne se verrait pas, on prend un rouge uni
    static Material Teinte(Material source)
    {
        if (teinte != null) return teinte;
        teinte = new Material(source) { name = "CorbeilleRouge" };
        if (teinte.HasProperty("_BaseMap")) teinte.SetTexture("_BaseMap", null);
        if (teinte.HasProperty("_BaseColor")) teinte.SetColor("_BaseColor", Rouge);
        teinte.color = Rouge;
        if (teinte.HasProperty("_Smoothness")) teinte.SetFloat("_Smoothness", 0.25f);
        return teinte;
    }

    // Si le labo n'a pas de poubelle : un cylindre rouge à l'ouverture noire
    static Vector3 ConstruireCylindre(Transform modele)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(lit) { color = Rouge };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Rouge);
        var fond = new Material(lit) { color = new Color(0.08f, 0.08f, 0.09f) };
        if (fond.HasProperty("_BaseColor")) fond.SetColor("_BaseColor", fond.color);
        const float r = 0.22f;
        var cuve = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        cuve.name = "Cuve";
        DestroyImmediate(cuve.GetComponent<Collider>());
        cuve.GetComponent<Renderer>().sharedMaterial = mat;
        cuve.SetParent(modele, false);
        cuve.localScale = new Vector3(r * 2f, Hauteur / 2f, r * 2f);
        var ouverture = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        ouverture.name = "Ouverture";
        DestroyImmediate(ouverture.GetComponent<Collider>());
        ouverture.GetComponent<Renderer>().sharedMaterial = fond;
        ouverture.SetParent(modele, false);
        ouverture.localScale = new Vector3(r * 1.8f, 0.005f, r * 1.8f);
        ouverture.localPosition = Vector3.up * (Hauteur / 2f + 0.002f);
        return new Vector3(r * 2f, Hauteur, r * 2f);
    }

    /// <summary>Lâchée par le joueur : elle reste désormais à cet endroit.</summary>
    public void PoseeParLeJoueur() => deplacee = true;

    void Update()
    {
        if (etiquette != null) EtiquetteChimie.TournerVersJoueur(etiquette);
    }

    // Sur le côté de la zone des atomes (au-delà de la dernière colonne), à un endroit sans meuble
    void Placer(Transform sp)
    {
        var essais = new[]
        {
            sp.position + sp.right * 2.7f + sp.forward * 0.6f,
            sp.position - sp.right * 2.7f + sp.forward * 0.6f,
            sp.position + sp.right * 2.7f + sp.forward * 1.4f,
            sp.position - sp.right * 2.7f + sp.forward * 1.4f,
            sp.position + sp.right * 3.4f + sp.forward * 0.6f,
            sp.position - sp.right * 3.4f + sp.forward * 0.6f,
            sp.position + sp.right * 2.0f + sp.forward * 2.0f,
            sp.position - sp.right * 2.0f + sp.forward * 2.0f,
            sp.position + sp.forward * 2.0f,
        };
        Vector3 choisi = essais[0];
        foreach (var p in essais)
        {
            // Toute la colonne, du sol au haut de la corbeille, doit être libre (pas de chaise ni de bureau dessous)
            float haut = HauteurPose + Hauteur / 2f;
            var centre = new Vector3(p.x, (haut + 0.05f) / 2f, p.z);
            bool encombre = Physics.OverlapBox(centre, new Vector3(rayon, (haut - 0.05f) / 2f, rayon), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Any(col => col.GetComponentInParent<AtomeVR>() == null && col.attachedRigidbody != corps);
            if (!encombre) { choisi = p; break; }
        }
        transform.SetPositionAndRotation(new Vector3(choisi.x, HauteurPose, choisi.z), Quaternion.identity);
        if (corps != null)
        {
            corps.position = transform.position;
            corps.rotation = Quaternion.identity;
            corps.velocity = Vector3.zero;
            corps.angularVelocity = Vector3.zero;
        }
    }
}
