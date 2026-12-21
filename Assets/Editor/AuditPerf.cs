using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Audit de performance en mode Play, avec les réglages de qualité du Quest (« Mobile ») : ce que la caméra du joueur
/// doit dessiner (triangles, appels, lumières), les textures et meshes les plus lourds, et le temps des scripts par activité.
/// Les durées sont celles du PC : elles servent à comparer (avant / après, une activité à l'autre), pas à prédire le casque.
///   Unity.exe -batchmode -projectPath "..." -executeMethod AuditPerf.Lancer -logFile audit.log
/// </summary>
[InitializeOnLoad]
public static class AuditPerf
{
    const string Cle = "VirtualChimie.AuditPerf";
    static readonly StringBuilder log = new StringBuilder();
    static IEnumerator scenario;
    static double reprise;
    static int imagesAPasser;

    static AuditPerf()
    {
        if (SessionState.GetBool(Cle, false)) EditorApplication.playModeStateChanged += Etat;
    }

    [MenuItem("Virtual Chimie/Auditer les performances (mode Play)")]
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
        QualitySettings.SetQualityLevel(0, true);   // « Mobile », le niveau du Quest
        scenario = Scenario();
        reprise = EditorApplication.timeSinceStartup + 2;
        EditorApplication.update += Avancer;
    }

    static void Avancer()
    {
        if (EditorApplication.timeSinceStartup < reprise) return;
        bool suite;
        try { suite = scenario.MoveNext(); } catch (System.Exception e) { log.AppendLine("EXCEPTION " + e); suite = false; }
        if (suite) { reprise = EditorApplication.timeSinceStartup + (scenario.Current is float f ? f : 0f); return; }
        EditorApplication.update -= Avancer;
        SessionState.EraseBool(Cle);
        Debug.Log("[AuditPerf]\n" + log + "[FinAudit]");
        EditorApplication.Exit(0);
    }

    static string N(double x, string f = "0.00") => x.ToString(f, CultureInfo.InvariantCulture);

    static IEnumerator Scenario()
    {
        Eleves.PourTests();
        var menu = MenuManager.Instance;
        var am = Object.FindObjectOfType<AtomManager>();
        var cases = Object.FindObjectsOfType<AtomClickable>().Where(c => !c.isInScene).ToList();
        var rig = Object.FindObjectsOfType<Transform>().First(t => t.name.StartsWith("XR Origin"));
        Camera.main.transform.SetPositionAndRotation(rig.position + Vector3.up * 1.6f, Quaternion.identity);
        yield return 1f;

        Contenu();
        Rendu("au repos, menu ouvert", am.SpawnPoint.position);
        foreach (var x in Mesurer("repos, menu ouvert")) yield return x;

        menu.OnLiaisonCovalenteClicked(); yield return 0.5f;
        foreach (var nom in new[] { "Carbone", "Hydrogen", "Hydrogen", "Hydrogen", "Hydrogen", "Oxygen", "Hydrogen", "Hydrogen" })
        { cases.First(c => c.elementName == nom).SelectElementFromTable(); yield return 0.2f; }
        yield return 1f;
        Rendu($"liaison covalente, {am.GetActiveAtomCount()} atomes", am.SpawnPoint.position);
        foreach (var x in Mesurer($"covalente, {am.GetActiveAtomCount()} atomes")) yield return x;

        menu.OnQuitterClicked(); yield return 0.5f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.5f;
        foreach (var nom in new[] { "Sodium", "Chlore", "Sodium", "Chlore", "Magnesium", "Chlore", "Chlore" })
        { cases.First(c => c.elementName == nom).SelectElementFromTable(); yield return 0.2f; }
        yield return 1f;
        Rendu($"liaison ionique, {am.GetActiveAtomCount()} atomes", am.SpawnPoint.position);
        foreach (var x in Mesurer($"ionique, {am.GetActiveAtomCount()} atomes")) yield return x;

        menu.OnQuitterClicked(); yield return 0.5f;
        menu.OnVisualiserAtomeClicked(); yield return 0.3f;
        cases.First(c => ElementsChimiques.Trouver(c.elementName)?.Symbole == "U").SelectElementFromTable(); yield return 1f;
        Rendu("visualisation de l'uranium et sa fiche", am.SpawnPoint.position);
        foreach (var x in Mesurer("uranium et sa fiche")) yield return x;

        menu.OnQuitterClicked(); yield return 0.5f;
        Defis.AllerA(menu, 1, 9); yield return 1.5f;
        Rendu($"défi eau oxygénée, {am.GetActiveAtomCount()} atomes", am.SpawnPoint.position);
        foreach (var x in Mesurer($"défi de réaction, {am.GetActiveAtomCount()} atomes")) yield return x;

        menu.OnQuitterClicked(); yield return 0.5f;
        Tutoriel.Demarrer(menu); yield return 0.5f;
        menu.ToggleMenuVisibility(); menu.OnVisualiserAtomeClicked(); yield return 0.3f;
        foreach (var x in Mesurer("tutoriel")) yield return x;
        Tutoriel.Arreter();
    }

    // ---------- Contenu de la scène ----------

    static void Contenu()
    {
        var rendus = Object.FindObjectsOfType<Renderer>().Where(r => r.enabled).ToArray();
        log.AppendLine($"== Scène : {rendus.Length} rendus actifs, {rendus.Count(r => r.isPartOfStaticBatch)} en lot statique, " +
                       $"{rendus.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)} projettent une ombre, " +
                       $"{rendus.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count()} matériaux");
        log.AppendLine("Shaders : " + string.Join(" ; ", rendus.SelectMany(r => r.sharedMaterials).Where(m => m != null).GroupBy(m => m.shader.name)
            .OrderByDescending(g => g.Count()).Select(g => $"{g.Key} ×{g.Count()} ({g.Distinct().Count()} mat., {g.Distinct().Count(m => m.renderQueue >= 3000)} transp., {g.Distinct().Count(m => m.enableInstancing)} inst.)")));
        log.AppendLine($"Lumières : " + string.Join(" ; ", Object.FindObjectsOfType<Light>().Where(l => l.enabled)
            .Select(l => $"{l.name} {l.type} {l.lightmapBakeType} ombre={l.shadows} portée={N(l.range)} intensité={N(l.intensity)}")));
        log.AppendLine($"Lightmaps : {LightmapSettings.lightmaps.Length}, sondes de réflexion : " +
                       string.Join(", ", Object.FindObjectsOfType<ReflectionProbe>().Select(p => $"{p.name} {p.mode} {p.refreshMode} {p.resolution}")));
        log.AppendLine($"Occlusion calculée : {StaticOcclusionCulling.umbraDataSize} octets ; LODGroup : {Object.FindObjectsOfType<LODGroup>().Length}");
        foreach (var c in Object.FindObjectsOfType<Camera>(true))
        {
            var d = c.GetComponent<UniversalAdditionalCameraData>();
            log.AppendLine($"Caméra {c.name} active={c.isActiveAndEnabled} loin={N(c.farClipPlane)} HDR={c.allowHDR} MSAA={c.allowMSAA} occlusion={c.useOcclusionCulling} " +
                           $"post={d?.renderPostProcessing} AA={d?.antialiasing} ombres={d?.renderShadows} prof={d?.requiresDepthTexture}");
        }
        foreach (var v in Object.FindObjectsOfType<UnityEngine.Rendering.Volume>())
            log.AppendLine($"Volume {v.name} global={v.isGlobal} effets : {string.Join(", ", v.sharedProfile != null ? v.sharedProfile.components.Where(x => x.active).Select(x => x.name) : new string[0])}");
        log.AppendLine("Meshes les plus lourds (triangles × exemplaires) :");
        foreach (var g in Object.FindObjectsOfType<MeshFilter>().Where(f => f.sharedMesh != null && f.GetComponent<Renderer>() is Renderer r && r.enabled)
                     .GroupBy(f => f.sharedMesh).OrderByDescending(g => (long)Tris(g.Key) * g.Count()).Take(22))
            log.AppendLine($"   {Tris(g.Key) * (long)g.Count(),9}  = {Tris(g.Key)} × {g.Count()}  {g.Key.name}  [{g.First().transform.root.name}/{g.First().name}]");
        var textures = new HashSet<Texture>();
        foreach (var m in rendus.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
            foreach (var p in m.GetTexturePropertyNames())
                if (m.GetTexture(p) is Texture t && t != null) textures.Add(t);
        log.AppendLine($"Textures de la scène : {textures.Count}. Les plus grandes :");
        foreach (var t in textures.OrderByDescending(t => (long)t.width * t.height).Take(20))
        {
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
            var a = imp != null ? imp.GetPlatformTextureSettings("Android") : null;
            log.AppendLine($"   {t.width}×{t.height} {t.name} mips={t.mipmapCount} Android : {(a != null && a.overridden ? $"{a.maxTextureSize} {a.format}" : imp != null ? $"défaut {imp.maxTextureSize} {imp.GetAutomaticFormat("Android")}" : "—")}");
        }
    }

    static int Tris(Mesh m) { long n = 0; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return (int)n; }

    static void Rendu(string quoi, Vector3 cible)
    {
        Vector3 oeil = Camera.main.transform.position;
        var sb = new StringBuilder();
        foreach (var (nom, dir) in new[] { ("vers le tableau", cible - oeil), ("à droite", Vector3.right), ("à gauche", Vector3.left), ("derrière", oeil - cible) })
        {
            var go = new GameObject("__Audit"); var c = go.AddComponent<Camera>();
            c.fieldOfView = 90f; c.aspect = 1f; c.nearClipPlane = 0.05f; c.farClipPlane = Camera.main.farClipPlane;
            go.transform.position = oeil; go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
            var plans = GeometryUtility.CalculateFrustumPlanes(c);
            long tris = 0; int rendus = 0, appels = 0; var mats = new HashSet<Material>();
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                if (!r.enabled || !GeometryUtility.TestPlanesAABB(plans, r.bounds)) continue;
                rendus++; appels += r.sharedMaterials.Length;
                foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
                var f = r.GetComponent<MeshFilter>();
                if (r is SkinnedMeshRenderer s && s.sharedMesh != null) tris += Tris(s.sharedMesh);
                else if (f != null && f.sharedMesh != null) tris += r.isPartOfStaticBatch ? 0 : Tris(f.sharedMesh);
            }
            sb.Append($"\n     {nom,-16} {rendus,4} rendus, {appels,4} appels max, {mats.Count,3} matériaux, {tris,8} triangles (hors lots statiques)");
            Object.DestroyImmediate(go);
        }
        log.AppendLine($"-- Rendu, {quoi} :{sb}");
    }

    // ---------- Temps des scripts ----------

    static IEnumerable Mesurer(string quoi)
    {
        var classes = new[] { "AtomController", "AtomManager", "Corbeille", "CovalentBondSystem", "Defis", "EtiquetteFaceJoueur", "FicheElement", "FondEtiquette",
            "IndicateurValence", "IonAtomController", "IonBondSystem", "LiaisonsHydrogene", "MenuManager", "ReactionsChimiques", "RotationCouches", "SolJoueur", "Tutoriel", "ElementHighlighter" };
        var marqueurs = classes.SelectMany(c => new[] { $"{c}.Update() [Invoke]", $"{c}.LateUpdate() [Invoke]" })
            .Concat(new[] { "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "CoroutinesDelayedCalls" });
        var rec = marqueurs.Select(m => (m, r: ProfilerRecorder.StartNew(ProfilerCategory.Scripts, m, 200))).ToList();
        var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 200);
        int debut = Time.frameCount;
        while (Time.frameCount - debut < 150) yield return 0f;
        double Moy(ProfilerRecorder r) { if (r.Count == 0) return 0; double s = 0; for (int i = 0; i < r.Count; i++) s += r.GetSample(i).Value; return s / r.Count; }
        log.AppendLine($"-- Scripts, {quoi} : mémoire allouée {N(Moy(gc) / 1024, "0.0")} Ko/image");
        foreach (var (m, r) in rec.OrderByDescending(x => Moy(x.r)))
            if (Moy(r) > 5000) log.AppendLine($"     {N(Moy(r) / 1e6, "0.000"),8} ms  {m}");
        foreach (var (_, r) in rec) r.Dispose();
        gc.Dispose();
    }
}
