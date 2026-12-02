using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Reproduit en mode Play les retours faits dans le casque :
///  A. covalente : H + H, puis on approche O -> quelle suite de liaisons et quelle explication ?
///  B. hydrogène : ce qui apparaît quand on clique O ;
///  C. ionique : objets visibles créés pendant une liaison Na–Cl (rayon violet / rose ?).
/// </summary>
[InitializeOnLoad]
public static class TestRetoursUtilisateur
{
    const string Cle = "VirtualChimie.TestRetoursUtilisateur";
    static readonly StringBuilder log = new StringBuilder("[Retours]\n");
    static IEnumerator scenario;
    static double reprise;

    static TestRetoursUtilisateur()
    {
        if (SessionState.GetBool(Cle, false)) EditorApplication.playModeStateChanged += Etat;
    }

    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        SessionState.SetBool(Cle, true);
        EditorApplication.playModeStateChanged += Etat;
        EditorApplication.isPlaying = true;
    }

    static void Etat(PlayModeStateChange e)
    {
        if (e != PlayModeStateChange.EnteredPlayMode) return;
        Application.logMessageReceived += (m, p, t) =>
        {
            if (t == LogType.Exception || t == LogType.Error) log.AppendLine("   ERREUR JEU : " + m.Split('\n')[0]);
        };
        scenario = Scenario();
        reprise = EditorApplication.timeSinceStartup;
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        if (EditorApplication.timeSinceStartup < reprise) return;
        bool suite;
        try { suite = scenario.MoveNext(); } catch (System.Exception ex) { log.AppendLine("EXCEPTION " + ex); suite = false; }
        if (suite) { reprise = EditorApplication.timeSinceStartup + (scenario.Current is float f ? f : 0f); return; }
        EditorApplication.update -= Avancer;
        SessionState.EraseBool(Cle);
        Debug.Log(log.ToString());
        EditorApplication.Exit(0);
    }

    static int dernierCompteur;
    static void Evenements(string quand)
    {
        var ex = ExplicationLiaison.Derniere;
        string bilan = ex.HasValue ? System.Text.RegularExpressions.Regex.Replace(ex.Value.corps.Split('\n').Last(), "<[^>]+>", "") : "-";
        log.AppendLine($"  {quand} : sons {RetourSensoriel.Compteur - dernierCompteur} (dernier {RetourSensoriel.Dernier}), " +
                       $"explication « {ex?.grand} / {ex?.titre} » bilan « {bilan} »");
        dernierCompteur = RetourSensoriel.Compteur;
    }

    static IEnumerator Scenario()
    {
        yield return 2f;
        var menu = MenuManager.Instance;
        var am = Object.FindObjectOfType<AtomManager>();
        var cov = Object.FindObjectOfType<CovalentBondSystem>();
        var rig = Object.FindObjectsOfType<Transform>().First(t => t.name.StartsWith("XR Origin"));
        Camera.main.transform.position = rig.position + Vector3.up * 1.6f;
        var cases = Object.FindObjectsOfType<AtomClickable>().Where(c => !c.isInScene).ToList();
        void Cliquer(string n) => cases.First(c => c.elementName == n).SelectElementFromTable();

        // ---- A
        log.AppendLine("-- A. Covalente : H + H, puis O");
        foreach (var p in am.atomPrefabs.Where(p => p.name == "Hydrogen" || p.name == "Oxygen"))
        {
            var ac = p.GetComponent<AtomController>();
            log.AppendLine($"  prefab {p.name} : AtomController={(ac != null ? $"valence {ac.valence}, priorité {ac.prioriteLiaison}" : "aucun")}");
        }
        menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
        Cliquer("Hydrogen"); Cliquer("Hydrogen"); Cliquer("Oxygen");
        yield return 1.5f;
        var a = am.GetActiveAtoms();
        GameObject h1 = a[0], h2 = a[1], o = a[2];
        foreach (var x in a) log.AppendLine($"  {x.name} : valence {x.GetComponent<AtomController>().valence}, priorité {x.GetComponent<AtomController>().prioriteLiaison}");
        dernierCompteur = RetourSensoriel.Compteur;
        Tenir(h2, Pres(h1, h2, 0.4f)); yield return 1.5f; Lacher(h2);
        Evenements("H + H");
        log.AppendLine($"     étiquette : {Plat(cov.TexteMoleculeDe(h1.GetComponent<AtomController>()))}");
        Tenir(o, Pres(h1, o, 0.4f)); yield return 2.5f; Lacher(o);
        Evenements("O approché de H₂");
        foreach (var x in a) log.AppendLine($"     {x.name} : liaisons {x.GetComponent<AtomController>().liaisonsActives}, étiquette « {Plat(cov.TexteMoleculeDe(x.GetComponent<AtomController>()))} »");
        yield return 3f;
        Evenements("3 s plus tard");
        var exA = ExplicationLiaison.Derniere;
        log.AppendLine($"  explication finale : {Plat(exA?.corps)}");
        foreach (var x in a) log.AppendLine($"     {x.name} : liaisons {x.GetComponent<AtomController>().liaisonsActives}, pos {x.transform.position:F2}");

        // ---- B
        log.AppendLine("-- B. Hydrogène : clic sur O");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonHydrogeneClicked(); yield return 0.3f;
        Cliquer("Oxygen"); yield return 1f;
        log.AppendLine($"  atomes {am.GetActiveAtomCount()} (un O isolé attendu), explication {(ExplicationLiaison.Derniere.HasValue ? ExplicationLiaison.Derniere.Value.titre : "aucune")}");

        // ---- C
        log.AppendLine("-- C. Ionique Na + Cl : objets visibles créés");
        menu.OnQuitterClicked(); yield return 1f;
        var avant = Object.FindObjectsOfType<Renderer>().ToList();
        menu.OnLiaisonIoniqueClicked(); yield return 0.3f;
        Cliquer("Sodium"); Cliquer("Chlore"); yield return 1.5f;
        a = am.GetActiveAtoms();
        Tenir(a[0], Pres(a[1], a[0], 0.4f));
        for (int i = 0; i < 6; i++)
        {
            yield return 1f;
            var nouveaux = Object.FindObjectsOfType<Renderer>().Where(r => !avant.Contains(r) && !a.Any(x => r.transform.IsChildOf(x.transform)) ).ToList();
            var ions = a.SelectMany(x => x.GetComponentsInChildren<Renderer>()).Where(r => r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer).ToList();
            log.AppendLine($"  t={i + 1}s : {string.Join(" | ", nouveaux.Concat(ions).Select(r => $"{r.GetType().Name} '{r.name}' mat={(r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "AUCUN")} bornes {r.bounds.center:F1}/{r.bounds.size:F1}"))}");
        }
        foreach (var ps in a.SelectMany(x => x.GetComponentsInChildren<ParticleSystem>()))
            log.AppendLine($"  particules '{ps.name}' : {ps.particleCount} vivantes, émission {ps.emission.enabled}, rayon {ps.shape.radius}, vitesse {ps.main.startSpeed.constant}, monde {ps.main.simulationSpace}");
        Apercu("retour_ionique", (a[0].transform.position + a[1].transform.position) / 2f);
        Lacher(a[0]);
        menu.OnQuitterClicked();
        yield return 0.5f;
    }

    static string Plat(string s) => s == null ? "-" : System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", "").Replace("\n", " / ");

    static Vector3 Pres(GameObject cible, GameObject depuis, float d)
    {
        Vector3 dir = depuis.transform.position - cible.transform.position;
        return cible.transform.position + dir.normalized * d;
    }

    static void Tenir(GameObject g, Vector3 p) { g.GetComponent<Rigidbody>().isKinematic = true; g.transform.position = p; Physics.SyncTransforms(); }

    static void Lacher(GameObject g) =>
        typeof(AtomeVR).GetMethod("AuLacher", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(g.GetComponent<AtomeVR>(), new object[] { null });

    static void Apercu(string nom, Vector3 cible)
    {
        Directory.CreateDirectory("Builds/Apercus/Retours");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * 0.75f;
        var go = new GameObject("__Cam"); var c = go.AddComponent<Camera>();
        c.fieldOfView = 90f; c.nearClipPlane = 0.02f; c.stereoTargetEye = StereoTargetEyeMask.None;
        go.transform.position = Camera.main.transform.position; go.transform.LookAt(cible);
        var rt = new RenderTexture(1280, 720, 24); c.targetTexture = rt; c.Render();
        RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        File.WriteAllBytes($"Builds/Apercus/Retours/{nom}.png", t.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(t);
    }
}
