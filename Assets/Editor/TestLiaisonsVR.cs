using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Test de bout en bout en mode Play (sans casque) : simule le joueur qui choisit une liaison, fait apparaître
/// des atomes, en tient un près d'un autre puis le lâche, et vérifie les liaisons formées.
///   Unity.exe -batchmode -projectPath "..." -executeMethod TestLiaisonsVR.Lancer -logFile test.log
/// (sans -quit : le test quitte Unity lui-même ; code de sortie 0 = tout est passé)
/// </summary>
[InitializeOnLoad]
public static class TestLiaisonsVR
{
    const string Cle = "VirtualChimie.TestLiaisonsVR";
    const double DelaiMax = 180;

    static readonly StringBuilder log = new StringBuilder();
    static readonly List<string> erreursJeu = new List<string>();
    static int reussis, echecs;
    static IEnumerator scenario;
    static double reprise, debut;

    static TestLiaisonsVR()
    {
        if (SessionState.GetBool(Cle, false))
            EditorApplication.playModeStateChanged += Etat;
    }

    [MenuItem("Virtual Chimie/Tester les liaisons (mode Play)")]
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        SessionState.SetBool(Cle, true);
        EditorApplication.playModeStateChanged -= Etat;
        EditorApplication.playModeStateChanged += Etat;
        EditorApplication.isPlaying = true;
    }

    static void Etat(PlayModeStateChange etat)
    {
        if (etat != PlayModeStateChange.EnteredPlayMode) return;
        Application.logMessageReceived += Journal;
        scenario = Scenario();
        debut = reprise = EditorApplication.timeSinceStartup;
        EditorApplication.update += Avancer;
    }

    static void Journal(string message, string pile, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception) && !message.Contains("XR") && !message.Contains("OpenXR"))
            erreursJeu.Add($"{type}: {message.Split('\n')[0]}");
    }

    static void Avancer()
    {
        double maintenant = EditorApplication.timeSinceStartup;
        if (maintenant - debut > DelaiMax) { Verifier(false, "délai maximal dépassé"); Fin(); return; }
        if (maintenant < reprise) return;
        bool continuer;
        try { continuer = scenario.MoveNext(); }
        catch (System.Exception e) { Verifier(false, "exception dans le scénario : " + e); continuer = false; }
        if (!continuer) { Fin(); return; }
        reprise = maintenant + (scenario.Current is float s ? s : 0f);
    }

    static void Fin()
    {
        EditorApplication.update -= Avancer;
        Application.logMessageReceived -= Journal;
        SessionState.EraseBool(Cle);
        log.AppendLine($"\nErreurs/exceptions du jeu pendant le test : {erreursJeu.Count}");
        foreach (var e in erreursJeu.Distinct().Take(15)) log.AppendLine("   " + e);
        log.AppendLine($"RÉSULTAT : {reussis} réussi(s), {echecs} échec(s)");
        Debug.Log("[TestLiaisons]\n" + log);
        EditorApplication.Exit(echecs == 0 ? 0 : 1);
    }

    static void Verifier(bool ok, string quoi)
    {
        if (ok) reussis++; else echecs++;
        log.AppendLine($"{(ok ? "OK   " : "ÉCHEC")} {quoi}");
    }

    // ---------------------------------------------------------------- scénario

    static IEnumerator Scenario()
    {
        yield return 2f;
        var menu = MenuManager.Instance;
        var am = Object.FindObjectOfType<AtomManager>();
        Verifier(menu != null && am != null, "MenuManager et AtomManager présents");
        if (menu == null || am == null) yield break;
        Vector3 spawn = am.SpawnPoint.position;

        // ---- 0. Zone d'interaction dans la salle (le tableau était sauvé à 70 m sans qu'on le voie)
        var racines = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        var labo = racines.FirstOrDefault(g => g.name == "NouveauLabo");
        if (labo != null)
        {
            Bounds salle = Englober(labo);
            foreach (string nom in new[] { "Table périodique", "MainMenu", "SubMenu" })
            {
                var g = racines.FirstOrDefault(r => r.name == nom);
                bool dedans = g != null && salle.Contains(Englober(g).center);
                Verifier(dedans, $"'{nom}' dans la salle ({(g != null ? Englober(g).center.ToString() : "introuvable")})");
            }
            Verifier(salle.Contains(spawn), $"point d'apparition dans la salle ({spawn})");
        }

        // ---- 1. Covalente : H + O + H -> H₂O
        log.AppendLine("\n-- Liaison covalente (H, O, H)");
        menu.OnLiaisonCovalenteClicked();
        yield return 0.5f;
        am.ShowAtomByName("Hydrogen"); am.ShowAtomByName("Oxygen"); am.ShowAtomByName("Hydrogen");
        yield return 1.5f;
        var a = am.GetActiveAtoms();
        Verifier(a.Count == 3, $"3 atomes apparus ({a.Count})");
        if (a.Count < 3) yield break;
        GameObject h1 = a[0], o = a[1], h2 = a[2];
        Verifier(EcartMin(a) >= 1.1f, $"atomes côte à côte, écart min {EcartMin(a):0.00} m (avant : tous au même point)");
        foreach (var x in a)
        {
            Verifier(RayonPrise(x) >= 0.079f, $"{x.name} : collider de prise {RayonPrise(x) * 100:0} cm de rayon (avant : 2 cm)");
            Verifier(x.GetComponent<AtomController>() != null && x.GetComponent<IonAtomController>() == null, $"{x.name} : script covalent seul");
        }
        Verifier(a.All(x => Cov(x).liaisonsActives == 0), "aucune liaison spontanée à l'apparition");

        Tenir(h1, Pres(o, h1, 0.75f));   // tenu à 75 cm : l'O libre est attiré vers la main
        yield return 3f;
        Verifier(Cov(h1).liaisonsActives == 1 && Cov(o).liaisonsActives == 1, $"H–O formée par attraction (liaisons H={Cov(h1).liaisonsActives}, O={Cov(o).liaisonsActives})");
        Lacher(h1);
        yield return 0.3f;
        Verifier(Rb(h1).isKinematic, "H lié reste figé après le lâcher");

        Tenir(h2, Pres(o, h2, 0.45f));
        yield return 1.5f;
        Verifier(Cov(o).liaisonsActives == 2, $"2e liaison O–H (O : {Cov(o).liaisonsActives}/2)");
        Lacher(h2);
        var noms = Object.FindObjectsOfType<TMPro.TextMeshPro>().Select(t => t.text).Where(t => t.Contains("O")).ToList();
        log.AppendLine($"      noms affichés contenant O : {string.Join(" | ", noms)}");

        Tenir(h2, Pres(o, h2, 2.5f));    // on tire l'atome au loin : la liaison casse
        yield return 1f;
        Lacher(h2);
        yield return 0.3f;
        Verifier(Cov(h2).liaisonsActives == 0 && !Rb(h2).isKinematic, "liaison rompue en tirant, l'atome est libre au lâcher (avant : restait figé)");

        // ---- 2. Ionique : Na + Cl (prefabs déjà configurés)
        log.AppendLine("\n-- Liaison ionique (Na, Cl)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.5f;
        am.ShowAtomByName("Sodium"); am.ShowAtomByName("Chlore");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 2)
        {
            GameObject na = a[0], cl = a[1];
            Verifier(a.All(x => x.GetComponent<IonAtomController>() != null && x.GetComponent<AtomController>() == null), "Na et Cl : script ionique seul");
            Verifier(!Ion(na).estIon && !Ion(cl).estIon, $"pas de transfert spontané (écart {EcartMin(a):0.00} m ; avant : attraction à 4 m)");
            Tenir(na, Pres(cl, na, 0.4f));
            yield return 6f;
            Verifier(Ion(na).chargeFormelle == 1 && Ion(cl).chargeFormelle == -1, $"transfert d'électron : Na{Ion(na).chargeFormelle:+0;-0}, Cl{Ion(cl).chargeFormelle:+0;-0}");
            Verifier(RayonPrise(cl) < 0.35f, $"collider de Cl⁻ raisonnable : {RayonPrise(cl) * 100:0} cm (avant : ~1,8 m)");
            Lacher(na);
        }
        else Verifier(false, $"2 atomes ioniques apparus ({a.Count})");

        // ---- 3. Ionique, éléments sans script dans le prefab : K + Br
        log.AppendLine("\n-- Liaison ionique, scripts ajoutés à l'apparition (K, Br)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.5f;
        am.ShowAtomByName("Potassium"); am.ShowAtomByName("Brome");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 2 && a.All(x => x.GetComponent<IonAtomController>() != null))
        {
            Verifier(Ion(a[0]).elementSymbol == "K" && Ion(a[1]).elementSymbol == "Br", $"données ioniques : {Ion(a[0]).elementSymbol}, {Ion(a[1]).elementSymbol}");
            Tenir(a[0], Pres(a[1], a[0], 0.4f));
            yield return 6f;
            Verifier(Ion(a[0]).estIon && Ion(a[1]).estIon, $"K⁺ Br⁻ formés ({Ion(a[0]).chargeFormelle:+0;-0} / {Ion(a[1]).chargeFormelle:+0;-0})");
            Lacher(a[0]);
        }
        else Verifier(false, "K et Br ont reçu le script ionique");

        // ---- 4. Covalente, élément sans script dans le prefab : N + H
        log.AppendLine("\n-- Liaison covalente, script ajouté à l'apparition (N, H)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonCovalenteClicked(); yield return 0.5f;
        am.ShowAtomByName("Azote"); am.ShowAtomByName("Hydrogen");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 2 && a[0].GetComponent<AtomController>() != null)
        {
            GameObject n = a[0], h = a[1];
            Verifier(Cov(n).valence == 3, $"azote : valence {Cov(n).valence}");
            Verifier(Vector3.Distance(CentreNoyau(n), n.transform.position) < 0.05f, $"azote recentré (noyau à {Vector3.Distance(CentreNoyau(n), n.transform.position) * 100:0} cm du pivot ; avant : 180 m)");
            Tenir(h, Pres(n, h, 0.45f));
            yield return 1.5f;
            Verifier(Cov(n).liaisonsActives == 1, "N–H formée");
            Lacher(h);
        }
        else Verifier(false, "l'azote a reçu le script covalent");

        // ---- 5. Visualisation : prefabs décalés (Azote, Fer, Hélium)
        log.AppendLine("\n-- Visualisation (prefabs aux noyaux décalés)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnVisualiserAtomeClicked(); yield return 0.5f;
        foreach (string nom in new[] { "Azote", "Fer", "Helium", "Uranium" })
        {
            am.ShowAtomByName(nom);
            yield return 0.5f;
            var at = am.GetActiveAtoms().LastOrDefault();
            if (at == null) { Verifier(false, $"{nom} apparu"); continue; }
            float d = Vector3.Distance(CentreNoyau(at), spawn);
            float taille = TailleVisuelle(at);
            Verifier(d < 0.05f && taille > 0.1f && taille < 0.6f, $"{nom} : noyau à {d * 100:0} cm du point d'apparition, {taille * 100:0} cm de large");
        }
        menu.OnQuitterClicked();
        yield return 0.5f;
    }

    // ---------------------------------------------------------------- outils

    static AtomController Cov(GameObject g) => g.GetComponent<AtomController>();
    static IonAtomController Ion(GameObject g) => g.GetComponent<IonAtomController>();
    static Rigidbody Rb(GameObject g) => g.GetComponent<Rigidbody>();

    static Vector3 Pres(GameObject cible, GameObject depuis, float distance)
    {
        Vector3 dir = depuis.transform.position - cible.transform.position;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.right;
        return cible.transform.position + dir.normalized * distance;
    }

    // Comme une main XR : l'objet tenu est cinématique et suit la main
    static void Tenir(GameObject g, Vector3 position)
    {
        Rb(g).isKinematic = true;
        g.transform.position = position;
        Physics.SyncTransforms();
    }

    // Appelle le gestionnaire de lâcher d'AtomeVR (ce que fait l'événement selectExited du grab)
    static void Lacher(GameObject g)
    {
        var vr = g.GetComponent<AtomeVR>();
        typeof(AtomeVR).GetMethod("AuLacher", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(vr, new object[] { null });
    }

    static float EcartMin(List<GameObject> atomes)
    {
        float m = float.MaxValue;
        for (int i = 0; i < atomes.Count; i++)
            for (int j = i + 1; j < atomes.Count; j++)
                m = Mathf.Min(m, Vector3.Distance(atomes[i].transform.position, atomes[j].transform.position));
        return m;
    }

    static float RayonPrise(GameObject g)
    {
        float e = Mathf.Abs(g.transform.lossyScale.x);
        var c = g.GetComponent<Collider>();
        if (c is SphereCollider s) return s.radius * e;
        if (c is BoxCollider b) return b.size.x * e / 2f;
        return 0f;
    }

    static IEnumerable<MeshRenderer> Rendus(GameObject g) =>
        g.GetComponentsInChildren<MeshRenderer>().Where(r => r.bounds.size.sqrMagnitude > 0 && !r.name.ToLower().Contains("nom_atome"));

    static Vector3 CentreNoyau(GameObject g)
    {
        var n = Rendus(g).FirstOrDefault(r => r.name.ToLower().Contains("noyau") || r.name.ToLower().Contains("nucleus"));
        return n != null ? n.bounds.center : g.transform.position;
    }

    static Bounds Englober(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static float TailleVisuelle(GameObject g)
    {
        var rs = Rendus(g).ToList();
        if (rs.Count == 0) return 0f;
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return Mathf.Max(b.size.x, b.size.z);
    }
}
