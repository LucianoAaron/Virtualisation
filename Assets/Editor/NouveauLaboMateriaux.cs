using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Complète les matériaux du labo que l'export FBX de Blender ne sait pas transmettre :
///  - texture de couleur passée par un nœud "Mélanger" (multiplication par un gris) ;
///  - couleur produite par une texture procédurale "Briques" (portes) ;
///  - shader "Émission" sans Principled BSDF (liquides des fioles) ;
///  - couleur de sommets (verre des serpentins).
/// Appliqué à chaque import de NouveauLabo.fbx : rien à refaire après une réexportation.
/// </summary>
public class NouveauLaboMateriaux : AssetPostprocessor
{
    const string Textures = NouveauLaboImport.Dossier + "/Textures/";

    public override uint GetVersion() => 5;
    public override int GetPostprocessOrder() => 100;   // après le préprocesseur FBX d'URP, qui crée le matériau

    // Le modèle importe ses matériaux "via MaterialDescription" : c'est le seul moment où on peut les modifier
    void OnPreprocessMaterialDescription(UnityEditor.AssetImporters.MaterialDescription description, Material m, AnimationClip[] clips)
    {
        if (!assetPath.StartsWith(NouveauLaboImport.Dossier) || !assetPath.EndsWith(".fbx")) return;
        switch (description.materialName)
        {
            // Blender : Image -> Mélanger (Multiplier, gris) -> Couleur de base
            case "BASE": TexteurTeinte(m, "Image_0_005", 0.681f); break;
            case "Mat1_binocularMicroscope": TexteurTeinte(m, "Image_0_010", 0.559f); break;
            case "MI_Beams": TexteurTeinte(m, "Image_57", 0.535f); break;

            // Portes peintes en blanc cassé dans leur chambranle foncé (choix de design ; dans Blender, une texture
            // Briques procédurale brune que le FBX ne transmet pas). Le relief des panneaux vient de la normal map.
            case "MI_Doors":
                m.SetColor("_BaseColor", new Color(0.93f, 0.92f, 0.89f));
                m.SetFloat("_Smoothness", 0.35f);
                break;

            // Blender : Émission(image), transparent là où l'image l'est -> Unlit + découpe alpha
            case "Material_3":
                var tex = Charger("Image_0_012");
                if (tex == null) break;
                m.shader = Shader.Find("Universal Render Pipeline/Unlit");
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                break;

            // Blender : couleur de sommets x 0.342, alpha des sommets -> verre gris translucide
            case "VIDRO_2":
                m.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.62f, 0.25f));
                Transparent(m);
                break;

            // Vitres des fenêtres : leurs triangles ne sont pas tous tournés du même côté (une moitié de carreau
            // grisée, l'autre invisible, et une moitié éclairée autrement que l'autre). Verre clair non éclairé,
            // identique des deux côtés : on voit la cour au travers, sans reflet du ciel par défaut.
            case "glass":
                m.shader = Shader.Find("Universal Render Pipeline/Unlit");
                m.shaderKeywords = new string[0];
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", new Color(0.88f, 0.93f, 0.96f, 0.08f));
                Transparent(m);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_AlphaClip", 0f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                break;
        }
    }

    void TexteurTeinte(Material m, string image, float gris)
    {
        var tex = Charger(image);
        if (tex == null) return;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(gris, gris, gris).gamma);   // Blender travaille en linéaire
    }

    Texture2D Charger(string nom)
    {
        foreach (string ext in new[] { ".png", ".jpg" })
        {
            string chemin = Textures + nom + ext;
            if (AssetDatabase.AssetPathToGUID(chemin) == "") continue;
            context.DependsOnArtifact(chemin);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
            if (tex != null) return tex;
        }
        Debug.LogWarning($"[NouveauLaboMateriaux] Texture {nom} introuvable dans {Textures}");
        return null;
    }

    static void Transparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
    }
}
