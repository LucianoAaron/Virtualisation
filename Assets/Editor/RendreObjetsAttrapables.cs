using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Repère dans le labo les objets à rendre attrapables et regroupe leurs pièces (le FBX découpe chaque objet
/// par matériau : une chaise = 7 pièces, un montage de distillation = 30). Les groupes sont enregistrés dans
/// le composant ObjetsAttrapables de NouveauLabo ; les pièces mobiles perdent leurs drapeaux « statique »
/// (un objet regroupé statiquement ne peut plus bouger dans le build).
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod RendreObjetsAttrapables.Lancer -logFile objets.log
/// À relancer après une réexportation du labo.
/// </summary>
public static class RendreObjetsAttrapables
{
    const float TailleMax = 2.6f;          // m : au-delà, c'est de l'architecture
    const float TailleMin = 0.003f;        // m : pièces vides (lumières, points) laissées telles quelles
    const float LargeurMeuble = 1.0f;      // m : bureaux et tables restent fixes
    const float Contact = 0.005f;          // m : deux pièces qui se touchent à 5 mm près font partie du même objet

    // Dans le décor général, seuls ces matériaux sont des objets mobiles (le reste : murs, fenêtres, rideaux,
    // radiateurs, étagères, tableau, livres fusionnés à l'import…)
    static readonly string[] MateriauxMobilesDecor =
        { "Bone", "Cartilage", "Muscular_ending", "Muscular_origin", "Suture", "Teeth", "MI_BookGrey", "MI_BookLightBlue", "MI_Box.001", "MI_Box2",
          "MI_BookBlue", "MI_BookRed" };   // livres séparés par SeparerLivres

    // Noms génériques de l'export : ces pièces se regroupent avec tout ce qu'elles touchent.
    // Les pièces nommées (fiole, trépied, bec Bunsen…) ne fusionnent qu'avec les pièces du même nom.
    static readonly HashSet<string> Generiques = new HashSet<string>
        { "Object", "defaultMaterial", "Cylinder", "Tube", "Line", "Sphere", "Helix", "Cone", "Box", "Base", "Fogareiro",
          "Body", "Button", "Head", "Hook", "Quill" };

    static readonly Dictionary<string, string> NomsFrancais = new Dictionary<string, string>
    {
        { "flask", "Fiole" }, { "tripod", "Trepied" }, { "lit", "BecBunsen" }, { "heat", "PlaqueChauffante" },
        { "Porte", "PorteBallon" }, { "Office", "Poubelle" }, { "SM", "Livre" },
    };

    [MenuItem("Virtual Chimie/Rendre les objets du labo attrapables")]
    public static void Lancer()
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var scene = EditorSceneManager.GetActiveScene();
        var labo = scene.GetRootGameObjects().First(g => g.name == "NouveauLabo");
        var log = new StringBuilder("[ObjetsAttrapables]\n");

        var mobiles = new List<Renderer>();
        foreach (Transform zone in labo.transform)
        {
            bool decor = zone.name == "Scene Collection";
            foreach (Transform t in zone)
            {
                if (!t.gameObject.activeSelf) continue;   // ex. meshes de livres fusionnés, remplacés par SeparerLivres
                var r = t.GetComponent<Renderer>();
                if (r == null || t.GetComponent<Collider>() == null) continue;
                Vector3 s = r.bounds.size;
                float max = Mathf.Max(s.x, s.y, s.z);
                if (max < TailleMin || max > TailleMax) continue;
                string mat = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                if (decor)
                {
                    if (!MateriauxMobilesDecor.Contains(mat) && !mat.StartsWith("wire_")) continue;
                }
                else if (mat == "BureauLabo" || t.name.StartsWith("Table_") || Mathf.Max(s.x, s.z) >= LargeurMeuble)
                    continue;   // bureaux et tables
                mobiles.Add(r);
            }
        }

        // Regroupement : union des pièces qui se touchent (avec la règle des noms)
        var parent = Enumerable.Range(0, mobiles.Count).ToArray();
        int Racine(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var jetons = mobiles.Select(r => Jeton(r.name)).ToArray();
        var bornes = mobiles.Select(r => { var b = r.bounds; b.Expand(Contact * 2f); return b; }).ToArray();
        for (int i = 0; i < mobiles.Count; i++)
            for (int j = i + 1; j < mobiles.Count; j++)
            {
                if (mobiles[i].transform.parent != mobiles[j].transform.parent) continue;
                if (!bornes[i].Intersects(bornes[j])) continue;
                // Les livres d'une étagère se touchent : chacun reste un objet à part
                if (jetons[i] == "Livre" || jetons[j] == "Livre") continue;
                bool fusion = jetons[i] == jetons[j] || Generiques.Contains(jetons[i]) || Generiques.Contains(jetons[j]);
                if (fusion) parent[Racine(i)] = Racine(j);
            }

        var groupes = Enumerable.Range(0, mobiles.Count).GroupBy(Racine).Select(g => g.Select(i => mobiles[i]).ToList()).ToList();
        var composant = labo.GetComponent<ObjetsAttrapables>() ?? labo.AddComponent<ObjetsAttrapables>();
        composant.groupes = new List<ObjetsAttrapables.Groupe>();
        var compteNoms = new Dictionary<string, int>();
        foreach (var g in groupes.OrderBy(g => g[0].transform.parent.name).ThenBy(g => g[0].bounds.center.x))
        {
            Bounds b = g[0].bounds;
            foreach (var r in g) b.Encapsulate(r.bounds);
            string nom = NomGroupe(g, b);
            compteNoms[nom] = compteNoms.TryGetValue(nom, out int n) ? n + 1 : 1;
            float volume = b.size.x * b.size.y * b.size.z;
            composant.groupes.Add(new ObjetsAttrapables.Groupe
            {
                nom = $"{nom}_{compteNoms[nom]}",
                pieces = g.Select(r => r.transform).ToArray(),
                masse = Mathf.Clamp(volume * 250f, 0.1f, 12f),
                petit = Mathf.Max(b.size.x, b.size.y, b.size.z) < 0.25f,
            });
            foreach (var r in g) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);   // plus de regroupement statique
        }
        EditorUtility.SetDirty(composant);

        log.AppendLine($"{mobiles.Count} pièces mobiles regroupées en {composant.groupes.Count} objets :");
        foreach (var kv in compteNoms.OrderByDescending(k => k.Value)) log.AppendLine($"  {kv.Value} × {kv.Key}");
        foreach (var g in composant.groupes.Where(g => g.pieces.Length > 12))
            log.AppendLine($"  gros groupe : {g.nom} ({g.pieces.Length} pièces)");

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        log.AppendLine($"Scène enregistrée : {ok}");
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    /// <summary>Premier mot du nom de la pièce, sans chiffres : "Cylinder001__0" -> "Cylinder", "flask_with…" -> "flask".</summary>
    static string Jeton(string nom) => Regex.Replace(Regex.Split(nom, @"[ _.#]")[0], @"\d+$", "");

    static string NomGroupe(List<Renderer> g, Bounds b)
    {
        var mats = g.Select(r => r.sharedMaterial != null ? r.sharedMaterial.name : "").ToList();
        if (mats.Any(m => m == "Bone" || m == "Muscular_origin")) return "Squelette";
        if (mats.Any(m => m == "Mat1_binocularMicroscope")) return "Microscope";
        if (mats.Any(m => m.Contains("Copybook"))) return "Cahiers";
        if (mats.Any(m => m == "Chair")) return "ChaiseProf";
        if (mats.Any(m => m == "material_0" || m == "cupboard.002")) return "Chaise";
        if (mats.Any(m => m == "BASE" || m == "METAL")) return "Tabouret";
        if (mats.Any(m => m.StartsWith("VIDRO"))) return "MontageVerrerie";
        if (mats.Any(m => m.StartsWith("MI_Book")) || g.Any(r => r.name.StartsWith("Livre_"))) return "Livre";
        if (mats.Any(m => m.StartsWith("MI_Box"))) return "Carton";
        var jeton = g.Select(r => Jeton(r.name)).FirstOrDefault(j => !Generiques.Contains(j));
        if (jeton != null && NomsFrancais.TryGetValue(jeton, out string fr)) return fr;
        return "Objet";
    }
}
