using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Génère les textures des murs (plâtre peint + relief) et des bureaux (plateau bois / corps blanc),
/// puis réimporte le labo : NouveauLaboHabillage les applique. Aucune ressource externe.
///   Unity.exe -batchmode -projectPath "..." -executeMethod TexturerTablesEtMurs.Lancer -logFile tex.log
/// </summary>
public static class TexturerTablesEtMurs
{
    const int Taille = 1024;

    [MenuItem("Virtual Chimie/Texturer les tables et les murs")]
    public static void Lancer()
    {
        Directory.CreateDirectory(NouveauLaboHabillage.Dossier);
        GenererPlatre();
        GenererBureau();
        CreerMateriauBureau();
        AssetDatabase.ImportAsset(NouveauLaboImport.Dossier + "/NouveauLabo.fbx", ImportAssetOptions.ForceUpdate);
        Debug.Log("[Texturer] Textures générées et labo réimporté.");

        if (Application.isBatchMode)
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
            Apercus();
            EditorApplication.Exit(0);
        }
    }

    // ---- Plâtre : albedo quasi blanc (teinté par le matériau) + relief, répétables sans couture ----
    static void GenererPlatre()
    {
        var hauteur = new float[Taille * Taille];
        var px = new Color[Taille * Taille];
        for (int y = 0; y < Taille; y++)
            for (int x = 0; x < Taille; x++)
            {
                float u = x / (float)Taille, v = y / (float)Taille;
                float taches = Fbm(u, v, 3, 5, 11);              // marbrures larges de la peinture
                float grain = Fbm(u, v, 64, 3, 23);              // grain fin du plâtre
                hauteur[y * Taille + x] = 0.35f * Fbm(u, v, 8, 4, 37) + 0.65f * grain;
                float c = 0.93f + (taches - 0.5f) * 0.12f + (grain - 0.5f) * 0.05f;
                px[y * Taille + x] = new Color(c, c, c);
            }
        Ecrire(NouveauLaboHabillage.TexPlatre, px, Taille, Taille, false);

        var relief = new Color[Taille * Taille];
        // Relief discret de mur peint. Il se règle ici : sur Quest, URP ignore l'intensité du relief du matériau.
        const float force = 0.8f;
        for (int y = 0; y < Taille; y++)
            for (int x = 0; x < Taille; x++)
            {
                float H(int i, int j) => hauteur[((j + Taille) % Taille) * Taille + (i + Taille) % Taille];
                float dx = (H(x + 1, y) - H(x - 1, y)) * force, dy = (H(x, y + 1) - H(x, y - 1)) * force;
                var n = new Vector3(-dx, -dy, 1f).normalized;
                relief[y * Taille + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
            }
        Ecrire(NouveauLaboHabillage.TexPlatreRelief, relief, Taille, Taille, true);
    }

    // ---- Bureau : atlas 1024², gauche = plateau hêtre (0,8 x 1,6 m), droite = peinture blanche satinée ----
    static void GenererBureau()
    {
        var px = new Color[Taille * Taille];
        Color clair = new Color(0.86f, 0.70f, 0.50f), fonce = new Color(0.70f, 0.52f, 0.33f);
        int demi = Taille / 2;
        for (int y = 0; y < Taille; y++)
            for (int x = 0; x < Taille; x++)
            {
                Color c;
                if (x < demi)
                {
                    float u = x / (float)demi, v = y / (float)Taille;   // u : largeur, v : longueur (fil du bois)
                    float ondulation = Mathf.PerlinNoise(u * 3f, v * 1.2f) * 2.2f + Mathf.PerlinNoise(u * 8f + 10f, v * 3f) * 0.5f;
                    float veine = Mathf.Pow(0.5f + 0.5f * Mathf.Sin((u * 26f + ondulation * 2.5f) * Mathf.PI * 2f), 4f);
                    float fibre = Mathf.PerlinNoise(u * 260f, v * 5f);
                    float nuance = Mathf.PerlinNoise(u * 2.5f + 40f, v * 1.5f);
                    c = Color.Lerp(clair, fonce, Mathf.Clamp01(0.45f * veine + 0.25f * fibre + 0.3f * nuance));
                }
                else
                {
                    float u = (x - demi) / (float)demi, v = y / (float)Taille;
                    float g = 0.90f + (Mathf.PerlinNoise(u * 6f, v * 6f) - 0.5f) * 0.03f + (Mathf.PerlinNoise(u * 90f, v * 90f) - 0.5f) * 0.015f;
                    c = new Color(g, g, g * 0.99f);
                }
                px[y * Taille + x] = c;
            }
        Ecrire(NouveauLaboHabillage.TexBureau, px, Taille, Taille, false);
    }

    static void CreerMateriauBureau()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(NouveauLaboHabillage.MatBureau);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "BureauLabo" };
            AssetDatabase.CreateAsset(mat, NouveauLaboHabillage.MatBureau);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NouveauLaboHabillage.TexBureau));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.4f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
    }

    static void Ecrire(string chemin, Color[] px, int l, int h, bool relief)
    {
        var tex = new Texture2D(l, h, TextureFormat.RGB24, false);
        tex.SetPixels(px);
        File.WriteAllBytes(chemin, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(chemin, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(chemin);
        imp.textureType = relief ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 2;
        imp.maxTextureSize = 1024;
        imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6,
        });
        imp.SaveAndReimport();
    }

    // Bruit fractal périodique (période 1 en u et v) : la texture se répète sans couture
    static float Fbm(float u, float v, int periode, int octaves, int graine)
    {
        float somme = 0f, amp = 0.5f, norme = 0f;
        for (int o = 0; o < octaves; o++, periode *= 2, amp *= 0.5f)
        {
            somme += amp * Valeur(u * periode, v * periode, periode, graine + o * 101);
            norme += amp;
        }
        return somme / norme;
    }

    static float Valeur(float x, float y, int periode, int graine)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float H(int i, int j) => Hachage(((i % periode) + periode) % periode, ((j % periode) + periode) % periode, graine);
        return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
    }

    static float Hachage(int x, int y, int graine)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + graine * 982451653;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    // Aperçus à hauteur des yeux (ambiance uniforme + soleil de la scène)
    static void Apercus()
    {
        var rig = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name.StartsWith("XR Origin"));
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.7f, 0.7f, 0.7f);
        Directory.CreateDirectory("Builds/Apercus");
        var go = new GameObject("__ApercuCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 80f; cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        Vector3 yeux = rig.transform.position + Vector3.up * 1.65f;
        var vues = new (string, Vector3, Vector3)[]
        {
            ("habillage_face", yeux, yeux + Vector3.forward * 4f + Vector3.down * 0.3f),
            ("habillage_bureau", new Vector3(0.6f, 1.5f, 1.2f), new Vector3(0.01f, 0.76f, 2.78f)),
            ("habillage_cote", yeux, yeux + new Vector3(-4f, -0.2f, 1f)),
        };
        foreach (var (nom, pos, cible) in vues)
        {
            go.transform.position = pos;
            go.transform.LookAt(cible);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"Builds/Apercus/{nom}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
    }
}
