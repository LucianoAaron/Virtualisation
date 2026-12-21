using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Habille l'extérieur de la salle : une cour d'école avec des arbres, vue par les fenêtres.
///  - lointain : panorama 360° (Poly Haven « Quadrangle Sunny », licence CC0) projeté sur un dôme à fond plat :
///    la pelouse et les allées de la photo tombent sur le sol à la bonne distance et gardent leur relief en VR.
///    Le panorama est tourné pour que son soleil soit du côté de la lumière de la scène ;
///  - premier plan en 3D : trottoir pavé le long des fenêtres, haies basses, bancs, lampadaires et quatre arbres
///    (feuillage découpé dans la photo) dont les couronnes bougent un peu au vent (FeuillageVent) ;
///  - quelques oiseaux qui tournent au-dessus de la cour (Oiseaux).
/// Tout est sur le calque DecorFixe (les lueurs des atomes ne l'éclairent pas), sans ombres.
/// Le grand « Plane » (sol carrelé de 60 m) n'est plus affiché : un sol découpé à la taille de la salle le remplace,
/// avec le même matériau et les mêmes dalles ; son collider reste.
///   Unity.exe -batchmode -projectPath "..." -executeMethod HabillerExterieur.Lancer -logFile exterieur.log
/// </summary>
public static class HabillerExterieur
{
    const string Dossier = "Assets/Exterieur";
    const string AssetMeshes = Dossier + "/Exterieur.asset";
    const string NomRacine = "Exterieur";
    const float Rayon = 20f;           // m : rayon du dôme, à peu près la distance des haies sur la photo
    const float HauteurPrise = 1.7f;   // m : hauteur de l'appareil photo au-dessus du sol
    const float Sol = -0.05f;          // sol de la cour, juste sous le carrelage de la salle
    const float SoleilU = 0.5997f;     // position du soleil dans la largeur de la photo (mesurée)

    static readonly StringBuilder log = new StringBuilder();
    static MeshesFusionnes contenant;

    [MenuItem("Virtual Chimie/Habiller l'extérieur (cour d'école)")]
    public static void Lancer()
    {
        bool ok = Construire();
        if (!Application.isBatchMode) return;
        if (ok) Apercus();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    [MenuItem("Virtual Chimie/Retirer l'extérieur")]
    public static void Retirer()
    {
        var scene = Ouvrir();
        foreach (var g in scene.GetRootGameObjects().Where(g => g.name == NomRacine)) Object.DestroyImmediate(g);
        var plane = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Plane");
        if (plane != null) plane.GetComponent<Renderer>().enabled = true;
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static UnityEngine.SceneManagement.Scene Ouvrir()
    {
        if (Application.isBatchMode) EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        return EditorSceneManager.GetActiveScene();
    }

    public static bool Construire()
    {
        log.Clear();
        var scene = Ouvrir();
        var racines = scene.GetRootGameObjects();
        var labo = racines.FirstOrDefault(g => g.name == "NouveauLabo");
        var plane = racines.FirstOrDefault(g => g.name == "Plane");
        var soleil = Object.FindObjectsOfType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
        if (labo == null || plane == null || soleil == null) { Debug.LogError("[Exterieur] NouveauLabo, Plane ou soleil introuvable"); return false; }
        foreach (var g in racines.Where(g => g.name == NomRacine)) Object.DestroyImmediate(g);

        // Emprise de la salle (murs compris) ; les fenêtres sont sur le mur du côté z minimum
        var rendus = labo.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        Bounds salle = rendus[0].bounds;
        foreach (var r in rendus) salle.Encapsulate(r.bounds);
        float zFen = salle.min.z;
        log.AppendLine($"Salle : de {salle.min} à {salle.max}, mur des fenêtres z={zFen:0.00}");

        // Textures (réglages Quest : ASTC) et matériaux
        var panorama = Texture("Panorama_Cour.jpg", 8192, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
        var feuillage = Texture("Feuillage.jpg", 1024, TextureWrapMode.Mirror, TextureWrapMode.Mirror);
        var paves = Texture("Paves.jpg", 1024, TextureWrapMode.Repeat, TextureWrapMode.Repeat);
        var ecorce = Texture("Ecorce.jpg", 1024, TextureWrapMode.Repeat, TextureWrapMode.Repeat);

        Vector3 centre = new Vector3(salle.center.x, Sol + HauteurPrise, salle.center.z);
        Vector3 versSoleil = -soleil.transform.forward;
        float rotation = (0.5f - SoleilU) * 360f - Mathf.Atan2(versSoleil.z, versSoleil.x) * Mathf.Rad2Deg;
        log.AppendLine($"Panorama : centre {centre}, rotation {rotation:0.0}° (soleil de la scène à {Mathf.Asin(versSoleil.y) * Mathf.Rad2Deg:0}° de hauteur, 59° sur la photo)");

        var shaderPano = Shader.Find("Virtual Chimie/Panorama au sol");
        if (shaderPano == null) { Debug.LogError("[Exterieur] shader « Virtual Chimie/Panorama au sol » introuvable"); return false; }
        var matPano = Matiere("Panorama", shaderPano, m =>
        {
            m.SetTexture("_MainTex", panorama);
            m.SetVector("_Centre", centre);
            m.SetFloat("_Rotation", rotation);
            m.SetFloat("_Exposition", 1f);
        });
        var matFeuilles = Simple("Feuillage", feuillage, Color.white);
        var matPaves = Simple("Paves", paves, new Color(0.86f, 0.84f, 0.82f));
        var matEcorce = Simple("Ecorce", ecorce, new Color(0.85f, 0.82f, 0.78f));
        var matBois = Simple("Bois", null, new Color(0.47f, 0.31f, 0.18f));
        var matMetal = Simple("Metal", null, new Color(0.16f, 0.17f, 0.18f));
        var matLanterne = Simple("Lanterne", null, new Color(0.98f, 0.95f, 0.85f));
        var matOiseau = Matiere("Oiseau", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color(0.09f, 0.09f, 0.1f)));

        AssetDatabase.DeleteAsset(AssetMeshes);
        contenant = ScriptableObject.CreateInstance<MeshesFusionnes>();
        AssetDatabase.CreateAsset(contenant, AssetMeshes);

        var racine = new GameObject(NomRacine) { layer = DecorAllege.Calque };

        // 1. Le lointain : dôme du panorama
        Objet(racine, "Panorama de la cour", Dome(), matPano, centre, true);

        // 2. Sol de la salle à sa taille (le grand Plane ne s'affiche plus)
        SolDeLaSalle(racine, plane, salle);

        // 3. Trottoir pavé le long des fenêtres, avec sa bordure
        float x0 = salle.min.x - 0.8f, x1 = salle.max.x + 0.8f, zBord = zFen - 2f, yHaut = 0f;
        var trottoir = new Lot();
        Vector2 P(float x, float z) => new Vector2(x, z) / 1.2f;
        trottoir.Quad(new Vector3(x0, yHaut, zFen), new Vector3(x1, yHaut, zFen), new Vector3(x1, yHaut, zBord), new Vector3(x0, yHaut, zBord), Vector3.up,
            P(x0, zFen), P(x1, zFen), P(x1, zBord), P(x0, zBord));
        trottoir.Quad(new Vector3(x0, Sol, zBord), new Vector3(x1, Sol, zBord), new Vector3(x1, yHaut, zBord), new Vector3(x0, yHaut, zBord), Vector3.back,
            new Vector2(x0, 0f) / 1.2f, new Vector2(x1, 0f) / 1.2f, new Vector2(x1, 0.05f) / 1.2f, new Vector2(x0, 0.05f) / 1.2f);
        foreach (float x in new[] { x0, x1 })
            trottoir.Quad(new Vector3(x, Sol, zFen), new Vector3(x, Sol, zBord), new Vector3(x, yHaut, zBord), new Vector3(x, yHaut, zFen), x < 0 ? Vector3.left : Vector3.right,
                new Vector2(zFen, 0f) / 1.2f, new Vector2(zBord, 0f) / 1.2f, new Vector2(zBord, 0.05f) / 1.2f, new Vector2(zFen, 0.05f) / 1.2f);
        Objet(racine, "Trottoir", trottoir.Mesh(), matPaves, Vector3.zero, true);

        // 4. Haies basses taillées aux deux bouts du trottoir
        var haies = new Lot();
        foreach (var (a, b) in new[] { (x0 + 0.3f, -5.2f), (5.2f, x1 - 0.3f) })
            haies.Boite(new Vector3((a + b) * 0.5f, Sol + 0.4f, zBord - 0.55f), Quaternion.identity, new Vector3(b - a, 0.8f, 0.6f), 1.2f);
        Objet(racine, "Haies", haies.Mesh(), matFeuilles, Vector3.zero, true);

        // 5. Bancs (face à la cour) et lampadaires
        var bois = new Lot(); var metal = new Lot(); var lanternes = new Lot();
        foreach (float x in new[] { -2.6f, 2.6f }) Banc(bois, metal, new Vector3(x, yHaut, zFen - 1.25f));
        foreach (float x in new[] { -4.6f, 4.6f }) Lampadaire(metal, lanternes, new Vector3(x, yHaut, zBord + 0.25f));
        Objet(racine, "Bancs (bois)", bois.Mesh(), matBois, Vector3.zero, true);
        Objet(racine, "Bancs et lampadaires (métal)", metal.Mesh(), matMetal, Vector3.zero, true);
        Objet(racine, "Lanternes", lanternes.Mesh(), matLanterne, Vector3.zero, true);

        // 6. Arbres : troncs regroupés, couronnes séparées (elles bougent au vent)
        var arbres = new[]
        {
            (x: -6.4f, z: zFen - 5.4f, tronc: 2.4f, rx: 2.0f, ry: 1.7f),
            (x: -1.6f, z: zFen - 7.6f, tronc: 2.8f, rx: 2.3f, ry: 1.9f),
            (x:  3.2f, z: zFen - 5.0f, tronc: 2.3f, rx: 1.8f, ry: 1.6f),
            (x:  7.6f, z: zFen - 6.8f, tronc: 2.6f, rx: 2.1f, ry: 1.8f),
        };
        var troncs = new Lot();
        var parentArbres = new GameObject("Arbres") { layer = DecorAllege.Calque };
        parentArbres.transform.SetParent(racine.transform, false);
        for (int i = 0; i < arbres.Length; i++)
        {
            var a = arbres[i];
            var pied = new Vector3(a.x, Sol, a.z);
            var haut = pied + new Vector3(0.08f * (i % 2 == 0 ? 1 : -1), a.tronc + 0.7f, 0.05f);
            troncs.Cylindre(pied, haut, 0.17f, 0.11f, 10, 1f, 1.2f);
            // deux branches maîtresses qui partent dans la couronne
            troncs.Cylindre(haut - Vector3.up * 0.6f, haut + new Vector3(0.7f, 0.7f, 0.2f), 0.08f, 0.04f, 6, 1f, 1.2f);
            troncs.Cylindre(haut - Vector3.up * 0.5f, haut + new Vector3(-0.6f, 0.8f, -0.3f), 0.08f, 0.04f, 6, 1f, 1.2f);

            var couronne = new Lot();
            var hasard = new System.Random(11 + i * 17);
            float H() => (float)hasard.NextDouble();
            couronne.Boule(new Vector3(0f, a.ry * 0.95f, 0f), new Vector3(a.rx, a.ry, a.rx * 0.95f), 0.14f, i * 3 + 1, 10f, 4f, 22, 14);
            for (int k = 0; k < 4; k++)
            {
                float ang = (k + H() * 0.5f) * Mathf.PI * 0.5f;
                var dec = new Vector3(Mathf.Cos(ang) * a.rx * 0.55f, a.ry * (0.9f + H() * 0.7f), Mathf.Sin(ang) * a.rx * 0.5f);
                float s = 0.5f + H() * 0.2f;
                couronne.Boule(dec, new Vector3(a.rx, a.ry, a.rx) * s, 0.16f, i * 3 + k + 7, 6f, 3f, 14, 10);
            }
            var go = Objet(parentArbres, $"Couronne {i + 1}", couronne.Mesh(), matFeuilles, haut - Vector3.up * 0.4f, false);
            go.AddComponent<FeuillageVent>();
        }
        Objet(parentArbres, "Troncs", troncs.Mesh(), matEcorce, Vector3.zero, true);

        // 7. Oiseaux (créés au lancement)
        var oiseaux = racine.AddComponent<Oiseaux>();
        oiseaux.matiere = matOiseau;
        oiseaux.centre = new Vector3(salle.center.x, 0f, salle.center.z - 2f);

        AssetDatabase.SaveAssets();
        foreach (var mf in racine.GetComponentsInChildren<MeshFilter>())
            log.AppendLine($"  {mf.name,-30} {mf.sharedMesh.triangles.Length / 3,6} triangles, matériau {mf.GetComponent<Renderer>().sharedMaterial.name}");
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        Debug.Log("[Exterieur]\n" + log + $"Scène enregistrée : {ok}\n[FinExterieur]");
        return ok;
    }

    // ---------- Textures, matériaux, objets ----------

    static Texture2D Texture(string fichier, int taille, TextureWrapMode u, TextureWrapMode v)
    {
        string chemin = $"{Dossier}/{fichier}";
        AssetDatabase.ImportAsset(chemin);
        var imp = (TextureImporter)AssetImporter.GetAtPath(chemin);
        imp.textureType = TextureImporterType.Default;
        imp.sRGBTexture = true;
        imp.mipmapEnabled = true;
        imp.wrapModeU = u; imp.wrapModeV = v;
        imp.filterMode = FilterMode.Trilinear;
        imp.anisoLevel = 2;
        imp.maxTextureSize = taille;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = taille, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50,
        });
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);
    }

    static Material Matiere(string nom, Shader shader, Action<Material> regler)
    {
        string chemin = $"{Dossier}/{nom}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, chemin); }
        else m.shader = shader;
        regler(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Simple Lit (moins coûteux que Lit), sans reflets spéculaires ni ombres reçues.</summary>
    static Material Simple(string nom, Texture2D tex, Color couleur) => Matiere(nom, Shader.Find("Universal Render Pipeline/Simple Lit"), m =>
    {
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", couleur);
        m.SetFloat("_SpecularHighlights", 0f);
        m.DisableKeyword("_SPECULAR_COLOR");
        m.DisableKeyword("_SPECGLOSSMAP");
        m.SetColor("_SpecColor", Color.black);
        m.SetFloat("_Smoothness", 0f);
        m.SetFloat("_ReceiveShadows", 0f);
        m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
    });

    static GameObject Objet(GameObject parent, string nom, Mesh mesh, Material mat, Vector3 position, bool statique)
    {
        mesh.name = nom;
        AssetDatabase.AddObjectToAsset(mesh, contenant);
        var go = new GameObject(nom) { layer = DecorAllege.Calque };
        go.transform.SetParent(parent.transform, false);
        go.transform.position = position;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        if (statique) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    /// <summary>Copie du sol carrelé limitée à la salle : même matériau, mêmes dalles (coordonnées de texture recalculées depuis le Plane).</summary>
    static void SolDeLaSalle(GameObject racine, GameObject plane, Bounds salle)
    {
        var rPlane = plane.GetComponent<MeshRenderer>();
        var mp = plane.GetComponent<MeshFilter>().sharedMesh;
        var pos = mp.vertices.Select(p => plane.transform.TransformPoint(p)).ToArray();
        var uvs = mp.uv;
        // Trois coins du Plane : la texture y est une fonction affine de x et z
        int a = Enumerable.Range(0, pos.Length).OrderBy(i => pos[i].x + pos[i].z).First();
        int b = Enumerable.Range(0, pos.Length).OrderBy(i => -pos[i].x + pos[i].z).First();
        int c = Enumerable.Range(0, pos.Length).OrderBy(i => pos[i].x - pos[i].z).First();
        Vector2 UV(float x, float z)
        {
            // Résout uv = A·(x - xa) + B·(z - za) + uv_a à partir des coins a, b, c
            Vector2 e1 = new Vector2(pos[b].x - pos[a].x, pos[b].z - pos[a].z), e2 = new Vector2(pos[c].x - pos[a].x, pos[c].z - pos[a].z);
            float det = e1.x * e2.y - e1.y * e2.x;
            Vector2 d = new Vector2(x - pos[a].x, z - pos[a].z);
            float s = (d.x * e2.y - d.y * e2.x) / det, t = (e1.x * d.y - e1.y * d.x) / det;
            return uvs[a] + s * (uvs[b] - uvs[a]) + t * (uvs[c] - uvs[a]);
        }
        float y = rPlane.bounds.max.y, m = 0.03f;
        float x0 = salle.min.x - m, x1 = salle.max.x + m, z0 = salle.min.z - m, z1 = salle.max.z + m;
        var lot = new Lot();
        lot.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up,
            UV(x0, z0), UV(x0, z1), UV(x1, z1), UV(x1, z0));
        var mesh = lot.Mesh();
        mesh.name = "Sol de la salle";
        AssetDatabase.AddObjectToAsset(mesh, contenant);
        var go = new GameObject("Sol de la salle") { layer = plane.layer };
        go.transform.SetParent(racine.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = rPlane.sharedMaterials;
        r.shadowCastingMode = rPlane.shadowCastingMode;
        r.receiveShadows = rPlane.receiveShadows;
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(plane));
        rPlane.enabled = false;
        // Contrôle : mêmes coordonnées de texture que le Plane au centre de la salle
        var centre = new Vector3(salle.center.x, y, salle.center.z);
        int proche = Enumerable.Range(0, pos.Length).OrderBy(i => (pos[i] - centre).sqrMagnitude).First();
        log.AppendLine($"Sol de la salle : {x1 - x0:0.00} × {z1 - z0:0.00} m, écart de texture au sommet {proche} du Plane : {(UV(pos[proche].x, pos[proche].z) - uvs[proche]).magnitude:0.00000}");
    }

    static void Banc(Lot bois, Lot metal, Vector3 o)
    {
        foreach (float z in new[] { -0.16f, -0.02f, 0.12f }) bois.Boite(o + new Vector3(0f, 0.45f, z), Quaternion.identity, new Vector3(1.7f, 0.035f, 0.12f), 0.6f);
        var dossier = Quaternion.Euler(-12f, 0f, 0f);
        foreach (float y in new[] { 0.62f, 0.78f }) bois.Boite(o + new Vector3(0f, y, 0.24f + (y - 0.62f) * 0.2f), dossier, new Vector3(1.7f, 0.1f, 0.03f), 0.6f);
        foreach (float x in new[] { -0.72f, 0.72f })
        {
            metal.Boite(o + new Vector3(x, 0.215f, -0.18f), Quaternion.identity, new Vector3(0.05f, 0.43f, 0.05f), 1f);
            metal.Boite(o + new Vector3(x, 0.43f, 0.23f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.05f, 0.88f, 0.05f), 1f);
            metal.Boite(o + new Vector3(x, 0.42f, 0.02f), Quaternion.identity, new Vector3(0.05f, 0.04f, 0.48f), 1f);
        }
    }

    static void Lampadaire(Lot metal, Lot lanternes, Vector3 o)
    {
        metal.Cylindre(o + Vector3.down * 0.05f, o + Vector3.up * 3.2f, 0.07f, 0.045f, 8, 1f, 1f);
        metal.Boite(o + Vector3.up * 3.62f, Quaternion.identity, new Vector3(0.34f, 0.05f, 0.34f), 1f);
        metal.Boite(o + Vector3.up * 3.22f, Quaternion.identity, new Vector3(0.22f, 0.05f, 0.22f), 1f);
        lanternes.Boite(o + Vector3.up * 3.42f, Quaternion.identity, new Vector3(0.22f, 0.36f, 0.22f), 1f);
    }

    /// <summary>Sphère dont le bas est écrasé sur le sol : le panorama y est projeté depuis le point de prise de vue.</summary>
    static Mesh Dome()
    {
        const int nLon = 72, nLat = 48;
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= nLat; i++)
        {
            float th = Mathf.PI * i / nLat;
            for (int j = 0; j <= nLon; j++)
            {
                float ph = 2f * Mathf.PI * j / nLon;
                var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * Rayon;
                if (p.y < -HauteurPrise) p.y = -HauteurPrise;
                v.Add(p);
            }
        }
        for (int i = 0; i < nLat; i++)
            for (int j = 0; j < nLon; j++)
            {
                int a = i * (nLon + 1) + j, b = a + nLon + 1;
                t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        var m = new Mesh();
        m.SetVertices(v);
        m.SetNormals(v.Select(p => -p.normalized).ToList());
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    // ---------- Construction de meshes ----------

    class Lot
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        void Tri(int a, int b, int c, Vector3 dehors)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), dehors) < 0f) (b, c) = (c, b);
            t.Add(a); t.Add(b); t.Add(c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normale, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = v.Count;
            v.AddRange(new[] { a, b, c, d });
            n.AddRange(new[] { normale, normale, normale, normale });
            uv.AddRange(new[] { ua, ub, uc, ud });
            Tri(i, i + 1, i + 2, normale);
            Tri(i, i + 2, i + 3, normale);
        }

        public void Boite(Vector3 centre, Quaternion rot, Vector3 taille, float motif)
        {
            Vector3 h = taille * 0.5f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int k = 0; k < 3; k++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 N = axes[k] * s, U = axes[(k + 1) % 3], V = axes[(k + 2) % 3];
                    float hn = h[k], hu = h[(k + 1) % 3], hv = h[(k + 2) % 3];
                    Func<float, float, Vector3> P = (a, b) => centre + rot * (N * hn + U * (a * hu) + V * (b * hv));
                    Func<float, float, Vector2> T = (a, b) => new Vector2(a * hu, b * hv) / motif;
                    Quad(P(-1, -1), P(-1, 1), P(1, 1), P(1, -1), rot * N, T(-1, -1), T(-1, 1), T(1, 1), T(1, -1));
                }
        }

        public void Cylindre(Vector3 bas, Vector3 haut, float r0, float r1, int cotes, float motifU, float motifV)
        {
            Vector3 axe = haut - bas;
            float L = axe.magnitude;
            var rot = Quaternion.FromToRotation(Vector3.up, axe / L);
            int i0 = v.Count;
            for (int j = 0; j <= cotes; j++)
            {
                float a = j * Mathf.PI * 2f / cotes;
                Vector3 dir = rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(bas + dir * r0); v.Add(haut + dir * r1);
                n.Add(dir); n.Add(dir);
                float u = (float)j / cotes * motifU;
                uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, L / motifV));
            }
            for (int j = 0; j < cotes; j++)
            {
                int a = i0 + 2 * j;
                Tri(a, a + 1, a + 3, n[a] + n[a + 2]);
                Tri(a, a + 3, a + 2, n[a] + n[a + 2]);
            }
        }

        /// <summary>Boule bosselée (ellipsoïde + bruit), normales lissées y compris sur la couture.</summary>
        public void Boule(Vector3 centre, Vector3 rayons, float bosses, int graine, float motifU, float motifV, int nLon = 18, int nLat = 12)
        {
            int i0 = v.Count, t0 = t.Count;
            for (int i = 0; i <= nLat; i++)
            {
                float th = Mathf.PI * i / nLat;
                for (int j = 0; j <= nLon; j++)
                {
                    float ph = 2f * Mathf.PI * j / nLon;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    var p = Vector3.Scale(d, rayons) * (1f + bosses * Bruit(d * 2.2f, graine));
                    if (p.y < -rayons.y * 0.5f) p.y = Mathf.Lerp(p.y, -rayons.y * 0.5f, 0.6f);   // dessous un peu aplati
                    v.Add(centre + p); n.Add(Vector3.zero);
                    uv.Add(new Vector2(motifU * j / nLon, motifV * (1f - (float)i / nLat)));
                }
            }
            for (int i = 0; i < nLat; i++)
                for (int j = 0; j < nLon; j++)
                {
                    int a = i0 + i * (nLon + 1) + j, b = a + nLon + 1;
                    Tri(a, b, a + 1, v[a] - centre);
                    Tri(a + 1, b, b + 1, v[a + 1] - centre);
                }
            for (int k = t0; k < t.Count; k += 3)
            {
                var f = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
                n[t[k]] += f; n[t[k + 1]] += f; n[t[k + 2]] += f;
            }
            var somme = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Cle(Vector3 p) => Vector3Int.RoundToInt(p * 1000f);
            for (int i = i0; i < v.Count; i++) { var c = Cle(v[i]); somme[c] = (somme.TryGetValue(c, out var s) ? s : Vector3.zero) + n[i]; }
            for (int i = i0; i < v.Count; i++) n[i] = somme[Cle(v[i])].normalized;
        }

        static float Bruit(Vector3 p, int g) =>
            (Mathf.PerlinNoise(p.x + g * 1.7f + 10f, p.y + 3f) + Mathf.PerlinNoise(p.z + 5f, p.x - g * 0.9f + 20f) + Mathf.PerlinNoise(p.y + g + 30f, p.z + 7f)) / 1.5f - 1f;

        public Mesh Mesh()
        {
            var m = new Mesh();
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    // ---------- Aperçus ----------

    static void Apercus()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        QualitySettings.SetQualityLevel(0, true);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);
        Directory.CreateDirectory("Builds/Apercus/Exterieur");
        var rig = Object.FindObjectsOfType<Transform>().First(t => t.name.StartsWith("XR Origin")).position;
        float zFen = -4.79f;
        Vue("salle_centre", rig + Vector3.up * 1.6f, Quaternion.Euler(3f, 180f, 0f));   // premier rendu (chargements en cours) : refait ci-dessous
        Vue("salle_centre", rig + Vector3.up * 1.6f, Quaternion.Euler(3f, 180f, 0f));
        Vue("salle_biais", rig + new Vector3(4f, 1.6f, 1.5f), Quaternion.Euler(3f, 215f, 0f));
        Vue("fenetre_gauche", new Vector3(-4f, 1.6f, zFen + 1.1f), Quaternion.Euler(6f, 195f, 0f));
        Vue("fenetre_droite", new Vector3(3.5f, 1.6f, zFen + 1.1f), Quaternion.Euler(6f, 165f, 0f));
        Vue("fenetre_bas", new Vector3(0.5f, 1.75f, zFen + 0.45f), Quaternion.Euler(30f, 180f, 0f));
        Vue("fenetre_haut", new Vector3(-1f, 1.6f, zFen + 1.2f), Quaternion.Euler(-18f, 180f, 0f));
        Vue("porte", new Vector3(-4.59f, 1.6f, 2.6f), Quaternion.Euler(0f, 0f, 0f));
        Vue("cour_vue_dehors", new Vector3(0f, 4.5f, zFen - 12f), Quaternion.Euler(12f, 0f, 0f));
        Vue("salle_sol", rig + new Vector3(0f, 1.6f, -1f), Quaternion.Euler(50f, 180f, 0f));
    }

    static void Vue(string nom, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject("__Vue"); var c = go.AddComponent<Camera>();
        c.fieldOfView = 80f; c.nearClipPlane = 0.02f; c.farClipPlane = 1000f; c.stereoTargetEye = StereoTargetEyeMask.None;
        go.transform.SetPositionAndRotation(pos, rot);
        var rt = new RenderTexture(1280, 800, 24); c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
        File.WriteAllBytes($"Builds/Apercus/Exterieur/{nom}.png", tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
    }
}
