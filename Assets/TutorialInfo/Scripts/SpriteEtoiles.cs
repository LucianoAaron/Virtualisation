using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

/// <summary>
/// Étoiles du score des défis. La police du jeu (Liberation Sans) n'a pas le caractère ★ : on dessine au premier
/// usage une étoile pleine (or) et une étoile vide (grise) dans une petite texture, déclarées comme images
/// TextMeshPro et ajoutées à l'asset d'images par défaut. Tous les textes peuvent alors les afficher avec
/// &lt;sprite name="etoile"&gt; et &lt;sprite name="etoile_vide"&gt; ; elles ont la hauteur des majuscules.
/// </summary>
public static class SpriteEtoiles
{
    const int T = 128;   // px par étoile
    static TMP_SpriteAsset asset;

    /// <summary>Rangée d'étoiles, ex. Texte(2) → ★★☆.</summary>
    public static string Texte(int pleines, int total = 3)
    {
        Initialiser();
        var sb = new StringBuilder();
        for (int i = 0; i < total; i++) sb.Append(i < pleines ? "<sprite name=\"etoile\">" : "<sprite name=\"etoile_vide\">");
        return sb.ToString();
    }

    /// <summary>Une étoile pleine, devant un total (« ★ 12/21 »).</summary>
    public static string Une => Texte(1, 1);

    public static bool Pret => asset != null;

    public static void Initialiser()
    {
        if (asset != null) return;

        var tex = new Texture2D(2 * T, T, TextureFormat.RGBA32, false) { name = "Etoiles", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[2 * T * T];
        Dessiner(px, 2 * T, 0, new Color(1f, 0.80f, 0.22f), new Color(0.62f, 0.36f, 0.02f), 0.05f * T, 1f);
        Dessiner(px, 2 * T, T, new Color(0.30f, 0.33f, 0.40f), new Color(0.72f, 0.76f, 0.84f), 0.07f * T, 0.45f);
        tex.SetPixels32(px);
        tex.Apply(false, true);

        asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        asset.name = "Etoiles";
        asset.spriteSheet = tex;
        asset.spriteInfoList = new List<TMP_Sprite>();
        // Asset au format actuel : sans numéro de version, TextMeshPro le « convertit » et vide ses tables
        typeof(TMP_SpriteAsset).GetField("m_Version", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            ?.SetValue(asset, "1.1.0");
        string[] noms = { "etoile", "etoile_vide" };
        for (int i = 0; i < noms.Length; i++)
        {
            // Sommet à la hauteur des majuscules, pointes du bas un peu sous la ligne de base
            var glyphe = new TMP_SpriteGlyph((uint)i, new GlyphMetrics(T, T, 0f, T * 0.88f, T * 1.08f), new GlyphRect(i * T, 0, T, T), 1f, 0);
            asset.spriteGlyphTable.Add(glyphe);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyphe) { name = noms[i] });
        }
        // Tables construites avant d'avoir un matériau : sinon TextMeshPro croit à un vieil asset et les vide
        asset.UpdateLookupTables();
        var shader = Shader.Find("TextMeshPro/Sprite");
        var mat = new Material(shader) { name = "Etoiles" };
        mat.SetTexture(ShaderUtilities.ID_MainTex, tex);
        asset.material = mat;

        var defaut = TMP_Settings.defaultSpriteAsset;
        if (defaut != null)
        {
            if (defaut.fallbackSpriteAssets == null) defaut.fallbackSpriteAssets = new List<TMP_SpriteAsset>();
            defaut.fallbackSpriteAssets.RemoveAll(a => a == null || a.name == "Etoiles");
            defaut.fallbackSpriteAssets.Add(asset);
        }
        else Debug.LogWarning("[SpriteEtoiles] Pas d'asset d'images TextMeshPro par défaut : les étoiles ne s'afficheront pas.");
    }

    /// <summary>Étoile à 5 branches lissée : remplissage, puis bord de la largeur donnée.</summary>
    static void Dessiner(Color32[] px, int largeur, int x0, Color remplissage, Color bord, float epaisseur, float opaciteRemplissage)
    {
        var pts = new Vector2[10];
        var centre = new Vector2(T * 0.5f, T * 0.47f);
        float R = T * 0.48f, r = R * 0.42f;
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            pts[i] = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? R : r);
        }
        for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = float.MaxValue;
                bool dedans = false;
                for (int i = 0, j = 9; i < 10; j = i++)
                {
                    d = Mathf.Min(d, DistanceSegment(p, pts[j], pts[i]));
                    if ((pts[i].y > p.y) != (pts[j].y > p.y) &&
                        p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
                        dedans = !dedans;
                }
                float sd = dedans ? -d : d;                                   // distance signée au contour
                float couverture = Mathf.Clamp01(0.5f - sd);                  // bord lissé
                float versBord = Mathf.Clamp01(sd + epaisseur + 0.5f);        // 0 au cœur, 1 dans le bord
                Color c = Color.Lerp(remplissage, bord, versBord);
                c.a = couverture * Mathf.Lerp(opaciteRemplissage, 1f, versBord);
                px[y * largeur + x0 + x] = c;
            }
    }

    static float DistanceSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
