using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Corbeille du mode liaison : on y lâche un atome dont on ne veut plus, il disparaît (ses liaisons se défont).
/// Visible seulement en mode liaison (et en défi), à côté de la zone où apparaissent les atomes,
/// posée au sol comme une vraie poubelle, à un endroit libre de tout meuble.
/// </summary>
public class Corbeille : MonoBehaviour
{
    const float Rayon = 0.22f;       // m
    const float Hauteur = 0.45f;     // m : corbeille posée au sol, ouverture à 45 cm
    const float HauteurPose = Hauteur / 2f; // m : centre de la corbeille au-dessus du sol
    const float MargeLacher = 0.35f; // m : on peut lâcher l'atome jusqu'à 35 cm au-dessus de l'ouverture

    static Corbeille instance;
    Transform cuve;

    public static bool Visible => instance != null && instance.gameObject.activeSelf;
    public static Vector3 Position => instance != null ? instance.transform.position : Vector3.zero;

    /// <summary>Montre la corbeille à côté de la zone des atomes.</summary>
    public static void Montrer(Transform pointApparition)
    {
        if (pointApparition == null) return;
        if (instance == null) instance = Construire();
        instance.Placer(pointApparition);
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
        return horizontal.magnitude < Rayon + 0.08f && p.y > c.y - Hauteur / 2f - 0.05f && p.y < c.y + Hauteur / 2f + MargeLacher;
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
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(lit) { color = new Color(0.55f, 0.12f, 0.12f) };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mat.color);
        var fond = new Material(lit) { color = new Color(0.08f, 0.08f, 0.09f) };
        if (fond.HasProperty("_BaseColor")) fond.SetColor("_BaseColor", fond.color);

        // Cuve : un cylindre rouge sombre, ouverture noire sur le dessus (sans collider : ne gêne ni la main ni les rayons)
        c.cuve = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        c.cuve.name = "Cuve";
        DestroyImmediate(c.cuve.GetComponent<Collider>());
        c.cuve.GetComponent<Renderer>().sharedMaterial = mat;
        c.cuve.SetParent(go.transform, false);
        c.cuve.localScale = new Vector3(Rayon * 2f, Hauteur / 2f, Rayon * 2f);
        var ouverture = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
        ouverture.name = "Ouverture";
        DestroyImmediate(ouverture.GetComponent<Collider>());
        ouverture.GetComponent<Renderer>().sharedMaterial = fond;
        ouverture.SetParent(go.transform, false);
        ouverture.localScale = new Vector3(Rayon * 1.8f, 0.005f, Rayon * 1.8f);
        ouverture.localPosition = Vector3.up * (Hauteur / 2f + 0.002f);

        var etiquette = EtiquetteChimie.CreerAvecFond("EtiquetteCorbeille", 0);
        etiquette.fontSize = 0.4f;
        etiquette.text = "<b>Corbeille</b>\n<size=70%>lâche ici un atome à retirer</size>";
        etiquette.transform.SetParent(go.transform, false);
        etiquette.transform.localPosition = Vector3.up * (Hauteur / 2f + 0.05f);
        return c;
    }

    Transform etiquette;

    void Update()
    {
        if (etiquette == null) etiquette = transform.Find("EtiquetteCorbeille");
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
            bool encombre = Physics.OverlapBox(centre, new Vector3(Rayon, (haut - 0.05f) / 2f, Rayon), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Any(col => col.GetComponentInParent<AtomeVR>() == null);
            if (!encombre) { choisi = p; break; }
        }
        transform.position = new Vector3(choisi.x, HauteurPose, choisi.z);
    }
}
