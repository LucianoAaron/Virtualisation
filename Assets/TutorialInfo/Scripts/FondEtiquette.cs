using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Cartouche sombre derrière un texte flottant (bannière de défi, équation, nom de molécule…) : sans lui, le texte
/// blanc se confondait avec le tableau périodique coloré et le mur. Le cartouche suit la taille du texte.
/// Tous les cartouches sont aussi rangés pour ne pas se chevaucher à l'écran : quand deux étiquettes se recouvrent,
/// la moins importante monte juste au-dessus de l'autre (sans toucher à la position voulue par son propriétaire).
/// </summary>
[DefaultExecutionOrder(1000)]   // après tous ceux qui placent les étiquettes (Update et LateUpdate)
public class FondEtiquette : MonoBehaviour
{
    static readonly Color Couleur = new Color(0.05f, 0.07f, 0.10f);
    const float MargeX = 0.35f, MargeY = 0.18f;   // en hauteurs de police
    static Material materiau;
    static readonly List<FondEtiquette> toutes = new List<FondEtiquette>();
    static int derniereImage = -1;

    /// <summary>Plus la priorité est haute, moins l'étiquette bouge (bannière 3, réaction 2, molécule 1, indicateur 0).</summary>
    public int priorite = 1;

    TextMeshPro texte;
    Transform fond;
    MeshRenderer renduTexte, renduFond;   // gardés : GetComponent à chaque image coûtait sur le Quest
    float distanceCamera;
    Vector3 positionVoulue, positionAjustee;
    bool ajustee;

    public static IReadOnlyList<FondEtiquette> Toutes => toutes;

    /// <summary>Étiquette affichée en ce moment (texte non vide, visible).</summary>
    public bool Visible => texte != null && isActiveAndEnabled && texte.enabled && renduTexte != null && renduTexte.enabled &&
                           !string.IsNullOrEmpty(texte.text) && fond != null && fond.gameObject.activeSelf;

    /// <summary>Emprise du cartouche dans le monde.</summary>
    public Bounds Emprise => renduFond != null ? renduFond.bounds : new Bounds(transform.position, Vector3.zero);
    /// <summary>Décalage appliqué pour éviter une autre étiquette (m), pour les tests.</summary>
    public float Decalage => ajustee ? Vector3.Distance(transform.TransformVector(positionAjustee - positionVoulue), Vector3.zero) : 0f;

    public static FondEtiquette Ajouter(TextMeshPro t, int priorite = 1)
    {
        var f = t.GetComponent<FondEtiquette>() ?? t.gameObject.AddComponent<FondEtiquette>();
        f.priorite = priorite;
        return f;
    }

    void Awake()
    {
        texte = GetComponent<TextMeshPro>();
        renduTexte = GetComponent<MeshRenderer>();
        if (materiau == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            materiau = new Material(shader) { name = "FondEtiquette", color = Couleur };
            if (materiau.HasProperty("_BaseColor")) materiau.SetColor("_BaseColor", Couleur);
        }
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Fond";
        DestroyImmediate(q.GetComponent<Collider>());   // tout de suite : sous un objet physique (corbeille), un collider non convexe est refusé
        q.transform.SetParent(transform, false);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = materiau;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        fond = q.transform;
        renduFond = r;
    }

    void OnEnable() { if (!toutes.Contains(this)) toutes.Add(this); }
    void OnDisable() { toutes.Remove(this); }

    void LateUpdate()
    {
        AjusterFond();
        if (derniereImage != Time.frameCount) { derniereImage = Time.frameCount; RangerToutes(); }
    }

    void AjusterFond()
    {
        if (texte == null || fond == null) return;
        var rendu = renduTexte;
        bool montrer = !string.IsNullOrEmpty(texte.text) && texte.enabled;
        if (fond.gameObject.activeSelf != montrer) fond.gameObject.SetActive(montrer);
        if (!montrer) return;
        // Le cartouche suit l'état du texte (caché pendant une pause : renderer désactivé)
        if (rendu != null && renduFond.enabled != rendu.enabled) renduFond.enabled = rendu.enabled;
        if (texte.havePropertiesChanged) texte.ForceMeshUpdate();   // sinon textBounds a une image de retard
        var b = texte.textBounds;   // repère local du texte
        if (b.size.x <= 0f || b.size.y <= 0f) { fond.gameObject.SetActive(false); return; }
        float m = texte.fontSize * 0.1f;   // 1 unité de police ≈ 0,1 m de hauteur de ligne
        fond.localPosition = new Vector3(b.center.x, b.center.y, 0.004f);   // juste derrière le texte
        fond.localScale = new Vector3(b.size.x + 2f * MargeX * m, b.size.y + 2f * MargeY * m, 1f);
    }

    /// <summary>Une fois par image : les étiquettes qui se recouvrent à l'écran sont montées l'une au-dessus de l'autre.</summary>
    static void RangerToutes()
    {
        var cam = Camera.main;
        if (cam == null) return;
        // Position voulue par le propriétaire (en local : l'étiquette peut suivre un atome qui bouge) ;
        // il a pu la changer depuis notre dernier ajustement
        foreach (var f in toutes)
        {
            if (f == null) continue;
            var t = f.transform;
            if (!f.ajustee || (t.localPosition - f.positionAjustee).sqrMagnitude > 1e-10f) f.positionVoulue = t.localPosition;
            t.localPosition = f.positionVoulue;
            f.ajustee = false;
        }
        // Listes réutilisées d'une image à l'autre (pas d'allocation) ; priorité décroissante, puis les plus proches d'abord
        visibles.Clear();
        placees.Clear();
        Vector3 oeil = cam.transform.position;
        foreach (var f in toutes)
            if (f != null && f.Visible) { f.distanceCamera = Vector3.Distance(oeil, f.transform.position); visibles.Add(f); }
        visibles.Sort(ParOrdre);
        foreach (var f in visibles)
        {
            f.AjusterFond();
            Rect r = Ecran(cam, f.Emprise, out float profondeur);
            if (profondeur <= 0.1f) continue;
            float monte = 0f;   // en pixels
            for (int essai = 0; essai < 8; essai++)
            {
                float plusHaut = float.MinValue;
                foreach (var p in placees) if (p.Overlaps(r)) plusHaut = Mathf.Max(plusHaut, p.yMax);
                if (plusHaut == float.MinValue) break;
                float dy = plusHaut - r.yMin + r.height * 0.12f;   // juste au-dessus, petit écart
                r.y += dy;
                monte += dy;
            }
            if (monte > 0f)
            {
                // Pixels → mètres avec la vraie projection de la caméra (en VR, elle ne suit pas fieldOfView)
                Vector3 c = cam.WorldToScreenPoint(f.Emprise.center);
                f.transform.position += cam.ScreenToWorldPoint(new Vector3(c.x, c.y + monte, c.z)) - cam.ScreenToWorldPoint(c);
                f.AjusterFond();
            }
            f.positionAjustee = f.transform.localPosition;
            f.ajustee = true;
            placees.Add(r);
        }
    }

    static readonly List<FondEtiquette> visibles = new List<FondEtiquette>();
    static readonly List<Rect> placees = new List<Rect>();
    static readonly System.Comparison<FondEtiquette> ParOrdre = (a, b) =>
        a.priorite != b.priorite ? b.priorite.CompareTo(a.priorite) : a.distanceCamera.CompareTo(b.distanceCamera);

    /// <summary>Emprise du cartouche à l'écran (pour les tests).</summary>
    public Rect RectEcran(Camera cam) => Ecran(cam, Emprise, out _);

    static Rect Ecran(Camera cam, Bounds b, out float profondeur)
    {
        profondeur = Vector3.Dot(b.center - cam.transform.position, cam.transform.forward);
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 coin = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 p = cam.WorldToScreenPoint(coin);
            xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
            yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
        }
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    /// <summary>Étiquettes visibles, comme zones que les panneaux d'explication ne doivent pas couvrir.</summary>
    public static IEnumerable<(Vector3 centre, float rayon, float poids)> Zones()
    {
        foreach (var f in toutes)
        {
            if (f == null || !f.Visible) continue;
            var b = f.Emprise;
            yield return (b.center, Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * 0.8f, f.priorite >= 2 ? 1f : 0.4f);
        }
    }
}
