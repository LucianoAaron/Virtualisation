using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Panneau d'information flottant (fiche d'identité d'un élément, explication d'une liaison) :
/// fond sombre, bandeau de couleur, grand repère à gauche (symbole, formule), titre, sous-titre et texte.
/// Se place tout seul à côté de ce qu'il décrit : jamais dans un mur ou un meuble, le moins possible devant
/// le tableau périodique vu des yeux du joueur, puis le plus près possible ; tourné vers le joueur.
/// </summary>
public class PanneauFlottant : MonoBehaviour
{
    const float Marge = 0.03f;
    const float HauteurEntete = 0.15f;
    const float EcartCible = 0.14f;     // m entre le bord de ce qui est décrit et le panneau
    const float HauteurMinBas = 0.75f;  // m au-dessus du sol : le panneau ne descend pas plus bas

    float largeur;
    Transform fond, bandeau;
    Material matBandeau;
    TextMeshPro grand, titre, sousTitre, corps;

    public float Hauteur { get; private set; }
    /// <summary>Échelle du panneau entier (texte compris) : plus petit quand il est près du joueur.</summary>
    public float Echelle { get => transform.localScale.x; set => transform.localScale = Vector3.one * value; }
    public float Largeur => largeur;
    /// <summary>Part du panneau qui masque le tableau périodique, vue des yeux du joueur (0 à 1).</summary>
    public float DernierRecouvrement { get; private set; }

    static Bounds? empriseTableau;

    // ---------- Construction ----------

    public static PanneauFlottant Creer(string nom, float largeur, float tailleCorps)
    {
        var go = new GameObject(nom);
        var p = go.AddComponent<PanneauFlottant>();
        p.largeur = largeur;
        var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        p.fond = Plaque("Fond", go.transform, new Material(lit), new Color(0.07f, 0.09f, 0.13f));
        p.matBandeau = new Material(lit);
        p.bandeau = Plaque("Bandeau", go.transform, p.matBandeau, Color.white);
        p.grand = Texte("Symbole", go.transform, 1.1f, TextAlignmentOptions.Center, FontStyles.Bold);
        p.grand.enableWordWrapping = false;
        p.grand.enableAutoSizing = true; p.grand.fontSizeMin = 0.4f; p.grand.fontSizeMax = 1.1f;   // « Mg²⁺ Cl⁻ » tient dans sa colonne
        p.titre = Texte("Nom", go.transform, 0.55f, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
        p.titre.enableWordWrapping = false;
        p.titre.enableAutoSizing = true; p.titre.fontSizeMin = 0.35f; p.titre.fontSizeMax = 0.55f;
        p.sousTitre = Texte("Identite", go.transform, 0.34f, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        p.corps = Texte("Corps", go.transform, tailleCorps, TextAlignmentOptions.TopLeft, FontStyles.Normal);
        p.corps.lineSpacing = 12f;
        return p;
    }

    static Transform Plaque(string nom, Transform parent, Material mat, Color couleur)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = nom;
        DestroyImmediate(q.GetComponent<Collider>());   // ne doit gêner ni les rayons des manettes, ni le placement
        q.transform.SetParent(parent, false);
        mat.SetColor("_BaseColor", couleur);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
        mat.color = couleur;
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q.transform;
    }

    static TextMeshPro Texte(string nom, Transform parent, float taille, TextAlignmentOptions alignement, FontStyles style)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshPro>();
        t.fontSize = taille;
        t.alignment = alignement;
        t.fontStyle = style;
        t.enableWordWrapping = true;
        t.color = Color.white;
        t.rectTransform.pivot = new Vector2(0f, 1f);   // coin haut gauche : placement simple
        return t;
    }

    /// <summary>Un mur ou un meuble occupe cette place (les boutons du panneau lui-même ne comptent pas).</summary>
    bool Bloque(Vector3 pos, Vector3 demi, Quaternion rot) =>
        Physics.OverlapBox(pos, demi, rot, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(transform));

    // ---------- Contenu et mise en page ----------

    /// <summary>Remplit le panneau et recalcule sa hauteur. Le grand repère s'élargit selon son texte.</summary>
    public void Remplir(Color couleur, string texteGrand, string texteTitre, string texteSousTitre, string texteCorps)
    {
        matBandeau.SetColor("_BaseColor", couleur);
        matBandeau.color = couleur;
        grand.text = texteGrand;
        grand.color = couleur;
        titre.text = texteTitre;
        sousTitre.text = texteSousTitre;
        corps.text = texteCorps;

        // Unités : mètres. Le texte avance vers le joueur de 2 mm pour ne pas clignoter avec le fond.
        float largeurTexte = largeur - 2f * Marge;
        grand.enableAutoSizing = false; grand.fontSize = 1.1f;
        float colGrand = Mathf.Clamp(grand.GetPreferredValues(texteGrand).x + 0.03f, 0.15f, largeurTexte * 0.4f);
        grand.enableAutoSizing = true;
        grand.rectTransform.sizeDelta = new Vector2(colGrand, HauteurEntete);
        titre.rectTransform.sizeDelta = new Vector2(largeurTexte - colGrand - 0.01f, 0.08f);
        sousTitre.rectTransform.sizeDelta = new Vector2(largeurTexte - colGrand - 0.01f, 0.06f);
        float hauteurCorps = corps.GetPreferredValues(texteCorps, largeurTexte, 0f).y;
        Hauteur = Marge + HauteurEntete + 0.02f + hauteurCorps + Marge;

        float gauche = -largeur / 2f + Marge, haut = Hauteur / 2f;
        const float z = -0.002f;
        grand.transform.localPosition = new Vector3(gauche, haut - Marge + 0.01f, z);
        titre.transform.localPosition = new Vector3(gauche + colGrand + 0.01f, haut - Marge, z);
        sousTitre.transform.localPosition = new Vector3(gauche + colGrand + 0.01f, haut - Marge - 0.085f, z);
        corps.transform.localPosition = new Vector3(gauche, haut - Marge - HauteurEntete - 0.02f, z);
        corps.rectTransform.sizeDelta = new Vector2(largeurTexte, hauteurCorps + 0.01f);

        fond.localScale = new Vector3(largeur, Hauteur, 1f);
        fond.localPosition = Vector3.zero;
        bandeau.localScale = new Vector3(largeur, 0.012f, 1f);
        bandeau.localPosition = new Vector3(0f, haut - 0.006f, -0.001f);
    }

    public string TexteCorps => corps.text;
    public string TexteTitre => titre.text;

    // ---------- Placement ----------

    /// <summary>
    /// Essaie plusieurs emplacements à gauche et à droite de la cible (plus ou moins loin, à sa hauteur ou un peu
    /// plus bas), écarte ceux qui traversent un mur ou un meuble, et garde celui qui cache le moins le tableau
    /// périodique vu des yeux du joueur, puis le plus proche de la cible.
    /// </summary>
    public void Placer(Vector3 cible, float rayonCible)
    {
        var cam = Camera.main;
        Vector3 oeil = cam != null ? cam.transform.position : cible - Vector3.forward * 2f;
        Vector3 vers = cible - oeil;
        vers.y = 0f;
        if (vers.sqrMagnitude < 1e-4f) vers = Vector3.forward;
        vers.Normalize();
        Vector3 droite = Vector3.Cross(Vector3.up, vers);

        float l = largeur * Echelle, h = Hauteur * Echelle;   // dimensions réelles
        float ecartMin = rayonCible + EcartCible + l / 2f;
        Bounds? tableau = EmpriseTableau();

        float meilleurScore = float.MaxValue, meilleurRecouvrement = 0f;
        Vector3 meilleurePos = cible + droite * ecartMin;
        Quaternion meilleureRot = Quaternion.LookRotation(vers, Vector3.up);
        foreach (float cote in new[] { -1f, 1f })
            foreach (float ecart in new[] { 0f, 0.25f, 0.5f, 0.8f, 1.1f, 1.4f })
                foreach (float dy in new[] { 0f, -0.3f })
                {
                    Vector3 pos = cible + droite * cote * (ecartMin + ecart) - vers * 0.15f;
                    pos.y = Mathf.Max(cible.y + dy, HauteurMinBas + h / 2f);
                    Vector3 regard = pos - oeil;
                    regard.y = 0f;
                    var rot = Quaternion.LookRotation(regard.sqrMagnitude > 1e-4f ? regard : vers, Vector3.up);

                    // Dans un mur, un meuble ou un autre objet du labo : impossible
                    if (Bloque(pos, new Vector3(l / 2f, h / 2f, 0.02f), rot))
                        continue;

                    float recouvrement = tableau.HasValue ? Recouvrement(oeil, vers, pos, rot, tableau.Value) : 0f;
                    float score = recouvrement * 3f + ecart + Mathf.Abs(dy) * 0.5f;
                    if (score < meilleurScore)
                    {
                        meilleurScore = score; meilleurRecouvrement = recouvrement;
                        meilleurePos = pos; meilleureRot = rot;
                    }
                }

        transform.SetPositionAndRotation(meilleurePos, meilleureRot);
        DernierRecouvrement = meilleurRecouvrement;
    }

    /// <summary>Nombre de zones à garder visibles (atomes, emplacements…) que le panneau cache après le dernier placement.</summary>
    public float DernieresZonesCachees { get; private set; }

    /// <summary>
    /// Place le panneau comme une tablette, à environ 1,3 m des yeux — lisible même quand ce qu'il décrit est à plus
    /// de 2 m. Essaie plusieurs directions (de face, puis de plus en plus sur le côté) et plusieurs hauteurs, écarte
    /// celles qui traversent un mur, et garde celle qui ne cache, vu des yeux du joueur, ni le sujet, ni les zones
    /// à protéger (atomes, emplacements où ils apparaissent…), ni le tableau périodique ; puis la plus proche du regard.
    /// </summary>
    public void PlacerPresDuJoueur(Vector3 sujet, IReadOnlyList<(Vector3 centre, float rayon, float poids)> aProteger = null)
    {
        var cam = Camera.main;
        if (cam == null) { Placer(sujet, 0.45f); return; }
        Vector3 oeil = cam.transform.position;
        Vector3 vers = sujet - oeil;
        vers.y = 0f;
        float distance = vers.magnitude;
        if (distance < 1e-3f) { Placer(sujet, 0.45f); return; }
        vers /= distance;
        float d = Mathf.Clamp(distance * 0.7f, 0.9f, 1.3f);   // distance de lecture

        var zones = new List<(Vector3 centre, float rayon, float poids)> { (sujet, 0.2f, 1f) };
        if (aProteger != null) zones.AddRange(aProteger);
        float l = largeur * Echelle, h = Hauteur * Echelle;
        Bounds? tableau = EmpriseTableau();

        float meilleurScore = float.MaxValue, meilleurRecouvrement = 0f;
        float meilleuresCachees = 0f;
        int bloques = 0;
        Vector3 meilleurePos = oeil + vers * d + Vector3.down * 0.3f;
        Quaternion meilleureRot = Quaternion.LookRotation(vers, Vector3.up);
        foreach (float angle in new[] { 0f, -15f, 15f, -25f, 25f, -35f, 35f, -45f, 45f, -55f, 55f, -65f, 65f })
            foreach (float dy in new[] { -0.3f, -0.15f, 0f, 0.15f, 0.3f, -0.45f })
            {
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * vers;
                Vector3 pos = oeil + dir * d;
                pos.y = Mathf.Max(oeil.y + dy, HauteurMinBas + h / 2f);
                var rot = Quaternion.LookRotation(dir, Vector3.up);
                if (Bloque(pos, new Vector3(l / 2f, h / 2f, 0.02f), rot))
                {
                    bloques++;
                    continue;   // dans un mur ou un meuble
                }

                float cachees = ZonesCachees(oeil, pos, rot, zones);
                float recouvrement = tableau.HasValue ? Recouvrement(oeil, vers, pos, rot, tableau.Value) : 0f;
                // On préfère : rien d'important caché, puis le tableau libre, puis près du regard (au-delà de 40°, il
                // faudrait tourner la tête pour le trouver) et un peu sous les yeux.
                float a = Mathf.Abs(angle);
                float score = cachees * 10f + recouvrement * 3f + a / 30f + Mathf.Max(0f, a - 40f) / 5f + Mathf.Abs(dy + 0.15f) * 1.5f;
                if (score < meilleurScore)
                {
                    meilleurScore = score; meilleurRecouvrement = recouvrement; meilleuresCachees = cachees;
                    meilleurePos = pos; meilleureRot = rot;
                }
            }

        transform.SetPositionAndRotation(meilleurePos, meilleureRot);
        DernierRecouvrement = meilleurRecouvrement;
        DernieresZonesCachees = meilleuresCachees;
        if (meilleuresCachees >= 1f)
            Debug.Log($"[PanneauFlottant] {name} : aucune place ne laisse tout visible ({meilleuresCachees:0.#} zone(s) cachée(s), " +
                      $"{bloques} emplacements dans un mur ou un meuble, panneau {l:0.00} × {h:0.00} m)");
    }

    /// <summary>Recompte, pour la position actuelle du panneau, les zones importantes (poids 1) qu'il cache vu de la caméra (pour les tests).</summary>
    public int CompterZonesCachees(IEnumerable<(Vector3 centre, float rayon, float poids)> zones)
    {
        var cam = Camera.main;
        return cam == null ? 0 : Mathf.FloorToInt(ZonesCachees(cam.transform.position, transform.position, transform.rotation, zones.Where(z => z.poids >= 1f)) + 0.01f);
    }

    /// <summary>
    /// Zones (sphères) dont la silhouette, vue de l'œil, touche le panneau : derrière lui elles sont cachées,
    /// devant lui elles se mélangent à son texte — dans les deux cas c'est illisible.
    /// Le panneau est projeté sur son propre plan ; chaque zone aussi, avec son rayon ramené à cette distance.
    /// Renvoie la somme de leurs poids (1 : un atome, un bouton… ; moins : un emplacement qui servira plus tard).
    /// </summary>
    float ZonesCachees(Vector3 oeil, Vector3 pos, Quaternion rot, IEnumerable<(Vector3 centre, float rayon, float poids)> zones)
    {
        Vector3 normale = rot * Vector3.forward, droite = rot * Vector3.right, haut = rot * Vector3.up;
        float l = largeur * Echelle / 2f, h = Hauteur * Echelle / 2f;
        float distPlan = Vector3.Dot(pos - oeil, normale);
        if (distPlan <= 0.05f) return 0;
        float n = 0f;
        foreach (var (centre, rayon, poids) in zones)
        {
            float profondeur = Vector3.Dot(centre - oeil, normale);
            if (profondeur <= 0.05f) continue;   // derrière l'œil
            Vector3 surPlan = oeil + (centre - oeil) * (distPlan / profondeur) - pos;
            float r = rayon * distPlan / profondeur;
            float x = Vector3.Dot(surPlan, droite), y = Vector3.Dot(surPlan, haut);
            if (Mathf.Abs(x) < l + r && Mathf.Abs(y) < h + r) n += poids;
        }
        return n;
    }

    /// <summary>Emprise des cases du tableau périodique (calculée une fois).</summary>
    static Bounds? EmpriseTableau()
    {
        if (empriseTableau.HasValue) return empriseTableau;
        Bounds? b = null;
        foreach (var c in FindObjectsByType<AtomClickable>(FindObjectsSortMode.None))
        {
            if (c.isInScene || c.transform.parent == null || c.transform.parent.GetComponent<AtomManager>() != null) continue;
            var r = c.GetComponent<Renderer>();
            if (r == null) continue;
            if (b.HasValue) { var e = b.Value; e.Encapsulate(r.bounds); b = e; }
            else b = r.bounds;
        }
        empriseTableau = b;
        return b;
    }

    /// <summary>Part du panneau (0 à 1) qui se superpose au tableau, en angles vus depuis l'œil.</summary>
    float Recouvrement(Vector3 oeil, Vector3 vers, Vector3 pos, Quaternion rot, Bounds tableau)
    {
        Vector3 droite = Vector3.Cross(Vector3.up, vers);
        Vector2 Angle(Vector3 p)
        {
            Vector3 d = p - oeil;
            float avant = Vector3.Dot(d, vers);
            return new Vector2(Mathf.Atan2(Vector3.Dot(d, droite), avant), Mathf.Atan2(d.y, new Vector2(avant, Vector3.Dot(d, droite)).magnitude));
        }
        Rect Rectangle(Vector3[] coins)
        {
            var a = coins.Select(Angle).ToArray();
            return Rect.MinMaxRect(a.Min(v => v.x), a.Min(v => v.y), a.Max(v => v.x), a.Max(v => v.y));
        }
        Vector3 mn = tableau.min, mx = tableau.max;
        Rect t = Rectangle(new[] { mn, mx, new Vector3(mn.x, mn.y, mx.z), new Vector3(mx.x, mx.y, mn.z),
                                   new Vector3(mn.x, mx.y, mn.z), new Vector3(mx.x, mn.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mx.x, mn.y, mn.z) });
        Vector3 r = rot * Vector3.right * (largeur * Echelle / 2f), h = Vector3.up * (Hauteur * Echelle / 2f);
        Rect f = Rectangle(new[] { pos - r - h, pos + r - h, pos - r + h, pos + r + h });
        float lx = Mathf.Max(0f, Mathf.Min(t.xMax, f.xMax) - Mathf.Max(t.xMin, f.xMin));
        float ly = Mathf.Max(0f, Mathf.Min(t.yMax, f.yMax) - Mathf.Max(t.yMin, f.yMin));
        return f.width * f.height > 0f ? lx * ly / (f.width * f.height) : 0f;
    }
}
