using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Mode Play, sans casque : fait apparaître CHAQUE élément en mode visualisation et vérifie qu'il est
/// centré sur le point d'apparition (noyau et visuel d'ensemble) avec une taille cohérente, une seconde
/// après l'apparition (animations et physique comprises).
///   Unity.exe -batchmode -projectPath "..." -executeMethod TestVisualisationAtomes.Lancer -logFile visu.log
/// </summary>
[InitializeOnLoad]
public static class TestVisualisationAtomes
{
    const string Cle = "VirtualChimie.TestVisualisationAtomes";
    const float Tolerance = 0.05f;   // m
    const float Attente = 1.0f;      // s après l'apparition

    static readonly StringBuilder log = new StringBuilder();
    static int reussis, echecs;
    static IEnumerator scenario;
    static double reprise, debut;

    static TestVisualisationAtomes()
    {
        if (SessionState.GetBool(Cle, false)) EditorApplication.playModeStateChanged += Etat;
    }

    [MenuItem("Virtual Chimie/Tester la visualisation de tous les atomes (mode Play)")]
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
        scenario = Scenario();
        debut = reprise = EditorApplication.timeSinceStartup;
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        double t = EditorApplication.timeSinceStartup;
        if (t - debut > 600) { log.AppendLine("délai dépassé"); echecs++; Fin(); return; }
        if (t < reprise) return;
        bool encore;
        try { encore = scenario.MoveNext(); }
        catch (System.Exception e) { log.AppendLine("exception : " + e); echecs++; encore = false; }
        if (!encore) { Fin(); return; }
        reprise = t + (scenario.Current is float s ? s : 0f);
    }

    static void Fin()
    {
        EditorApplication.update -= Avancer;
        SessionState.EraseBool(Cle);
        log.AppendLine($"RÉSULTAT : {reussis} réussi(s), {echecs} échec(s)");
        Debug.Log("[TestVisu]\n" + log);
        if (Application.isBatchMode) EditorApplication.Exit(echecs == 0 ? 0 : 1);
        else EditorApplication.isPlaying = false;
    }

    static IEnumerator Scenario()
    {
        yield return 2f;
        var menu = MenuManager.Instance;
        var am = Object.FindObjectOfType<AtomManager>();
        if (menu == null || am == null) { log.AppendLine("MenuManager/AtomManager introuvable"); echecs++; yield break; }
        Vector3 spawn = am.SpawnPoint.position;
        log.AppendLine($"Point d'apparition : {spawn}  ({am.elementNames.Length} éléments)");
        menu.OnVisualiserAtomeClicked();
        yield return 0.5f;

        foreach (string nom in am.elementNames.Distinct())
        {
            am.ShowAtomByName(nom);
            yield return Attente;
            var at = am.GetActiveAtoms().LastOrDefault();
            if (at == null) { echecs++; log.AppendLine($"ÉCHEC {nom} : rien n'est apparu"); continue; }

            var rendus = at.GetComponentsInChildren<Renderer>()
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.bounds.size.sqrMagnitude > 0 && !Etiquette(r.name)).ToList();
            var noyau = rendus.FirstOrDefault(r => Contient(r.name, "noyau", "nucleus"));
            Bounds b = rendus.Count > 0 ? rendus[0].bounds : new Bounds(at.transform.position, Vector3.zero);
            foreach (var r in rendus) b.Encapsulate(r.bounds);

            var rb = at.GetComponent<Rigidbody>();
            float vitesse = rb != null ? rb.velocity.magnitude : 0f;
            if (vitesse > 0.005f)
            {
                yield return 5f;   // dérive : on regarde où il est 5 s plus tard
                log.AppendLine($"      DÉRIVE {nom} : {vitesse * 100:0.0} cm/s à 1 s, pivot à {Vector3.Distance(at.transform.position, spawn) * 100:0} cm à 6 s (cinématique={rb.isKinematic})");
            }
            float dPivot = Vector3.Distance(at.transform.position, spawn);
            float dNoyau = noyau != null ? Vector3.Distance(noyau.bounds.center, spawn) : -1f;
            float dVisuel = Vector3.Distance(b.center, spawn);
            float taille = Mathf.Max(b.size.x, b.size.y, b.size.z);
            bool ok = dPivot < Tolerance && dVisuel < Mathf.Max(Tolerance, taille * 0.25f) && (noyau == null || dNoyau < Tolerance)
                      && taille > 0.08f && taille < 0.8f;
            if (ok) reussis++; else echecs++;
            string types = string.Join(",", rendus.Select(r => r.GetType().Name).Distinct());
            log.AppendLine($"{(ok ? "OK   " : "ÉCHEC")} {nom,-12} pivot {dPivot * 100,5:0} cm | noyau {(noyau != null ? (dNoyau * 100).ToString("0") + " cm" : "ABSENT"),7} | visuel {dVisuel * 100,6:0} cm | taille {taille * 100,5:0} cm | {rendus.Count} rendus ({types})"
                + (ok ? "" : $" centre={b.center} échelle={at.transform.localScale.x:0.####}"));
            if (!ok)
                foreach (var r in rendus.OrderByDescending(r => Vector3.Distance(r.bounds.center, spawn)).Take(3))
                    log.AppendLine($"        loin : '{Chemin(r.transform, at.transform)}' à {Vector3.Distance(r.bounds.center, spawn):0.00} m, taille {r.bounds.size}");
        }
        // ---- Le joueur marche vers le tableau en passant par le point d'apparition
        log.AppendLine("\n-- Le joueur traverse le point d'apparition (capsule du XR Origin)");
        am.ShowAtomByName("Uranium");
        yield return 0.5f;
        var atome = am.GetActiveAtoms().LastOrDefault();
        var cc = Object.FindObjectOfType<CharacterController>();
        if (atome != null && cc != null)
        {
            Vector3 departRig = cc.transform.position;
            cc.enabled = false;
            cc.transform.position = new Vector3(spawn.x, departRig.y, spawn.z - 1.2f);
            cc.enabled = true;
            for (int i = 0; i < 60; i++)   // 2,4 m en 1,2 s, comme un joueur qui avance
            {
                cc.Move(Vector3.forward * 0.04f);
                yield return 0.02f;
            }
            yield return 2f;
            float d = Vector3.Distance(atome.transform.position, spawn);
            bool ok = d < Tolerance;
            if (ok) reussis++; else echecs++;
            log.AppendLine($"{(ok ? "OK   " : "ÉCHEC")} après le passage du joueur, l'atome est à {d * 100:0} cm du point d'apparition ({atome.transform.position})");
            cc.enabled = false; cc.transform.position = departRig; cc.enabled = true;

            // Le joueur bute contre un obstacle bas (pied de chaise, livre posé par terre) : il reste au sol
            var sol = cc.GetComponent<SolJoueur>();
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.transform.localScale = new Vector3(0.8f, 0.2f, 0.4f);
            obstacle.transform.position = new Vector3(departRig.x, departRig.y + 0.1f, departRig.z + 0.6f);
            obstacle.transform.rotation = Quaternion.Euler(-12f, 0f, 0f);   // bord en pente : la capsule glissait dessus
            float yMax = departRig.y;
            for (int i = 0; i < 50; i++)
            {
                cc.Move(Vector3.forward * 0.04f + Physics.gravity * 0.02f * 0.02f);
                yield return 0.02f;
                yMax = Mathf.Max(yMax, cc.transform.position.y);
            }
            yield return 0.1f;
            float dy = cc.transform.position.y - departRig.y;
            var bouge = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.ContinuousMoveProviderBase>();
            ok = sol != null && Mathf.Abs(dy) < 0.01f && cc.stepOffset <= SolJoueur.MarcheMax + 1e-4f && bouge.Length > 0 && bouge.All(m => m.useGravity);
            if (ok) reussis++; else echecs++;
            log.AppendLine($"{(ok ? "OK   " : "ÉCHEC")} contre un obstacle bas, le joueur reste au sol (écart {dy * 100:0.0} cm, monté au plus de {(yMax - departRig.y) * 100:0.0} cm avant correction ; marche {cc.stepOffset:0.00} m, gravité {string.Join("/", bouge.Select(m => m.useGravity))})");
            Object.Destroy(obstacle);

            // Un atome par terre ne soulève pas le joueur : la capsule le traverse
            var col = atome.GetComponentInChildren<Collider>();
            sol?.IgnorerObjets();
            ok = col != null && Physics.GetIgnoreCollision(cc, col);
            if (ok) reussis++; else echecs++;
            log.AppendLine($"{(ok ? "OK   " : "ÉCHEC")} la capsule du joueur traverse les atomes et objets attrapables");
            cc.enabled = false; cc.transform.position = departRig; cc.enabled = true;
        }
        else log.AppendLine($"(passage non testé : atome={atome != null}, CharacterController={cc != null})");

        menu.OnQuitterClicked();
        yield return 0.5f;
    }

    static bool Etiquette(string n) => Contient(n, "nom_atome", "nametext", "label");
    static bool Contient(string n, params string[] mots) => mots.Any(m => n.ToLowerInvariant().Contains(m));
    static string Chemin(Transform t, Transform racine) => t == racine ? t.name : Chemin(t.parent, racine) + "/" + t.name;
}
