using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 1. Réimporte le labo (matériaux complétés par NouveauLaboMateriaux).
/// 2. Donne au sol (le grand "Plane" de la scène, qui recouvre le sol du labo) un vrai revêtement carrelé.
/// 3. Pose le XR Origin sur le sol : en suivi "Floor", le casque ajoute lui-même la taille réelle du joueur.
/// 4. Ramène le point d'apparition des atomes et la zone Proximity à hauteur de main.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod CorrigerSolEtHauteur.Lancer -logFile sol.log
/// </summary>
public static class CorrigerSolEtHauteur
{
    const string DossierSol = "Assets/Materials/Labo";
    const string CheminTexture = DossierSol + "/SolCarrelage.png";
    const string CheminMateriau = DossierSol + "/SolLabo.mat";
    const float TailleMotif = 1.2f;          // m couverts par la texture (2 x 2 dalles de 60 cm)
    const float HauteurMains = 1.3f;         // m au-dessus du sol : apparition des atomes
    const float TailleJoueur = 1.65f;        // m : hauteur des yeux pour les aperçus uniquement
    static readonly string[] AHauteurMains = { "SpawnPoint", "Proximity" };

    [MenuItem("Virtual Chimie/Corriger le sol et la hauteur du joueur")]
    public static void Lancer()
    {
        string chemin = EditorBuildSettings.scenes.First(s => s.enabled).path;
        var log = new StringBuilder("[Sol]\n");

        AssetDatabase.ImportAsset(NouveauLaboImport.Dossier + "/NouveauLabo.fbx", ImportAssetOptions.ForceUpdate);
        Material sol = CreerMateriauSol(log);

        if (Application.isBatchMode) EditorSceneManager.OpenScene(chemin);
        bool ok = Corriger(sol, log, out float ySol);
        if (ok) ok = EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        log.AppendLine($"Scène enregistrée : {ok}");

        if (ok && Application.isBatchMode)
        {
            EditorSceneManager.OpenScene(chemin);
            var rig = Racine("XR Origin Hands (XR Rig)");
            var plane = Racine("Plane");
            ok = rig != null && Mathf.Abs(rig.transform.position.y - ySol) < 0.005f
                 && plane.GetComponent<Renderer>().sharedMaterial == sol;
            log.AppendLine($"Vérification après réouverture : rig y={rig?.transform.position.y:0.000} (sol {ySol:0.000}), matériau du sol={plane.GetComponent<Renderer>().sharedMaterial?.name} -> {(ok ? "OK" : "ÉCHEC")}");
            foreach (string nom in new[] { "BASE", "Mat1_binocularMicroscope", "MI_Beams", "MI_Doors", "Material_3", "VIDRO_2" })
            {
                var m = AssetDatabase.LoadAllAssetsAtPath(NouveauLaboImport.Dossier + "/NouveauLabo.fbx").OfType<Material>().FirstOrDefault(x => x.name == nom);
                log.AppendLine($"   matériau {nom} : shader={m?.shader.name} base={(m != null && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "-")} couleur={m?.GetColor("_BaseColor")}");
            }
            if (ok) Apercus(rig.transform.position);
        }
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Corriger(Material sol, StringBuilder log, out float ySol)
    {
        ySol = 0f;
        var plane = Racine("Plane");
        var rig = Racine("XR Origin Hands (XR Rig)");
        if (plane == null || rig == null) { log.AppendLine("Plane ou XR Origin introuvable."); return false; }

        // Sol : la texture se répète tous les TailleMotif mètres
        var rend = plane.GetComponent<Renderer>();
        Undo.RecordObject(rend, "Corriger le sol");
        rend.sharedMaterial = sol;
        ySol = rend.bounds.max.y;
        Vector2 repetitions = new Vector2(rend.bounds.size.x, rend.bounds.size.z) / TailleMotif;
        sol.SetTextureScale("_BaseMap", repetitions);
        EditorUtility.SetDirty(sol);
        AssetDatabase.SaveAssets();
        Marquer(rend);
        log.AppendLine($"Sol : '{plane.name}' y={ySol:0.000} taille={rend.bounds.size} -> {sol.name} répété {repetitions.x:0}x{repetitions.y:0}");

        // Joueur posé sur le sol
        Vector3 avant = rig.transform.position;
        Undo.RecordObject(rig.transform, "Corriger la hauteur du joueur");
        rig.transform.position = new Vector3(avant.x, ySol, avant.z);
        Marquer(rig.transform);
        log.AppendLine($"XR Origin : {avant} -> {rig.transform.position}");

        // Atomes à hauteur de main
        foreach (string nom in AHauteurMains)
        {
            var g = Racine(nom);
            if (g == null) { log.AppendLine($"'{nom}' introuvable"); continue; }
            Vector3 p = g.transform.position;
            Undo.RecordObject(g.transform, "Corriger la hauteur des atomes");
            g.transform.position = new Vector3(p.x, ySol + HauteurMains, p.z);
            Marquer(g.transform);
            log.AppendLine($"'{nom}' : {p} -> {g.transform.position}");
        }
        EditorSceneManager.MarkSceneDirty(plane.scene);
        return true;
    }

    static void Marquer(Object o)
    {
        EditorUtility.SetDirty(o);
        if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }

    // Dalles de vinyle gris clair, joints fins et légère moucheture (générées : aucune ressource externe)
    static Material CreerMateriauSol(StringBuilder log)
    {
        Directory.CreateDirectory(DossierSol);
        const int taille = 1024, dalles = 2, joint = 3;
        var tex = new Texture2D(taille, taille, TextureFormat.RGB24, false);
        var rnd = new System.Random(42);
        var teintes = new float[dalles, dalles];
        for (int i = 0; i < dalles; i++) for (int j = 0; j < dalles; j++) teintes[i, j] = (float)(rnd.NextDouble() - 0.5) * 0.03f;
        var px = new Color32[taille * taille];
        int pas = taille / dalles;
        for (int y = 0; y < taille; y++)
            for (int x = 0; x < taille; x++)
            {
                int lx = x % pas, ly = y % pas;
                bool estJoint = lx < joint || ly < joint;
                float bruit = (float)(rnd.NextDouble() - 0.5) * 0.05f;
                float tache = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * 0.04f;
                float v = estJoint ? 0.55f : 0.80f + teintes[x / pas, y / pas] + bruit + tache;
                px[y * taille + x] = new Color(v, v * 0.985f, v * 0.955f);
            }
        tex.SetPixels32(px);
        File.WriteAllBytes(CheminTexture, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(CheminTexture, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(CheminTexture);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 4;                          // sol vu en biais : évite le flou
        imp.maxTextureSize = 1024;
        imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6,
        });
        imp.SaveAndReimport();

        var mat = AssetDatabase.LoadAssetAtPath<Material>(CheminMateriau);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SolLabo" };
            AssetDatabase.CreateAsset(mat, CheminMateriau);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CheminTexture));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.45f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        log.AppendLine($"Matériau de sol : {CheminMateriau}");
        return mat;
    }

    static GameObject Racine(string nom) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == nom);

    // Aperçus à hauteur des yeux d'un joueur debout (ambiance uniforme : le batch ne calcule pas l'éclairage)
    static void Apercus(Vector3 pieds)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.75f);
        Directory.CreateDirectory("Builds/Apercus");
        var go = new GameObject("__ApercuCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 80f; cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        Vector3 yeux = pieds + Vector3.up * TailleJoueur;
        var vues = new (string, Vector3, Vector3)[]
        {
            ("joueur_debout", yeux, yeux + Vector3.forward * 4f + Vector3.down * 0.3f),
            ("joueur_sol", yeux, yeux + new Vector3(-1f, -1.4f, 2f)),
            ("joueur_fond", yeux, yeux + new Vector3(0f, -0.4f, -4f)),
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
