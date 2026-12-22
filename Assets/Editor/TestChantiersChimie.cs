using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Test des trois chantiers en mode Play (sans casque), en passant par les vraies cases du tableau :
///  1. fiche unique des éléments (noms des cases, de l'AtomManager et des prefabs ; formules ; compatibilités) ;
///  2. fiche d'identité en mode visualisation (les 118 cases) ;
///  3. étiquettes, sons et vibrations des liaisons covalentes et ioniques.
/// Enregistre des aperçus dans Builds/Apercus/Chimie.
///   Unity.exe -batchmode -projectPath "..." -executeMethod TestChantiersChimie.Lancer -logFile test.log
/// </summary>
[InitializeOnLoad]
public static class TestChantiersChimie
{
    const string Cle = "VirtualChimie.TestChantiersChimie";
    const double DelaiMax = 560;
    const string DossierApercus = "Builds/Apercus/Chimie";

    static readonly StringBuilder log = new StringBuilder();
    static readonly List<string> erreursJeu = new List<string>();
    static int reussis, echecs;
    static IEnumerator scenario;
    static double reprise, debut;

    static TestChantiersChimie()
    {
        if (SessionState.GetBool(Cle, false))
            EditorApplication.playModeStateChanged += Etat;
    }

    [MenuItem("Virtual Chimie/Tester la fiche des éléments, la visualisation et les liaisons (mode Play)")]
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
        Debug.Log("[TestChimie]\n" + log);
        EditorApplication.Exit(echecs == 0 && erreursJeu.Count == 0 ? 0 : 1);
    }

    static void Verifier(bool ok, string quoi)
    {
        if (ok) reussis++; else echecs++;
        log.AppendLine($"{(ok ? "OK   " : "ÉCHEC")} {quoi}");
    }

    // ---------------------------------------------------------------- scénario

    static IEnumerator Scenario()
    {
        Eleves.PourTests();   // liste d'élèves vide et séparée de la vraie
        yield return 2f;
        var menu = MenuManager.Instance;
        var am = Object.FindObjectOfType<AtomManager>();
        var cov = Object.FindObjectOfType<CovalentBondSystem>();
        var ionique = Object.FindObjectOfType<IonBondSystem>();
        Verifier(menu != null && am != null && cov != null && ionique != null, "MenuManager, AtomManager, CovalentBondSystem et IonBondSystem présents");
        if (menu == null || am == null) yield break;
        var cases = Object.FindObjectsOfType<AtomClickable>().Where(c => !c.isInScene).ToList();

        // Sans casque, la caméra garde la position enregistrée dans la scène (50 m hors de la salle) :
        // on la met là où serait la tête du joueur au départ (dans le casque, le suivi de tête s'en charge).
        var rig = Object.FindObjectsOfType<Transform>().FirstOrDefault(t => t.name.StartsWith("XR Origin"));
        if (Camera.main != null && rig != null)
        {
            Camera.main.transform.position = rig.position + Vector3.up * 1.6f;
            Camera.main.transform.rotation = Quaternion.identity;
        }

        // ================= 1. Fiche unique des éléments
        log.AppendLine("\n-- 1. Fiche unique des éléments");
        var tous = ElementsChimiques.Tous;
        Verifier(tous.Count == 118 && tous.Select((e, i) => e.Z == i + 1).All(x => x), "118 éléments numérotés de 1 à 118");
        Verifier(tous.Select(e => e.Symbole).Distinct().Count() == 118, "symboles tous différents");
        var fauxNoms = am.elementNames.Select((n, i) => (n, i)).Where(x => ElementsChimiques.Trouver(x.n)?.Z != x.i + 1).Select(x => x.n).ToList();
        Verifier(fauxNoms.Count == 0, $"les 118 noms de l'AtomManager sont reconnus au bon numéro atomique {string.Join(", ", fauxNoms)}");
        var fauxPrefabs = am.atomPrefabs.Select((p, i) => (p, i)).Where(x => ElementsChimiques.Trouver(x.p.GetComponent<AtomClickable>()?.elementName)?.Z != x.i + 1).Select(x => x.p.name).ToList();
        Verifier(fauxPrefabs.Count == 0, $"les 118 prefabs sont reconnus au bon numéro atomique {string.Join(", ", fauxPrefabs)}");
        var zCases = cases.Select(c => ElementsChimiques.Trouver(c.elementName)?.Z ?? 0).ToList();
        Verifier(cases.Count == 118 && zCases.Distinct().Count() == 118 && !zCases.Contains(0),
            $"les {cases.Count} cases du tableau désignent 118 éléments différents (non reconnues : {string.Join(", ", cases.Where(c => ElementsChimiques.Trouver(c.elementName) == null).Select(c => c.elementName))})");

        VerifierMolecule(new[] { "H", "O", "H" }, "H<sub>2</sub>O", "eau");
        VerifierMolecule(new[] { "H", "N", "H", "H" }, "NH<sub>3</sub>", "ammoniac");
        VerifierMolecule(new[] { "Cl", "H" }, "HCl", "chlorure d'hydrogène");
        VerifierMolecule(new[] { "O", "C", "O" }, "CO<sub>2</sub>", "dioxyde de carbone");
        VerifierMolecule(new[] { "H", "C", "H", "H", "H" }, "CH<sub>4</sub>", "méthane");
        VerifierMolecule(new[] { "N", "N" }, "N<sub>2</sub>", "diazote");
        VerifierIonique(new[] { ("Na", 1), ("Cl", -1) }, "NaCl", "chlorure de sodium", 0);
        VerifierIonique(new[] { ("Mg", 2), ("O", -2) }, "MgO", "oxyde de magnésium", 0);
        VerifierIonique(new[] { ("Al", 3), ("Al", 3), ("O", -2), ("O", -2), ("O", -2) }, "Al<sub>2</sub>O<sub>3</sub>", "oxyde d'aluminium", 0);
        VerifierIonique(new[] { ("Fe", 2), ("O", -2) }, "FeO", "oxyde de fer (II)", 0);
        var mgcl = FormuleChimique.Ionique(new[] { (E("Mg"), 2), (E("Cl"), -1) });
        Verifier(mgcl.charge == 1 && mgcl.conseil != null && mgcl.conseil.Contains("MgCl<sub>2</sub>") && mgcl.conseil.Contains("chlorure de magnésium"),
            $"Mg²⁺ + Cl⁻ : charge {mgcl.charge}, « {mgcl.conseil} »");

        // Compatibilités : clignotement des cases
        menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
        var clignotent = Clignotent(cases);
        Verifier(new[] { "H", "B", "C", "N", "O", "F", "Si", "P", "S", "Cl", "Br", "I" }.All(s => clignotent.Contains(s)) && !clignotent.Contains("Fe") && !clignotent.Contains("Ne") && !clignotent.Contains("Na"),
            $"covalente : {clignotent.Count} cases clignotent, dont l'azote et le bore ; ni le fer, ni le néon, ni le sodium ({string.Join(" ", clignotent)})");
        menu.OnQuitterClicked(); yield return 0.3f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.3f;
        clignotent = Clignotent(cases);
        var attendus = new[] { "Li", "Na", "K", "Mg", "Ca", "Ba", "Al", "Fe", "Cu", "Zn", "Ag", "F", "Cl", "Br", "I", "O", "S", "N" };
        Verifier(clignotent.OrderBy(s => s).SequenceEqual(attendus.OrderBy(s => s)),
            $"ionique : seulement les {attendus.Length} ions du programme clignotent ({clignotent.Count} : {string.Join(" ", clignotent)})");
        menu.OnQuitterClicked(); yield return 0.3f;
        menu.OnLiaisonHydrogeneClicked(); yield return 0.3f;
        clignotent = Clignotent(cases);
        Verifier(clignotent.OrderBy(s => s).SequenceEqual(new[] { "F", "H", "N", "O" }), $"hydrogène : {string.Join(" ", clignotent)}");
        menu.OnQuitterClicked(); yield return 0.5f;

        // ================= 2. Fiche d'identité en visualisation
        log.AppendLine("\n-- 2. Fiche d'identité (mode visualisation)");
        menu.OnVisualiserAtomeClicked(); yield return 0.5f;
        var rates = new List<string>();
        foreach (var c in cases.OrderBy(c => ElementsChimiques.Trouver(c.elementName)?.Z ?? 999))
        {
            c.SelectElementFromTable();
            yield return 0.05f;
            var atome = am.GetActiveAtoms().LastOrDefault();
            var attendu = ElementsChimiques.Trouver(c.elementName);
            var surAtome = atome != null ? ElementsChimiques.Trouver(atome.GetComponent<AtomClickable>()?.elementName) : null;
            if (atome == null || am.GetActiveAtomCount() != 1 || FicheElement.Affiche != attendu || surAtome != attendu || FicheElement.Racine == null)
                rates.Add($"{c.elementName}(atome={atome?.name}, fiche={FicheElement.Affiche?.Nom})");
        }
        Verifier(rates.Count == 0, $"les 118 cases font apparaître le bon atome et sa fiche (ratées : {string.Join(", ", rates)})");

        // Étiquettes de nom tournées vers le joueur, lumières limitées à l'atome
        Cliquer(cases, "Chlore");
        yield return 0.3f;
        var cl = am.GetActiveAtoms().LastOrDefault();
        var pivot = cl != null ? cl.GetComponentInChildren<EtiquetteFaceJoueur>() : null;
        if (pivot != null)
        {
            Vector3 versJoueur = Camera.main.transform.position - pivot.transform.position; versJoueur.y = 0f;
            float alignement = Vector3.Dot(pivot.transform.forward, versJoueur.normalized);
            var texte = pivot.GetComponentInChildren<MeshRenderer>();
            Verifier(alignement > 0.99f && texte != null && texte.name.StartsWith("Nom_Atome") && pivot.name == "NameText",
                $"étiquette du chlore tournée vers le joueur (alignement {alignement:0.00}), pivot '{pivot.name}'");
            Apercu("etiquette_chlore", texte.bounds.center + Vector3.down * 0.05f, 0.7f);
        }
        else Verifier(false, "étiquette de nom du chlore préparée");
        yield return 0.2f;
        var portees = am.GetActiveAtoms().SelectMany(x => x.GetComponentsInChildren<Light>()).Select(l => l.range).ToList();
        Verifier(portees.All(r => r <= 0.5f), $"lumières des atomes limitées à 50 cm ({string.Join(", ", portees.Select(r => r.ToString("0.00")))})");

        foreach (string nom in new[] { "Oxygen", "Fer", "Uranium", "Neodym", "Helium" })
        {
            var c = cases.FirstOrDefault(x => x.elementName == nom);
            if (c == null) continue;
            c.SelectElementFromTable();
            yield return 0.2f;
            var atome = am.GetActiveAtoms().LastOrDefault();
            var fiche = FicheElement.Racine;
            if (atome == null || fiche == null) { Verifier(false, $"{nom} : atome et fiche visibles"); continue; }
            var fond = fiche.Find("Fond");
            float d = Vector3.Distance(fiche.position, atome.transform.position);
            Verifier(d > 0.3f && d < 2.2f && FicheElement.DernierRecouvrement < 0.1f,
                $"{FicheElement.Affiche.Nom} : fiche à {d:0.00} m de l'atome, {fond.localScale.x:0.00} × {fond.localScale.y:0.00} m, bas à {fiche.position.y - fond.localScale.y / 2f:0.00} m, " +
                $"cache {FicheElement.DernierRecouvrement * 100:0} % de sa surface sur le tableau");
            if (nom == "Oxygen")
            {
                var cm = Camera.main;
                
                log.AppendLine($"      caméra principale '{cm?.name}' en {cm?.transform.position} (rig {rig?.position}), atome {atome.transform.position}, fiche {fiche.position}, " +
                               $"caméras : {string.Join(", ", Object.FindObjectsOfType<Camera>().Select(c => c.name + (c.CompareTag("MainCamera") ? "*" : "") + (c.enabled ? "" : "(off)")))}, " +
                               $"écouteurs audio : {Object.FindObjectsOfType<AudioListener>().Length}");
            }
            Apercu($"visualisation_{FicheElement.Affiche.Symbole}", atome.transform.position + (fiche.position - atome.transform.position) * 0.5f, 0f);
        }
        // ---- Case encadrée, partenaires qui clignotent, atome qui revient à sa place
        log.AppendLine("\n-- 2 bis. Visualisation : case encadrée, partenaires, retour de l'atome");
        Cliquer(cases, "Oxygen"); yield return 0.3f;
        {
            var caseO = cases.First(c => c.elementName == "Oxygen");
            var cadreSel = FicheElement.Cadre;
            float dCadre = cadreSel != null ? Vector3.Distance(cadreSel.GetChild(0).position, caseO.GetComponent<Renderer>().bounds.center) : 99f;
            Verifier(cadreSel != null && dCadre < 0.2f, $"case de l'oxygène encadrée en jaune (cadre à {dCadre:0.00} m de la case)");
            var hl = ElementHighlighter.Instance;
            string Couleur(string sym)
            {
                var c = cases.First(x => ElementsChimiques.Trouver(x.elementName)?.Symbole == sym);
                var col = FicheElement.CouleurPartenaire(c);
                return col == null ? "-" : col.Value == FicheElement.CouleurCovalente ? "vert" : col.Value == FicheElement.CouleurIonique ? "rose" : "autre";
            }
            var attendu = new[] { ("H", "vert"), ("C", "vert"), ("N", "vert"), ("Cl", "vert"), ("Na", "rose"), ("Mg", "rose"), ("Fe", "rose"), ("Ne", "-"), ("He", "-"), ("O", "-") };
            Verifier(attendu.All(x => Couleur(x.Item1) == x.Item2) && FicheElement.TexteFiche.Contains("Se lie avec"),
                $"partenaires de O : {string.Join(", ", attendu.Select(x => $"{x.Item1}={Couleur(x.Item1)}"))} ; {FicheElement.NombrePartenairesAffiches} cadres de partenaires ; fiche « Se lie avec » présente");
            Apercu("visualisation_partenaires_O", caseO.GetComponent<Renderer>().bounds.center, 0f);
            Apercu("visualisation_partenaires_O_proche_1", caseO.GetComponent<Renderer>().bounds.center + Vector3.left * 0.8f, 2.2f);
            yield return 0.5f;
            Apercu("visualisation_partenaires_O_proche_2", caseO.GetComponent<Renderer>().bounds.center + Vector3.left * 0.8f, 2.2f);

            Cliquer(cases, "Neon"); yield return 0.3f;
            Verifier(FicheElement.NombrePartenairesAffiches == 0 && FicheElement.Cadre != null && FicheElement.TexteFiche.Contains("couche externe est déjà complète"),
                $"néon : aucun partenaire encadré ({FicheElement.NombrePartenairesAffiches}), message « couche externe déjà complète »");

            Cliquer(cases, "Oxygen"); yield return 0.3f;
            var at = am.GetActiveAtoms().Last();
            Vector3 origine = at.transform.position;
            Tenir(at, origine + Vector3.right * 0.3f); Lacher(at); yield return 1f;
            float resteProche = Vector3.Distance(at.transform.position, origine);
            Tenir(at, origine + Vector3.left * 1.5f + Vector3.up * 0.4f); Lacher(at); yield return 1.2f;
            float apresLoin = Vector3.Distance(at.transform.position, origine);
            Verifier(resteProche > 0.25f && apresLoin < 0.02f,
                $"lâché à 30 cm : l'atome reste ({resteProche:0.00} m) ; lâché à 1,6 m : il revient à sa place ({apresLoin:0.00} m)");
        }

        menu.OnQuitterClicked(); yield return 0.3f;
        Verifier(FicheElement.Racine == null && FicheElement.Cadre == null && FicheElement.NombrePartenairesAffiches == 0, "la fiche, le cadre et les cadres des partenaires disparaissent en quittant");

        // ================= 3. Liaisons : étiquettes, sons, vibrations
        log.AppendLine("\n-- 3a. Covalente H + O + H par les cases du tableau");
        menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen");
        yield return 1.5f;
        var a = am.GetActiveAtoms();
        Verifier(a.Count == 3, $"3 atomes apparus ({a.Count})");
        if (a.Count == 3)
        {
            GameObject h1 = a[0], o = a[1], h2 = a[2];
            int avant = RetourSensoriel.Compteur;
            Tenir(h1, Pres(o, h1, 0.45f));
            yield return 1.5f;
            string t1 = cov.TexteMoleculeDe(Cov(o)) ?? "";
            Verifier(t1.Contains("HO") && t1.Contains("incomplète") && RetourSensoriel.Dernier == RetourSensoriel.Evenement.LiaisonSimple && RetourSensoriel.Compteur > avant,
                $"1re liaison : son {RetourSensoriel.Dernier}, étiquette « {Plat(t1)} »");
            Lacher(h1);
            Tenir(h2, Pres(o, h2, 0.45f));
            yield return 1.5f;
            string t2 = cov.TexteMoleculeDe(Cov(o)) ?? "";
            Verifier(t2.Contains("H<sub>2</sub>O") && t2.Contains("eau") && t2.Contains("complète") && !t2.Contains("incomplète") &&
                     RetourSensoriel.Dernier == RetourSensoriel.Evenement.MoleculeComplete,
                $"2e liaison : son {RetourSensoriel.Dernier}, étiquette « {Plat(t2)} »");
            var ex = ExplicationLiaison.Derniere;
            Verifier(ex.HasValue && ex.Value.type == "covalente" && ex.Value.titre == "Eau" && ex.Value.grand == "H<sub>2</sub>O" &&
                     ex.Value.corps.Contains("Comment ?") && ex.Value.corps.Contains("Pourquoi cette formule ?") && ex.Value.corps.Contains("Ce qui est en jeu") &&
                     ex.Value.corps.Contains("2 liaisons simples H–O") && ex.Value.corps.Contains("926") && ex.Value.corps.Contains("octet atteint") &&
                     ExplicationLiaison.Racine != null && ExplicationLiaison.DernierRecouvrement < 0.15f && ExplicationLiaison.ZonesCachees == 0,
                $"explication covalente affichée : « {ex?.titre} », {ex?.corps.Length} caractères, cache {ExplicationLiaison.DernierRecouvrement * 100:0} % du tableau, {ExplicationLiaison.ZonesCachees} atome(s)/emplacement(s)");
            log.AppendLine($"      (fiche à {AngleFiche(am.SpawnPoint.position)} du regard vers les atomes)");
            Apercu("vue_joueur_covalente", am.SpawnPoint.position, 0f);
            if (ExplicationLiaison.Racine != null)
                Apercu("explication_covalente", ExplicationLiaison.Racine.position, 0f);
            Lacher(h2);
            yield return 0.3f;
            var nomsVisibles = a.Count(x => x.GetComponentsInChildren<EtiquetteFaceJoueur>().Any());
            Verifier(nomsVisibles == 0, $"noms des atomes masqués quand l'étiquette de la molécule s'affiche ({nomsVisibles} visibles)");
            var portees2 = a.SelectMany(x => x.GetComponentsInChildren<Light>()).Select(l => l.range).ToList();
            Verifier(portees2.Count > 0 && portees2.All(r => r <= 0.5f), $"lueurs des atomes liés limitées à 50 cm ({string.Join(", ", portees2.Select(r => r.ToString("0.00")))})");
            var etiquette = Object.FindObjectsOfType<TMPro.TextMeshPro>().FirstOrDefault(t => t.name == "MoleculeName" && t.text == t2);
            if (etiquette != null)
            {
                float haut = a.Max(x => x.transform.position.y + (x.GetComponent<AtomeVR>()?.RayonVisuel ?? 0f));
                Verifier(etiquette.transform.position.y >= haut, $"étiquette au-dessus des atomes ({etiquette.transform.position.y:0.00} m ≥ {haut:0.00} m)");
                Apercu("covalente_H2O", etiquette.transform.position + Vector3.down * 0.12f, 1.3f);
            }
            else Verifier(false, "étiquette MoleculeName trouvée");
            Tenir(h2, Pres(o, h2, 2.5f));
            yield return 1f;
            Verifier(RetourSensoriel.Dernier == RetourSensoriel.Evenement.Rupture, $"rupture : son {RetourSensoriel.Dernier}");
            Lacher(h2);
        }

        // ---- Forme réelle des molécules (VSEPR)
        log.AppendLine("\n-- 3a bis. Forme réelle : H₂O coudée, NH₃ pyramidale, CO₂ linéaire");
        foreach (var (centre, autres, angleAttendu, nomForme) in new[]
        {
            ("Oxygen", new[] { "Hydrogen", "Hydrogen" }, 104.5f, "coudée (104,5°)"),
            ("Azote", new[] { "Hydrogen", "Hydrogen", "Hydrogen" }, 107f, "pyramidale (107°)"),
            ("Carbone", new[] { "Oxygen", "Oxygen" }, 180f, "linéaire (180°)"),
            ("Carbone", new[] { "Hydrogen", "Hydrogen", "Hydrogen", "Hydrogen" }, 109.47f, "tétraédrique (109,5°)"),
        })
        {
            menu.OnQuitterClicked(); yield return 0.8f;
            menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
            Cliquer(cases, centre);
            foreach (var x in autres) Cliquer(cases, x);
            yield return 1.2f;
            var at = am.GetActiveAtoms();
            if (at.Count != autres.Length + 1) { Verifier(false, $"{centre} + {autres.Length} atomes apparus ({at.Count})"); continue; }
            GameObject c = at[0];
            foreach (var x in at.Skip(1))
            {
                Tenir(x, Pres(c, x, 0.45f)); yield return 1.2f; Lacher(x);
            }
            yield return 1.5f;
            var liés = at.Skip(1).ToList();
            var angles = new List<float>();
            for (int i = 0; i < liés.Count; i++)
                for (int j = i + 1; j < liés.Count; j++)
                    angles.Add(Vector3.Angle(liés[i].transform.position - c.transform.position, liés[j].transform.position - c.transform.position));
            var longueurs = liés.Select(x => Vector3.Distance(x.transform.position, c.transform.position)).ToList();
            var ex = ExplicationLiaison.Derniere;
            Verifier(Cov(c).liaisonsActives == Cov(c).valence && angles.All(a2 => Mathf.Abs(a2 - angleAttendu) < 3f) &&
                     longueurs.All(l => Mathf.Abs(l - GeometrieMolecule.Longueur) < 0.02f) && ex.HasValue && ex.Value.corps.Contains(nomForme),
                $"{ElementsChimiques.Trouver(centre).Symbole} : angles {string.Join(", ", angles.Select(a2 => a2.ToString("0.0")))}° (attendu {angleAttendu}°), " +
                $"liaisons {string.Join(", ", longueurs.Select(l => l.ToString("0.00")))} m, explication « {ex?.titre} » {(ex.HasValue && ex.Value.corps.Contains(nomForme) ? "avec la forme" : "SANS la forme")}");
            // Doublets non liants (Lewis) : O de H₂O 2, N de NH₃ 1, C aucun ; les O de CO₂ 2 chacun ; H jamais
            var dv = DoubletsVisibles.Instance;
            if (dv == null) Verifier(false, "doublets non liants affichés (DoubletsVisibles présent)");
            else
            {
                List<Vector3> Doublets(GameObject g) => dv.Affiches.TryGetValue(Cov(g), out var l) ? l : new List<Vector3>();
                int nbDoublets = centre == "Oxygen" ? 2 : centre == "Azote" ? 1 : 0;
                var dc = Doublets(c);
                var axes = liés.Select(x => (x.transform.position - c.transform.position).normalized).ToList();
                float ecartMin = dc.Count == 0 ? 180f : dc.Min(p => axes.Min(b => Vector3.Angle(p, b)));
                float entre = dc.Count == 2 ? Vector3.Angle(dc[0], dc[1]) : 0f;
                bool ok = dc.Count == nbDoublets && ecartMin > 95f && (dc.Count != 2 || Mathf.Abs(entre - 109.47f) < 5f);
                var autresDoublets = liés.Select(x => Doublets(x).Count).ToList();
                int attendusAutres = autres[0] == "Oxygen" ? 2 : 0;
                ok &= autresDoublets.All(nb => nb == attendusAutres);
                Verifier(ok, $"{ElementsChimiques.Trouver(centre).Symbole} : {dc.Count} doublet(s) non liant(s) (attendu {nbDoublets})" +
                             (dc.Count > 0 ? $", à {ecartMin:0}° au moins des liaisons" : "") + (dc.Count == 2 ? $", {entre:0}° entre eux" : "") +
                             $" ; voisins {string.Join("/", autresDoublets)} (attendu {attendusAutres})");
            }
            Apercu($"forme_{ElementsChimiques.Trouver(centre).Symbole}", c.transform.position, 1.2f);
        }

        // ---- Mauvaise liaison : un H collé à une molécule d'eau complète
        log.AppendLine("\n-- 3a bis bis. Liaison impossible (covalente)");
        menu.OnQuitterClicked(); yield return 0.8f;
        menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.5f;
        {
            var atomesRefus = am.GetActiveAtoms();
            if (atomesRefus.Count == 4)
            {
                GameObject oEau = atomesRefus[1];
                Tenir(atomesRefus[0], Pres(oEau, atomesRefus[0], 0.45f)); yield return 1.2f; Lacher(atomesRefus[0]);
                Tenir(atomesRefus[2], Pres(oEau, atomesRefus[2], 0.45f)); yield return 1.2f; Lacher(atomesRefus[2]);
                yield return 6.5f;   // l'explication de l'eau a eu le temps d'être lue
                int refusAvant = cov.RefusSignales;
                Tenir(atomesRefus[3], Pres(oEau, atomesRefus[3], 0.4f)); yield return 1.2f;
                var exI = ExplicationLiaison.Derniere;
                Verifier(Cov(atomesRefus[3]).liaisonsActives == 0 && Cov(oEau).liaisonsActives == 2 && cov.RefusSignales == refusAvant + 1 &&
                         exI.HasValue && exI.Value.type == "impossible" && exI.Value.titre == "Pas de liaison" && exI.Value.corps.Contains("a déjà") &&
                         exI.Value.corps.Contains("H<sub>2</sub>O est complète") && RetourSensoriel.Dernier == RetourSensoriel.Evenement.Refus,
                    $"H collé à l'eau complète : pas de liaison, un seul refus ({cov.RefusSignales - refusAvant}), son {RetourSensoriel.Dernier}, « {exI?.grand} / {Plat(exI?.corps ?? "")} »");
                if (ExplicationLiaison.Racine != null) Apercu("explication_refus", ExplicationLiaison.Racine.position, 0f);
                yield return 1f;
                Verifier(cov.RefusSignales == refusAvant + 1, $"tant que les atomes restent collés, le refus n'est pas répété ({cov.RefusSignales - refusAvant})");
                Lacher(atomesRefus[3]);
            }
            else Verifier(false, $"4 atomes apparus ({atomesRefus.Count})");
        }

        // ---- Bouton Menu : pause sans rien effacer
        log.AppendLine("\n-- 3a ter. Bouton Menu : pause, reprise, changement d'activité");
        menu.OnQuitterClicked(); yield return 0.8f;
        menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
        Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        {
            var at = am.GetActiveAtoms();
            Tenir(at[1], Pres(at[0], at[1], 0.45f)); yield return 1.2f; Lacher(at[1]);
            Tenir(at[2], Pres(at[0], at[2], 0.45f)); yield return 1.2f; Lacher(at[2]);
            var mainMenu = Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == "MainMenu" && g.scene.IsValid());
            menu.ToggleMenuVisibility(); yield return 0.5f;   // appui sur Menu
            string bandeau = menu.TexteBandeauPause;
            Verifier(mainMenu.activeSelf && menu.EnPause && am.GetActiveAtomCount() == 3 && Cov(at[0]).liaisonsActives == 2 &&
                     bandeau != null && bandeau.Contains("Liaison covalente") && ExplicationLiaison.Racine == null,
                $"Menu : le menu s'ouvre, l'eau est conservée ({am.GetActiveAtomCount()} atomes, O lié {Cov(at[0]).liaisonsActives} fois), bandeau sous le menu « {bandeau} », aucun panneau devant");
            menu.ToggleMenuVisibility(); yield return 0.5f;   // nouvel appui : reprise
            Verifier(!mainMenu.activeSelf && menu.GetCurrentMode() == MenuManager.EAppMode.Bonding_AtomSelection &&
                     menu.GetCurrentBondType() == MenuManager.EBondType.Covalent && am.GetActiveAtomCount() == 3 && Clignotent(cases).Contains("O"),
                $"nouvel appui : reprise de la liaison covalente, atomes intacts ({am.GetActiveAtomCount()}), cases qui clignotent");
            menu.ToggleMenuVisibility(); yield return 0.3f;
            menu.OnRealiserLiaisonClicked(); yield return 0.3f;
            menu.OnLiaisonCovalenteClicked(); yield return 0.5f;   // même activité : reprise
            Verifier(am.GetActiveAtomCount() == 3 && Cov(at[0]).liaisonsActives == 2, $"même activité choisie dans le menu : rien n'est effacé ({am.GetActiveAtomCount()} atomes)");
            menu.ToggleMenuVisibility(); yield return 0.3f;
            menu.OnVisualiserAtomeClicked(); yield return 0.5f;   // autre activité : on repart de zéro
            Verifier(am.GetActiveAtomCount() == 0 && menu.GetCurrentMode() == MenuManager.EAppMode.AtomVisualization,
                $"autre activité (visualisation) : la scène repart de zéro ({am.GetActiveAtomCount()} atome)");
        }

        // ---- Mode liaison : clignotement selon les atomes posés, indicateurs sous les atomes, corbeille
        log.AppendLine("\n-- 3a quater. Mode liaison : clignotement selon les atomes, indicateurs, corbeille");
        menu.OnQuitterClicked(); yield return 0.8f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.6f;
        Cliquer(cases, "Sodium"); yield return 1f;
        {
            var anions = new[] { "Br", "Cl", "F", "I", "N", "O", "S" };
            var clignote = Clignotent(cases).OrderBy(x => x).ToList();
            var na = am.GetActiveAtoms()[0];
            string indNa = na.GetComponent<IndicateurValence>()?.Texte ?? "";
            Verifier(clignote.SequenceEqual(anions) && indNa.Contains("peut céder 1"),
                $"après Na : seules les cases {string.Join(" ", clignote)} clignotent ; sous Na : « {Plat(indNa)} »");
            Cliquer(cases, "Chlore"); yield return 1.2f;
            var a2 = am.GetActiveAtoms();
            if (a2.Count == 2)
            {
                Tenir(a2[1], Pres(a2[0], a2[1], 0.4f)); yield return 5f; Lacher(a2[1]);
                yield return 0.6f;
                string indNa2 = a2[0].GetComponent<IndicateurValence>()?.Texte ?? "";
                string indCl = a2[1].GetComponent<IndicateurValence>()?.Texte ?? "";
                Verifier(indNa2.Contains("ion stable") && indCl.Contains("ion stable") && Clignotent(cases).Count == 18,
                    $"NaCl formé : « {Plat(indNa2)} », « {Plat(indCl)} » ; tout reclignote pour un nouveau composé ({Clignotent(cases).Count} cases)");
                Apercu("liaison_indicateurs_NaCl", (a2[0].transform.position + a2[1].transform.position) / 2f, 1.2f);
            }
            else Verifier(false, $"Na et Cl apparus ({a2.Count})");

            menu.OnQuitterClicked(); yield return 0.8f;
            menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
            Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); yield return 1.2f;
            var a3 = am.GetActiveAtoms();
            GameObject o = a3[0], h = a3[1];
            string ind0 = o.GetComponent<IndicateurValence>()?.Texte ?? "";
            Tenir(h, Pres(o, h, 0.45f)); yield return 1.5f; Lacher(h);
            string indO = o.GetComponent<IndicateurValence>()?.Texte ?? "", indH = h.GetComponent<IndicateurValence>()?.Texte ?? "";
            Verifier(ind0.Contains("2 liaisons possibles") && indO.Contains("1 liaison possible") && indH.Contains("complet"),
                $"indicateurs : O seul « {Plat(ind0)} », puis O « {Plat(indO)} », H « {Plat(indH)} »");

            // Corbeille : on y lâche H, la liaison se défait
            Verifier(Corbeille.Visible && Corbeille.Position.y + 0.225f < 0.6f, $"corbeille posée au sol, ouverture sous 60 cm (centre en {Corbeille.Position:F2})");
            Apercu("corbeille", Corbeille.Position, 1.6f);
            Tenir(h, Corbeille.Position + Vector3.up * (0.225f + 0.3f)); Lacher(h);   // lâché 30 cm au-dessus de l'ouverture
            yield return 0.6f;
            string indO2 = o.GetComponent<IndicateurValence>()?.Texte ?? "";
            Verifier(h == null && am.GetActiveAtomCount() == 1 && Cov(o).liaisonsActives == 0 && indO2.Contains("2 liaisons possibles"),
                $"H lâché dans la corbeille : retiré ({am.GetActiveAtomCount()} atome restant), O de nouveau libre « {Plat(indO2)} »");
            menu.OnVisualiserAtomeClicked(); yield return 0.3f;
            Verifier(!Corbeille.Visible, "pas de corbeille en mode visualisation");

            // Vraie poubelle : boîte de collision, posée au sol, déplaçable, et elle garde la place choisie
            var poubelle = Corbeille.Instance;
            var boite = poubelle.GetComponent<BoxCollider>();
            var corpsP = poubelle.GetComponent<Rigidbody>();
            Verifier(boite != null && !boite.isTrigger && corpsP != null && !corpsP.isKinematic &&
                     poubelle.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable>() != null &&
                     poubelle.GetComponentsInChildren<MeshRenderer>().Any(r => r.transform.parent?.name == "Modele" && r.GetComponent<MeshFilter>()?.sharedMesh != null),
                $"corbeille : boîte {boite?.size:F2}, corps physique, attrapable, modèle de poubelle ({string.Join(", ", poubelle.GetComponentsInChildren<MeshRenderer>().Where(r => r.transform.parent?.name == "Modele").Select(r => r.name))})");
            menu.OnLiaisonCovalenteClicked(); yield return 1f;
            Vector3 posee = Corbeille.Position;
            Verifier(Mathf.Abs(posee.y - 0.225f) < 0.03f, $"corbeille stable sur le sol après 1 s (centre à {posee.y:F3} m)");
            Vector3 versAtomes = am.SpawnPoint.position - posee; versAtomes.y = 0f;
            Vector3 ailleurs = posee + versAtomes.normalized * 0.5f;
            corpsP.position = ailleurs; poubelle.transform.position = ailleurs;
            poubelle.PoseeParLeJoueur();   // comme si le joueur l'avait lâchée là
            yield return 0.5f;
            menu.OnVisualiserAtomeClicked(); yield return 0.3f;
            menu.OnLiaisonCovalenteClicked(); yield return 0.5f;
            Verifier(Corbeille.Visible && Vector3.Distance(Corbeille.Position, ailleurs) < 0.1f,
                $"corbeille déplacée : elle garde sa place quand on revient en mode liaison ({Vector3.Distance(Corbeille.Position, ailleurs):F2} m de l'endroit choisi)");
            menu.OnVisualiserAtomeClicked(); yield return 0.3f;
        }

        log.AppendLine("\n-- 3b. Ionique Na + Cl");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.3f;
        Cliquer(cases, "Sodium"); Cliquer(cases, "Chlore");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 2 && a.All(x => Ion(x) != null))
        {
            Tenir(a[0], Pres(a[1], a[0], 0.4f));
            yield return 6f;
            string t = ionique.TextesEtiquettes().FirstOrDefault() ?? "";
            Verifier(t.Contains("NaCl") && t.Contains("chlorure de sodium") && RetourSensoriel.Dernier == RetourSensoriel.Evenement.LiaisonIonique,
                $"Na⁺Cl⁻ : son {RetourSensoriel.Dernier}, étiquette « {Plat(t)} »");
            var grands = Object.FindObjectsOfType<Renderer>().Where(r => (r is ParticleSystemRenderer || r is LineRenderer) && r.bounds.size.magnitude > 3f).ToList();
            Verifier(a.All(x => x.GetComponentsInChildren<ParticleSystem>().Length == 0) && grands.Count == 0,
                $"plus de particules sans matériau autour des ions (« rayon laser » rose) ; grands objets hors labo : {string.Join(", ", grands.Select(r => r.name))}");
            var points = Object.FindObjectsOfType<Transform>().Where(x => x.name == "PointLiaisonIonique").ToList();
            Verifier(points.Count == 8 && Object.FindObjectsOfType<LineRenderer>().All(l => !l.name.StartsWith("LiaisonIonique")),
                $"liaison ionique dessinée en points jaunes ({points.Count} points), plus de trait");
            Lacher(a[0]);
            yield return 0.3f;
            Apercu("ionique_NaCl", (a[0].transform.position + a[1].transform.position) / 2f + Vector3.up * 0.1f, 1.3f);
        }
        else Verifier(false, $"Na et Cl apparus avec le script ionique ({a.Count})");

        // Rupture : l'électron revient, les atomes peuvent se relier
        a = am.GetActiveAtoms();
        if (a.Count == 2 && a.All(x => Ion(x) != null) && Ion(a[0]).estIon)
        {
            Tenir(a[0], Pres(a[1], a[0], 2.5f));
            yield return 1.5f;
            Verifier(Ion(a[0]).chargeFormelle == 0 && Ion(a[1]).chargeFormelle == 0, $"liaison rompue : l'électron revient (Na {Ion(a[0]).chargeFormelle}, Cl {Ion(a[1]).chargeFormelle})");
            Tenir(a[0], Pres(a[1], a[0], 0.4f));
            yield return 5f;
            Verifier(Ion(a[0]).chargeFormelle == 1 && Ion(a[1]).chargeFormelle == -1, "Na et Cl se relient après une rupture (avant : restaient ions pour toujours)");
            Lacher(a[0]);
        }

        log.AppendLine("\n-- 3c. Ionique Mg + 2 Cl -> MgCl₂ (un électron à la fois)");
        menu.OnQuitterClicked(); yield return 1f;
        Verifier(ionique.TextesEtiquettes().Count == 0, "les étiquettes disparaissent en quittant");
        menu.OnLiaisonIoniqueClicked(); yield return 0.3f;
        Cliquer(cases, "Magnesium"); Cliquer(cases, "Chlore"); Cliquer(cases, "Chlore");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 3 && a.All(x => Ion(x) != null))
        {
            GameObject mg = a[0], cl1 = a[1], cl2 = a[2];
            Tenir(cl1, Pres(mg, cl1, 0.4f));
            yield return 5f;
            string t = ionique.TextesEtiquettes().FirstOrDefault() ?? "";
            Verifier(Ion(mg).chargeFormelle == 1 && t.Contains("pas encore stables") && t.Contains("MgCl<sub>2</sub>"),
                $"1er Cl : Mg{Ion(mg).chargeFormelle:+0;-0}, étiquette « {Plat(t)} » (pas « MgCl neutre »)");
            Lacher(cl1);
            Tenir(cl2, Pres(mg, cl2, 0.4f));
            yield return 5f;
            t = ionique.TextesEtiquettes().FirstOrDefault() ?? "";
            var ex = ExplicationLiaison.Derniere;
            Verifier(Ion(mg).chargeFormelle == 2 && t.Contains("MgCl<sub>2</sub>") && t.Contains("chlorure de magnésium") && t.Contains("neutre"),
                $"2e Cl : Mg{Ion(mg).chargeFormelle:+0;-0}, étiquette « {Plat(t)} »");
            Verifier(ex.HasValue && ex.Value.type == "ionique" && ex.Value.corps.Contains("Comment ?") && ex.Value.corps.Contains("néon"),
                $"explication ionique : « {ex?.titre} » ({ex?.sousTitre})");
            Lacher(cl2);
            yield return 0.3f;
            Apercu("ionique_MgCl2", mg.transform.position + Vector3.up * 0.1f, 1.4f);
            if (ExplicationLiaison.Racine != null) Apercu("explication_ionique", ExplicationLiaison.Racine.position, 0f);
        }
        else Verifier(false, $"Mg et 2 Cl apparus avec le script ionique ({a.Count})");

        log.AppendLine("\n-- 3d. Ionique Fe + Cl (Δχ 1,33 : refusé avant) et Na + K (impossible, expliqué)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.3f;
        Cliquer(cases, "Fer"); Cliquer(cases, "Chlore");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 2 && a.All(x => Ion(x) != null))
        {
            Tenir(a[1], Pres(a[0], a[1], 0.4f));
            yield return 5f;
            Verifier(Ion(a[0]).chargeFormelle == 1 && Ion(a[1]).chargeFormelle == -1, $"Fe–Cl se forme ({Ion(a[0]).chargeFormelle:+0;-0} / {Ion(a[1]).chargeFormelle:+0;-0})");
            Lacher(a[1]);
        }
        else Verifier(false, $"Fe et Cl apparus ({a.Count})");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonIoniqueClicked(); yield return 0.3f;
        Cliquer(cases, "Sodium"); Cliquer(cases, "Potassium");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        if (a.Count == 2)
        {
            Tenir(a[1], Pres(a[0], a[1], 0.4f));
            yield return 2f;
            var ex = ExplicationLiaison.Derniere;
            Verifier(!Ion(a[0]).estIon && ex.HasValue && ex.Value.type == "impossible" && ex.Value.corps.Contains("deux métaux"),
                $"Na + K : pas de liaison, explication « {ex?.titre} »");
            Lacher(a[1]);
        }

        // ================= 4. Liaison hydrogène : l'élève construit deux molécules d'eau puis les approche
        log.AppendLine("\n-- 4. Liaison hydrogène (construire H₂O deux fois, puis les approcher)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnLiaisonHydrogeneClicked(); yield return 0.3f;
        var guide = ExplicationLiaison.Derniere;
        Verifier(guide.HasValue && guide.Value.type == "guide_hydrogene" && guide.Value.corps.Contains("Construis une molécule"),
            $"mode d'emploi affiché en choisissant le mode (« {guide?.titre} / {guide?.sousTitre} »)");
        Verifier(ExplicationLiaison.ZonesCachees == 0, $"le mode d'emploi ne cache pas les deux premiers emplacements d'atomes ({ExplicationLiaison.ZonesCachees} caché(s))");
        log.AppendLine($"      (fiche à {AngleFiche(am.SpawnPoint.position)} du regard)");
        Apercu("vue_joueur_guide_hydrogene", am.SpawnPoint.position, 0f);
        Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.5f;
        a = am.GetActiveAtoms();
        Verifier(a.Count == 6 && a.All(x => x.GetComponent<AtomController>() != null) && EcartMin(a) > 1.1f,
            $"6 atomes isolés apparus (pas de molécule toute faite), écart min {EcartMin(a):0.00} m, aucun ne se lie tout seul");
        Verifier(LiaisonsHydrogene.NombreLiaisons == 0 && a.All(x => Cov(x).liaisonsActives == 0), "aucune liaison à l'apparition");
        if (a.Count == 6)
        {
            GameObject o1 = a[0], h1 = a[1], h2 = a[2], o2 = a[3], h3 = a[4], h4 = a[5];
            // Molécule 1 : l'élève rapproche chaque H de O
            Tenir(h1, Pres(o1, h1, 0.42f)); yield return 1.2f; Lacher(h1);
            Tenir(h2, Pres(o1, h2, 0.42f)); yield return 1.2f; Lacher(h2);
            var ex1 = ExplicationLiaison.Derniere;
            Verifier(Cov(o1).liaisonsActives == 2 && ex1.HasValue && ex1.Value.titre == "Eau" && ex1.Value.corps.Contains("deuxième molécule"),
                $"1re molécule d'eau construite, explication « {ex1?.titre} » + suite « construis une deuxième molécule »");
            // Molécule 2
            Tenir(h3, Pres(o2, h3, 0.42f)); yield return 1.2f; Lacher(h3);
            Tenir(h4, Pres(o2, h4, 0.42f)); yield return 1.2f; Lacher(h4);
            Verifier(Cov(o2).liaisonsActives == 2, "2e molécule d'eau construite");
            Verifier(LiaisonsHydrogene.NombreLiaisons == 0, "pas de liaison hydrogène tant que les molécules sont loin");

            // On attrape O de la 2e molécule et on l'approche d'un H de la 1re : la molécule suit d'un bloc
            float dOH3 = Vector3.Distance(o2.transform.position, h3.transform.position);
            var vr = o2.GetComponent<AtomeVR>();
            vr.tenuSimule = true;
            yield return 0.1f;
            Vector3 cible = h1.transform.position + (h1.transform.position - o1.transform.position).normalized * 0.5f;
            Tenir(o2, cible);
            yield return 1f;
            Verifier(Mathf.Abs(Vector3.Distance(o2.transform.position, h3.transform.position) - dOH3) < 0.02f && Cov(o2).liaisonsActives == 2,
                $"la 2e molécule se déplace d'un bloc (O–H : {dOH3:0.00} m avant, {Vector3.Distance(o2.transform.position, h3.transform.position):0.00} m après)");
            var ex = ExplicationLiaison.Derniere;
            Verifier(LiaisonsHydrogene.NombreLiaisons >= 1 && RetourSensoriel.Dernier == RetourSensoriel.Evenement.LiaisonHydrogene &&
                     ex.HasValue && ex.Value.type == "hydrogene" && ex.Value.corps.Contains("entre deux molécules") &&
                     Cov(o1).liaisonsActives == 2 && Cov(o2).liaisonsActives == 2,
                $"liaison hydrogène formée ({LiaisonsHydrogene.NombreLiaisons}), son {RetourSensoriel.Dernier}, explication « {ex?.titre} », liaisons covalentes intactes");
            Apercu("hydrogene_H2O", (h1.transform.position + o2.transform.position) / 2f, 1.3f);
            if (ExplicationLiaison.Racine != null) Apercu("explication_hydrogene", ExplicationLiaison.Racine.position, 0f);
            Tenir(o2, o2.transform.position + (o2.transform.position - o1.transform.position).normalized * 1.5f);
            yield return 0.5f;
            Verifier(LiaisonsHydrogene.NombreLiaisons == 0 && Cov(o2).liaisonsActives == 2, "elle se rompt quand on éloigne la molécule, qui reste entière");
            vr.tenuSimule = false;
            Lacher(o2);
        }
        menu.OnQuitterClicked(); yield return 0.5f;
        Verifier(LiaisonsHydrogene.NombreLiaisons == 0 && am.GetActiveAtomCount() == 0 && ExplicationLiaison.Racine == null,
            $"atomes, liaisons et explication effacés en quittant ({LiaisonsHydrogene.NombreLiaisons} liaison(s) H, {am.GetActiveAtomCount()} atomes, panneau « {ExplicationLiaison.Derniere?.titre} »)");

        // ================= 4 bis. Réactions chimiques : réactifs tout prêts, l'élève équilibre puis déclenche
        log.AppendLine("\n-- 4 bis. Réactions chimiques (choisir, équilibrer H₂ + O₂ → H₂O, étincelle)");
        menu.OnQuitterClicked(); yield return 1f;
        menu.OnReactionsClicked(); yield return 0.5f;
        var guideR = ExplicationLiaison.Derniere;
        Verifier(guideR.HasValue && guideR.Value.type == "guide_reactions" && ReactionsChimiques.ChoixVisible && Clignotent(cases).Count == 0,
            $"mode d'emploi « {guideR?.titre} », liste des réactions affichée, aucune case ne clignote ({Clignotent(cases).Count})");
        Verifier(ExplicationLiaison.ZonesCachees == 0, $"le mode d'emploi ne cache pas la liste des réactions ({ExplicationLiaison.ZonesCachees} zone(s) cachée(s))");
        log.AppendLine($"      (fiche à {AngleFiche(am.SpawnPoint.position + Vector3.up * 0.3f)} du regard)");
        Apercu("vue_joueur_choix", am.SpawnPoint.position + Vector3.up * 0.3f, 0f);
        var choix = GameObject.Find("ChoixReaction");
        if (choix != null) Apercu("reaction_choix", choix.transform.position + Vector3.down * 0.3f, 1.9f);
        Cliquer(cases, "Hydrogen"); yield return 0.5f;
        Verifier(am.GetActiveAtomCount() == 0, "le tableau ne fait pas apparaître d'atome dans ce mode");

        Presser("Choix_eau"); yield return 1.5f;
        var exC = ExplicationLiaison.Derniere;
        Verifier(ReactionsChimiques.Choisie == "eau" && !ReactionsChimiques.ChoixVisible && ReactionsChimiques.BarreVisible &&
                 am.GetActiveAtomCount() == 4 && MemesCles(Cles(cov), "H2", "O2") && exC.HasValue && exC.Value.type == "reaction_choisie" &&
                 ReactionsChimiques.TexteBarre.Contains("H<sub>2</sub> + O<sub>2</sub> → H<sub>2</sub>O"),
            $"réaction choisie : H₂ et O₂ apparaissent déjà formés ({string.Join(", ", Cles(cov))}), explication « {exC?.type} », paillasse « {Plat(ReactionsChimiques.TexteBarre)} »");
        Verifier(ExplicationLiaison.ZonesCachees == 0, $"l'explication ne cache ni H₂, ni O₂, ni les emplacements des molécules à ajouter ({ExplicationLiaison.ZonesCachees} zone(s) cachée(s))");
        log.AppendLine($"      (fiche à {AngleFiche(am.SpawnPoint.position)} du regard)");
        Apercu("vue_joueur_reactifs", am.SpawnPoint.position, 0f);
        var paillasse = GameObject.Find("Paillasse");
        if (paillasse != null) Apercu("reaction_paillasse", paillasse.transform.position + Vector3.up * 0.5f, 2.6f);

        var premierH2 = AtomesDe(cov, "H2").FirstOrDefault();
        var premierO2 = AtomesDe(cov, "O2").FirstOrDefault();
        if (premierH2 != null && premierO2 != null)
        {
            Vector3 versJoueur = Camera.main.transform.position - premierH2.transform.position; versJoueur.y = 0f; versJoueur.Normalize();

            // O₂ rapprochée de H₂ : il manque un H₂, et rien ne réagit tout seul
            var vrO = premierO2.GetComponent<AtomeVR>();
            vrO.tenuSimule = true; yield return 0.1f;
            Tenir(premierO2, premierH2.transform.position + versJoueur * 0.7f); yield return 0.5f;
            vrO.tenuSimule = false; Lacher(premierO2); yield return 0.8f;
            Verifier(ReactionsChimiques.ReactionProposee == null && !ReactionsChimiques.EtincelleVisible &&
                     ReactionsChimiques.TexteEtat.Contains("il manque") && ReactionsChimiques.TexteEtat.Contains("1 H<sub>2</sub>") &&
                     MemesCles(Cles(cov), "H2", "O2"),
                $"H₂ + O₂ rapprochés : « {Plat(ReactionsChimiques.TexteEtat)} », aucune réorganisation spontanée");

            // + H₂, puis un O₂ de trop jeté à la corbeille (toute la molécule part)
            Presser("Ajouter_H2"); yield return 0.8f;
            Verifier(am.GetActiveAtomCount() == 6 && MemesCles(Cles(cov), "H2", "H2", "O2") && ReactionsChimiques.TexteBarre.Contains("2 H<sub>2</sub>"),
                $"bouton « + H₂ » : une molécule H₂ de plus ({string.Join(", ", Cles(cov))}), « {Plat(ReactionsChimiques.TexteBarre)} »");
            Presser("Ajouter_O2"); yield return 0.8f;
            var o2EnTrop = AtomesDe(cov, "O2").OrderByDescending(x => Vector3.Distance(x.transform.position, premierH2.transform.position)).First();
            Tenir(o2EnTrop, Corbeille.Position + Vector3.up * (0.225f + 0.3f)); Lacher(o2EnTrop);
            yield return 0.8f;
            Verifier(am.GetActiveAtomCount() == 6 && MemesCles(Cles(cov), "H2", "H2", "O2"),
                $"O₂ de trop lâché dans la corbeille : toute la molécule disparaît ({am.GetActiveAtomCount()} atomes, {string.Join(", ", Cles(cov))})");

            // Le 2e H₂ rejoint les autres : l'étincelle apparaît
            var deuxiemeH2 = AtomesDe(cov, "H2").First(x => cov.MoleculeDe(Cov(x)) != cov.MoleculeDe(Cov(premierH2)));
            var vrH = deuxiemeH2.GetComponent<AtomeVR>();
            vrH.tenuSimule = true; yield return 0.1f;
            Tenir(deuxiemeH2, premierH2.transform.position - versJoueur * 0.7f); yield return 0.5f;
            vrH.tenuSimule = false; Lacher(deuxiemeH2); yield return 0.8f;
            Verifier(ReactionsChimiques.ReactionProposee == "eau" && ReactionsChimiques.EtincelleVisible &&
                     ReactionsChimiques.TexteEtat.Contains("2 H<sub>2</sub> + O<sub>2</sub> → 2 H<sub>2</sub>O"),
                $"2 H₂ + O₂ rapprochés : étincelle et « {Plat(ReactionsChimiques.TexteEtat)} »");
            Apercu("reaction_etincelle", ReactionsChimiques.PositionEtincelle, 1.8f);

            // On touche l'étincelle (son bouton XR)
            a = am.GetActiveAtoms();
            var ids = a.Select(x => x.GetInstanceID()).OrderBy(x => x).ToList();
            Presser("Etincelle");
            yield return 0.3f;
            Verifier(ReactionsChimiques.EnCours && a.All(x => Cov(x).liaisonsActives == 0) && RetourSensoriel.Dernier == RetourSensoriel.Evenement.Etincelle,
                "étincelle touchée : les liaisons des réactifs sont cassées");
            yield return 1f;
            Apercu("reaction_atomes_libres", premierH2.transform.position + Vector3.up * 0.2f, 2.2f);
            yield return 2.5f;
            var memes = am.GetActiveAtoms().Select(x => x.GetInstanceID()).OrderBy(x => x).SequenceEqual(ids);
            Verifier(!ReactionsChimiques.EnCours && memes && MemesCles(Cles(cov), "H2O", "H2O") &&
                     a.All(x => Cov(x).liaisonsActives == (CovalentBondSystem.ElementDeAtome(Cov(x)).Symbole == "O" ? 2 : 1)) &&
                     RetourSensoriel.Dernier == RetourSensoriel.Evenement.Reaction && ReactionsChimiques.Realisee("eau"),
                $"2 H₂O formées avec les mêmes 6 atomes ({string.Join(", ", Cles(cov))})");
            var exR = ExplicationLiaison.Derniere;
            Verifier(exR.HasValue && exR.Value.type == "reaction" && exR.Value.titre == "Synthèse de l'eau" && exR.Value.corps.Contains("1370") &&
                     exR.Value.corps.Contains("1852") && exR.Value.sousTitre.Contains("482") && exR.Value.corps.Contains("Avant : 4 H et 2 O") &&
                     exR.Value.corps.Contains("exothermique"),
                $"explication « {exR?.titre} / {Plat(exR?.sousTitre ?? "")} »");
            Verifier(ReactionsChimiques.TexteEtat.Contains("exothermique"), $"équation et bilan au-dessus des produits : « {Plat(ReactionsChimiques.TexteEtat)} »");
            Apercu("reaction_produits", premierH2.transform.position + Vector3.up * 0.2f, 2.6f);
            if (ExplicationLiaison.Racine != null) Apercu("reaction_explication", ExplicationLiaison.Racine.position, 0f);
            Verifier(ExplicationLiaison.ZonesCachees == 0, $"l'explication de la réaction ne cache pas les produits ({ExplicationLiaison.ZonesCachees} zone(s) cachée(s))");
            log.AppendLine($"      (fiche à {AngleFiche(am.SpawnPoint.position)} du regard)");
            Apercu("vue_joueur_produits", am.SpawnPoint.position, 0f);
            yield return 7f;
            Verifier(ReactionsChimiques.ReactionProposee == null && !ReactionsChimiques.EtincelleVisible, "les produits ne réagissent plus entre eux");

            // Un réactif rapproché d'un produit : rien ne se passe, et l'étiquette dit pourquoi
            Presser("Ajouter_H2"); yield return 0.8f;
            var nouveauH2 = AtomesDe(cov, "H2").FirstOrDefault();
            var eau = AtomesDe(cov, "H2O").FirstOrDefault();
            if (nouveauH2 != null && eau != null)
            {
                var vrN = nouveauH2.GetComponent<AtomeVR>();
                vrN.tenuSimule = true; yield return 0.1f;
                Tenir(nouveauH2, eau.transform.position + versJoueur * 0.6f); yield return 0.5f;
                vrN.tenuSimule = false; Lacher(nouveauH2); yield return 0.8f;
                Verifier(ReactionsChimiques.TexteEtat.Contains("rien ne se passe") && ReactionsChimiques.TexteEtat.Contains("produit") &&
                         !ReactionsChimiques.EtincelleVisible && MemesCles(Cles(cov), "H2O", "H2O", "H2"),
                    $"H₂ rapproché d'une H₂O : pas d'étincelle, étiquette « {Plat(ReactionsChimiques.TexteEtat)} »");
                Apercu("reaction_rien", eau.transform.position + Vector3.up * 0.4f, 1.8f);
            }
            else Verifier(false, $"un H₂ ajouté à côté des produits ({am.GetActiveAtomCount()} atomes, molécules {string.Join(", ", Cles(cov))}, paillasse « {Plat(ReactionsChimiques.TexteBarre)} »)");

            // Autre réaction : la paillasse se vide, la liste revient
            Presser("AutreReaction"); yield return 0.5f;
            Verifier(am.GetActiveAtomCount() == 0 && ReactionsChimiques.Choisie == null && ReactionsChimiques.ChoixVisible && !ReactionsChimiques.BarreVisible,
                "bouton « Autre réaction » : paillasse vidée, liste des réactions de nouveau affichée");
        }
        else Verifier(false, "H₂ et O₂ apparus tout prêts");
        menu.OnQuitterClicked(); yield return 0.5f;
        Verifier(am.GetActiveAtomCount() == 0 && !ReactionsChimiques.EtincelleVisible && ReactionsChimiques.TexteEtat == "" &&
                 !ReactionsChimiques.ChoixVisible && !ReactionsChimiques.BarreVisible, "Quitter : tout est effacé");

        // Nouvelles réactions : hydrogénation de l'éthylène, chloration du méthane (réactifs déjà en bonnes proportions)
        foreach (var (idR, produitsR) in new[] { ("c2h4", new[] { "C2H6" }), ("ch3cl", new[] { "CH3Cl", "HCl" }) })
        {
            menu.OnReactionsClicked(); yield return 0.8f;
            Presser("Choix_" + idR); yield return 1.5f;
            var reactifsR = cov.Molecules.Where(CovalentBondSystem.EstComplete).ToList();
            if (ReactionsChimiques.Choisie == idR && reactifsR.Count == 2)
            {
                var x0 = reactifsR[0].atoms.First(x => x != null).gameObject;
                var x1 = reactifsR[1].atoms.First(x => x != null).gameObject;
                Vector3 versJoueur = Camera.main.transform.position - x0.transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                var vrx = x1.GetComponent<AtomeVR>();
                vrx.tenuSimule = true; yield return 0.1f;
                Tenir(x1, x0.transform.position + versJoueur * 0.7f); yield return 0.5f;
                vrx.tenuSimule = false; Lacher(x1); yield return 0.8f;
                bool proposeR = ReactionsChimiques.ReactionProposee == idR;
                ReactionsChimiques.Declencher();
                yield return 3.5f;
                var exR = ExplicationLiaison.Derniere;
                Verifier(proposeR && ReactionsChimiques.Realisee(idR) && MemesCles(Cles(cov), produitsR) && exR.HasValue && exR.Value.type == "reaction",
                    $"réaction {idR} : produits {string.Join(", ", Cles(cov))}, bilan « {Plat(exR?.sousTitre ?? "")} »");
                Apercu("reaction_" + idR, x0.transform.position + Vector3.up * 0.2f, 2.6f);
            }
            else Verifier(false, $"réaction {idR} : réactifs prêts ({string.Join(", ", Cles(cov))})");
            menu.OnQuitterClicked(); yield return 0.5f;
        }

        // Réactions acide-base : un proton H⁺ passe de l'acide au doublet non liant de la base
        log.AppendLine("\n-- 4 ter. Réactions acide-base (transfert d'un proton, ions, doublets)");
        foreach (var (idR, produitsR, ionCentre, chargeCentre, nomIon) in new[]
        {
            ("acide_eau", new[] { "H3O+" }, "O", 1, "oxonium"),
            ("nh4cl", new[] { "NH4+" }, "N", 1, "ammonium"),
            ("ammoniaque", new[] { "NH4+", "OH-" }, "N", 1, "ammonium"),
            ("neutralisation", new[] { "H2O", "H2O" }, "O", 0, (string)null),
        })
        {
            menu.OnReactionsClicked(); yield return 0.8f;
            Presser("Choix_" + idR); yield return 1.5f;
            var reactifsR = cov.Molecules.Where(CovalentBondSystem.EstComplete).ToList();
            if (ReactionsChimiques.Choisie == idR && reactifsR.Count == 2)
            {
                if (idR == "neutralisation")
                {
                    var etiquettes = reactifsR.Select(m => Plat(cov.TexteMoleculeDe(m.atoms[0]) ?? "")).ToList();
                    Verifier(etiquettes.Any(t => t.Contains("H3O+") && t.Contains("oxonium")) && etiquettes.Any(t => t.Contains("OH−") && t.Contains("hydroxyde")),
                        $"neutralisation : les ions apparaissent avec leur charge ({string.Join(" | ", etiquettes)})");
                }
                var x0 = reactifsR[0].atoms.First(x => x != null).gameObject;
                var x1 = reactifsR[1].atoms.First(x => x != null).gameObject;
                Vector3 versJoueur = Camera.main.transform.position - x0.transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                var vrx = x1.GetComponent<AtomeVR>();
                vrx.tenuSimule = true; yield return 0.1f;
                Tenir(x1, x0.transform.position + versJoueur * 0.7f); yield return 0.5f;
                vrx.tenuSimule = false; Lacher(x1); yield return 0.8f;
                bool proposeR = ReactionsChimiques.ReactionProposee == idR;
                int atomesAvant = am.GetActiveAtomCount();
                ReactionsChimiques.Declencher();
                yield return 1.6f;
                Apercu("acidebase_" + idR + "_approche", x0.transform.position + Vector3.up * 0.1f, 1.6f);
                yield return 3.2f;
                var exR = ExplicationLiaison.Derniere;
                var centre = cov.Molecules.Where(CovalentBondSystem.EstComplete).SelectMany(m => m.atoms)
                    .FirstOrDefault(a => a != null && CovalentBondSystem.ElementDeAtome(a).Symbole == ionCentre && ReactionsChimiques.Charge(a) == chargeCentre);
                var ionsSeuls = ReactionsChimiques.IonsSeuls.ToList();
                int chargeTotale = AtomController.Tous.Where(a => a != null).Sum(ReactionsChimiques.Charge);
                Verifier(proposeR && ReactionsChimiques.Realisee(idR) && MemesCles(Cles(cov), produitsR) && exR.HasValue && exR.Value.type == "reaction" &&
                         exR.Value.sousTitre.Contains("acide-base") && exR.Value.corps.Contains("doublet") && am.GetActiveAtomCount() == atomesAvant &&
                         centre != null && chargeTotale == 0,
                    $"réaction {idR} : produits {string.Join(", ", Cles(cov))}, {ionCentre} chargé {chargeCentre:+0;-0;0} {(centre != null ? "trouvé" : "ABSENT")}, " +
                    $"charge totale {chargeTotale}, explication « {Plat(exR?.sousTitre ?? "")} »");
                if (nomIon != null && centre != null)
                {
                    string etiquette = Plat(cov.TexteMoleculeDe(centre) ?? "");
                    var dv = DoubletsVisibles.Instance;
                    int doubletsCentre = dv != null && dv.Affiches.TryGetValue(centre, out var lc) ? lc.Count : -1;
                    Verifier(etiquette.Contains(nomIon) && etiquette.Contains("+") && doubletsCentre == (ionCentre == "N" ? 0 : 1),
                        $"{idR} : étiquette « {etiquette} », {doubletsCentre} doublet(s) sur {ionCentre}<sup>+</sup> (attendu {(ionCentre == "N" ? 0 : 1)})");
                }
                if (idR == "acide_eau" || idR == "nh4cl")
                {
                    var ionCl = ionsSeuls.FirstOrDefault(a => CovalentBondSystem.ElementDeAtome(a).Symbole == "Cl");
                    var dv = DoubletsVisibles.Instance;
                    int doubletsCl = ionCl != null && dv != null && dv.Affiches.TryGetValue(ionCl, out var lcl) ? lcl.Count : -1;
                    var etiquetteCl = GameObject.FindObjectsOfType<TMPro.TextMeshPro>().Where(t => t.name == "MoleculeName" && Plat(t.text).Contains("chlorure"))
                        .Select(t => Plat(t.text)).FirstOrDefault();
                    Verifier(ionCl != null && ReactionsChimiques.Charge(ionCl) == -1 && ionCl.valence == 0 && doubletsCl == 4 && etiquetteCl != null && etiquetteCl.Contains("Cl−"),
                        $"{idR} : ion chlorure seul (charge {(ionCl != null ? ReactionsChimiques.Charge(ionCl) : 99)}, {doubletsCl} doublets, étiquette « {etiquetteCl} »)");
                }
                if (idR == "nh4cl" && centre != null)
                {
                    var liés = cov.Molecules.First(m => m.atoms.Contains(centre)).atoms.Where(a => a != centre).ToList();
                    var anglesNH = new List<float>();
                    for (int i = 0; i < liés.Count; i++)
                        for (int j = i + 1; j < liés.Count; j++)
                            anglesNH.Add(Vector3.Angle(liés[i].transform.position - centre.transform.position, liés[j].transform.position - centre.transform.position));
                    Verifier(liés.Count == 4 && anglesNH.All(a => Mathf.Abs(a - 109.47f) < 4f),
                        $"NH₄⁺ tétraédrique : angles {string.Join(", ", anglesNH.Select(a => a.ToString("0")))}°");
                }
                Apercu("acidebase_" + idR, x0.transform.position + Vector3.up * 0.2f, 2.2f);
            }
            else Verifier(false, $"réaction {idR} : réactifs prêts ({string.Join(", ", Cles(cov))}, choisie {ReactionsChimiques.Choisie})");
            menu.OnQuitterClicked(); yield return 0.5f;
        }
        Verifier(!ReactionsChimiques.IonsSeuls.Any() && GameObject.FindObjectsOfType<TMPro.TextMeshPro>().All(t => !(t.name == "MoleculeName" && t.gameObject.activeInHierarchy)),
            "Quitter : les ions et leurs étiquettes disparaissent");
        {
            menu.OnReactionsClicked(); yield return 0.8f;
            var choixR = GameObject.Find("ChoixReaction");
            var boutonsR = ReactionsChimiques.Catalogue.Select(r => GameObject.Find("Choix_" + r.id)?.GetComponent<Collider>()?.bounds).ToList();
            float basR = boutonsR.Where(x => x.HasValue).Select(x => x.Value.min.y).DefaultIfEmpty(-1f).Min();
            Verifier(boutonsR.All(x => x.HasValue) && basR > 0.45f && ExplicationLiaison.ZonesCachees == 0,
                $"liste des {boutonsR.Count} réactions : toutes affichées, la plus basse à {basR:0.00} m du sol, rien de caché par le mode d'emploi");
            if (choixR != null) Apercu("reaction_choix_12", choixR.transform.position + Vector3.down * 0.4f, 2.3f);
            menu.OnQuitterClicked(); yield return 0.5f;
        }

        // ================= 6. Mode Défis (niveaux et étoiles)
        log.AppendLine("\n-- 6. Mode Défis : niveaux et étoiles");
        menu.OnQuitterClicked(); yield return 0.5f;
        Defis.EffacerScores();
        Enseignant.ToutRemettre();
        {
            var mainMenu = Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == "MainMenu" && g.scene.IsValid());
            var boutonDefis = mainMenu.transform.Find("Défis");
            var noms = new[] { "Visualiser atome", "Réaliser liaison", "Réactions", "Défis", "Quitter" };
            var bornes = noms.Select(n => mainMenu.transform.Find(n)?.GetComponent<Collider>()?.bounds).ToList();
            var cadre = mainMenu.transform.Find("Cadre_Menu").GetComponent<Renderer>().bounds;
            bool ordonnes = bornes.All(b => b.HasValue) && Enumerable.Range(0, noms.Length - 1).All(i => bornes[i].Value.min.y > bornes[i + 1].Value.max.y);
            bool dansCadre = bornes.All(b => b.HasValue && b.Value.min.y > cadre.min.y && b.Value.max.y < cadre.max.y);
            Verifier(boutonDefis != null && boutonDefis.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>() != null && ordonnes && dansCadre,
                $"boutons « Réactions » et « Défis » ajoutés au menu, 5 boutons dans l'ordre sans chevauchement et dans le cadre " +
                $"({string.Join(", ", bornes.Select(b => b.HasValue ? b.Value.center.y.ToString("0.00") : "?"))} m ; cadre {cadre.min.y:0.00}–{cadre.max.y:0.00})");
            if (mainMenu.activeSelf == false) mainMenu.SetActive(true);
            Apercu("menu_defis", boutonDefis != null ? boutonDefis.position : mainMenu.transform.position, 1.6f);
            mainMenu.SetActive(false);
        }

        // Le bouton Défis ouvre le choix du niveau
        menu.OnDefisClicked(); yield return 0.5f;
        {
            var dPanneau = GameObject.Find("ChoixNiveauDefis");
            var dTitre = dPanneau != null ? dPanneau.transform.Find("Titre")?.GetComponent<TMPro.TextMeshPro>() : null;
            int dSprites = 0;
            if (dTitre != null) { dTitre.ForceMeshUpdate(); dSprites = dTitre.textInfo.characterInfo.Take(dTitre.textInfo.characterCount).Count(c => c.elementType == TMPro.TMP_TextElementType.Sprite); }
            var dCollege = GameObject.Find("Niveau_college")?.GetComponentInChildren<TMPro.TextMeshPro>();
            var dLycee = GameObject.Find("Niveau_lycee")?.GetComponentInChildren<TMPro.TextMeshPro>();
            var dExpert = GameObject.Find("Niveau_expert")?.GetComponentInChildren<TMPro.TextMeshPro>();
            Verifier(Defis.ChoixOuvert && !Defis.Actif && dCollege != null && dLycee != null && dExpert != null && GameObject.Find("BoutonEnseignant") != null &&
                     Plat(dCollege.text).Contains("Collège") && Plat(dCollege.text).Contains("0/21") && Plat(dLycee.text).Contains("0/30") &&
                     Plat(dExpert.text).Contains("Expert") && Plat(dExpert.text).Contains("0/21") &&
                     am.GetActiveAtomCount() == 0 && menu.GetCurrentMode() == MenuManager.EAppMode.None,
                $"Défis : choix du niveau « {Plat(dCollege?.text ?? "?")} » / « {Plat(dLycee?.text ?? "?")} » / « {Plat(dExpert?.text ?? "?")} »");
            var bornesNiveaux = new[] { "Niveau_college", "Niveau_lycee", "Niveau_expert", "BoutonEnseignant" }
                .Select(n => GameObject.Find(n)?.GetComponent<Collider>()?.bounds).ToList();
            Verifier(bornesNiveaux.All(x => x.HasValue) && Enumerable.Range(0, 3).All(i => bornesNiveaux[i].Value.min.y > bornesNiveaux[i + 1].Value.max.y - 0.001f) &&
                     bornesNiveaux[3].Value.min.y > 0.5f,
                $"3 niveaux et le bouton Enseignant les uns sous les autres, au-dessus du sol ({string.Join(", ", bornesNiveaux.Select(x => x.HasValue ? x.Value.center.y.ToString("0.00") : "?"))} m)");
            // Défis du niveau Expert : les réactions existent, les formules sont des molécules connues
            var expert = Defis.Niveaux.Length == 3 ? Defis.Niveaux[2].defis : new Defis.Defi[0];
            Verifier(expert.Length == 7 && expert.Where(d => d.reaction != null).All(d => ReactionsChimiques.Trouver(d.reaction) != null) &&
                     expert.Count(d => d.type == MenuManager.EBondType.Reaction) == 3 && expert.Select(d => d.id).Distinct().Count() == 7 &&
                     !expert.Any(d => Defis.Niveaux.Take(2).Any(n => n.defis.Any(x => x.id == d.id))),
                $"niveau Expert : {expert.Length} défis ({string.Join(", ", expert.Select(d => d.id))}), réactions trouvées, identifiants uniques");
            Verifier(SpriteEtoiles.Pret && dSprites == 9, $"étoiles dessinées dans le texte : {dSprites} images (9 attendues : ★★★ ★★☆ ★☆☆)");
            if (dPanneau != null) Apercu("defis_niveaux", dPanneau.transform.position, 0f);
        }

        // Menu pendant le choix du niveau : il se referme, pas de pause (ici avec le geste de la main, comme sans manette)
        int gestesAvant = MenuMains.Gestes;
        MenuMains.Basculer(); yield return 0.3f;
        Verifier(Object.FindObjectOfType<MenuMains>() != null && MenuMains.Gestes == gestesAvant + 1 && menu.menuRoot != null && menu.menuRoot.activeSelf,
            "geste « menu » de la main : MenuMains installé, le menu s'ouvre comme avec le bouton de la manette");
        Verifier(!Defis.ChoixOuvert && menu.TexteBandeauPause == null, "Menu pendant le choix du niveau : le choix se referme, rien en pause");
        menu.ToggleMenuVisibility(); yield return 0.2f;
        menu.OnDefisClicked(); yield return 0.5f;

        Presser("Niveau_college"); yield return 0.5f;
        var exDefi = ExplicationLiaison.Derniere;
        Verifier(Defis.Actif && Defis.NiveauCourant == 0 && Defis.Index == 0 && !Defis.ChoixOuvert && Defis.TexteBanniere.Contains("Collège · Défi 1/7") &&
                 Plat(Defis.TexteBanniere).Contains("0/21") && Clignotent(cases).SequenceEqual(new[] { "H" }) &&
                 exDefi.HasValue && exDefi.Value.type == "defi" && exDefi.Value.corps.Contains("Score") && exDefi.Value.sousTitre.Contains("Collège"),
            $"niveau Collège, défi 1 lancé : bannière « {Plat(Defis.TexteBanniere)} », cases {string.Join(" ", Clignotent(cases))}, consigne « {exDefi?.titre} »");
        if (ExplicationLiaison.Racine != null) Apercu("defi_consigne", ExplicationLiaison.Racine.position, 0f);
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        Tenir(a[1], Pres(a[0], a[1], 0.45f)); yield return 1.5f; Lacher(a[1]);
        Verifier(Defis.Reussi && Defis.EtoilesGagnees == 3 && Defis.Etoiles("h2") == 3 && Defis.TexteBanniere.Contains("Bravo") && Defis.TexteBanniere.Contains("score maximum"),
            $"H₂ formé sans aide : 3 étoiles, bannière « {Plat(Defis.TexteBanniere)} »");
        Apercu("defi_reussi", a[0].transform.position + Vector3.up * 0.3f, 2.2f);
        {
            var ban = GameObject.Find("BanniereDefi")?.GetComponent<TMPro.TextMeshPro>();
            var fondBan = ban != null ? ban.transform.Find("Fond") : null;
            bool couvre = fondBan != null && fondBan.gameObject.activeSelf && fondBan.GetComponent<Renderer>().enabled &&
                          fondBan.localScale.x > ban.textBounds.size.x && fondBan.localScale.y > ban.textBounds.size.y;
            var nomH2 = GameObject.Find("MoleculeName");
            Verifier(couvre && nomH2 != null && nomH2.transform.Find("Fond") != null,
                $"cartouche sombre derrière la bannière ({(fondBan != null ? fondBan.localScale.ToString("F2") : "absent")}) et derrière le nom de la molécule");
            // Deux étiquettes au même endroit : la moins importante monte au-dessus de l'autre
            var cam = Camera.main;
            Vector3 ici = cam.transform.position + cam.transform.forward * 1.5f;
            var haute = EtiquetteChimie.CreerAvecFond("TestHaute", 2); haute.text = "Étiquette importante"; haute.fontSize = 0.5f;
            var basse = EtiquetteChimie.CreerAvecFond("TestBasse", 0); basse.text = "Étiquette secondaire"; basse.fontSize = 0.5f;
            foreach (var t in new[] { haute, basse }) { t.transform.position = ici; t.transform.rotation = Quaternion.LookRotation(ici - cam.transform.position); }
            yield return 0.2f;
            var fh = haute.GetComponent<FondEtiquette>(); var fb = basse.GetComponent<FondEtiquette>();
            Rect rh = fh.RectEcran(cam), rb = fb.RectEcran(cam);
            Verifier(fh.Decalage < 0.001f && fb.Decalage > 0.02f && !rh.Overlaps(rb) && rb.yMin >= rh.yMax,
                $"étiquettes superposées : la secondaire monte de {fb.Decalage:0.000} m au-dessus de l'importante (elle : {fh.Decalage:0.000} m ; écran {rh} / {rb})");
            Apercu("etiquettes_rangees", ici, 0f);
            Object.Destroy(haute.gameObject); Object.Destroy(basse.gameObject);
        }
        yield return 8.5f;
        Verifier(Defis.Index == 1 && !Defis.Reussi && am.GetActiveAtomCount() == 0 && Defis.TexteBanniere.Contains("Défi 2/7") && Plat(Defis.TexteBanniere).Contains("3/21") &&
                 Clignotent(cases).OrderBy(x => x).SequenceEqual(new[] { "H", "O" }),
            $"passage automatique au défi 2 : scène vide, « {Plat(Defis.TexteBanniere)} », cases {string.Join(" ", Clignotent(cases))}");

        // Une autre molécule ne valide pas le défi
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        Tenir(a[1], Pres(a[0], a[1], 0.45f)); yield return 1.5f; Lacher(a[1]);
        Verifier(!Defis.Reussi, "défi « eau » : former H₂ ne suffit pas");

        // Pause pendant un défi, puis reprise par le bouton Défis
        var banniere = GameObject.Find("BanniereDefi");
        bool avantPause = Montre(banniere) && a.All(Montre);
        menu.ToggleMenuVisibility(); yield return 0.3f;
        string dPause = menu.TexteBandeauPause;
        Verifier(avantPause && !Montre(banniere) && a.All(x => !Montre(x)) && !Montre(GameObject.Find("MoleculeName")) &&
                 a.All(x => x.GetComponents<UnityEngine.XR.Interaction.Toolkit.XRBaseInteractable>().All(i => !i.enabled)) && menu.ElementsMasques > 0,
            $"pause pendant le défi : bannière, atomes et étiquettes masqués ({menu.ElementsMasques} éléments), atomes non attrapables");
        if (banniere != null) Apercu("defi_pause", banniere.transform.position, 0f);
        menu.OnDefisClicked(); yield return 0.3f;
        Verifier(Montre(banniere) && a.All(Montre) && menu.ElementsMasques == 0 &&
                 a.All(x => x.GetComponents<UnityEngine.XR.Interaction.Toolkit.XRBaseInteractable>().All(i => i.enabled)),
            "reprise du défi : bannière et atomes réapparaissent, de nouveau attrapables");
        Verifier(Defis.Actif && Defis.Index == 1 && am.GetActiveAtomCount() == 2 && menu.GetCurrentMode() == MenuManager.EAppMode.Bonding_AtomSelection &&
                 !Defis.ChoixOuvert && dPause != null && dPause.Contains("Défis, Collège (défi 2)") &&
                 Clignotent(cases).OrderBy(x => x).SequenceEqual(new[] { "H", "O" }),
            $"Menu (« {Plat(dPause ?? "")} ») puis Défis : on retrouve le défi 2 et ses atomes ({am.GetActiveAtomCount()})");

        // Bloqué depuis 2 minutes : 2e indice et bouton « Passer ce défi »
        Verifier(!Defis.PasserPropose, "pas de bouton « Passer » au début du défi");
        Defis.SimulerAttente(130f); yield return 0.3f;
        Verifier(Defis.PasserPropose && Defis.TexteBanniere.Contains("Indice") && Defis.TexteBanniere.Contains("2 atomes H"),
            $"après 2 min : « {Plat(Defis.TexteBanniere)} » et bouton « Passer ce défi »");
        var boutonPasser = GameObject.Find("BoutonPasserDefi");
        if (boutonPasser != null) Apercu("defi_passer", boutonPasser.transform.position, 1.4f);
        Defis.Passer(); yield return 0.3f;
        Verifier(Defis.Index == 2 && !Defis.Reussi && !Defis.PasserPropose && Defis.TexteBanniere.Contains("Défi 3/7") && Defis.Etoiles("h2o") == 0,
            $"« Passer » : défi 3 lancé sans valider le 2, 0 étoile (« {Plat(Defis.TexteBanniere)} »)");

        // Défi 3 (CH₄) avec l'indice de secours et 3 liaisons refusées : 1 étoile
        Defis.SimulerErreurs(3); Defis.SimulerAttente(130f); yield return 0.3f;
        Cliquer(cases, "Carbone");
        for (int i = 0; i < 4; i++) Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        if (a.Count == 5)
        {
            foreach (var x in a.Skip(1)) { Tenir(x, Pres(a[0], x, 0.42f)); yield return 1.2f; Lacher(x); }
            Verifier(Defis.Reussi && Defis.EtoilesGagnees == 1 && Defis.Etoiles("ch4") == 1 &&
                     Plat(Defis.TexteBanniere).Contains("indice de secours") && Plat(Defis.TexteBanniere).Contains("3 liaisons refusées"),
                $"CH₄ avec l'indice et 3 erreurs : 1 étoile (« {Plat(Defis.TexteBanniere)} »)");
            Apercu("defi_une_etoile", a[0].transform.position + Vector3.up * 0.3f, 2.2f);
        }
        else Verifier(false, $"défi CH₄ : 5 atomes apparus ({a.Count})");

        // Refaire H₂ avec l'indice : 2 étoiles, mais le record de 3 étoiles reste
        Defis.AllerA(menu, 0, 0); yield return 0.5f;
        Defis.SimulerAttente(130f); yield return 0.3f;
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        Tenir(a[1], Pres(a[0], a[1], 0.45f)); yield return 1.5f; Lacher(a[1]);
        Verifier(Defis.Reussi && Defis.EtoilesGagnees == 2 && Defis.Etoiles("h2") == 3 && Plat(Defis.TexteBanniere).Contains("record reste"),
            $"H₂ refait avec l'indice : 2 étoiles, record de 3 gardé (« {Plat(Defis.TexteBanniere)} »)");

        // Défi 6 du Collège : synthèse de l'eau (H₂ et O₂ prêts ; on ajoute un H₂, on rapproche, étincelle)
        Defis.AllerA(menu, 0, 5); yield return 1f;
        Verifier(Defis.TexteBanniere.Contains("Défi 6/7") && Clignotent(cases).Count == 0 && menu.GetCurrentBondType() == MenuManager.EBondType.Reaction &&
                 ReactionsChimiques.Choisie == "eau" && MemesCles(Cles(cov), "H2", "O2") && GameObject.Find("AutreReaction") == null,
            $"défi « synthèse de l'eau » : « {Plat(Defis.TexteBanniere)} », réactifs prêts ({string.Join(", ", Cles(cov))}), pas de bouton « Autre réaction »");
        Presser("Ajouter_H2"); yield return 0.8f;
        {
            var h2s = AtomesDe(cov, "H2");
            var o2s = AtomesDe(cov, "O2");
            if (h2s.Count == 2 && o2s.Count == 1)
            {
                Vector3 versJoueur = Camera.main.transform.position - h2s[0].transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                foreach (var (x, cible) in new[] { (o2s[0], h2s[0].transform.position + versJoueur * 0.7f), (h2s[1], h2s[0].transform.position - versJoueur * 0.7f) })
                {
                    var vrx = x.GetComponent<AtomeVR>();
                    vrx.tenuSimule = true; yield return 0.1f;
                    Tenir(x, cible); yield return 0.5f;
                    vrx.tenuSimule = false; Lacher(x); yield return 0.3f;
                }
                yield return 0.5f;
                bool propose = ReactionsChimiques.ReactionProposee == "eau";
                ReactionsChimiques.Declencher();
                yield return 3.5f;
                Verifier(propose && Defis.Reussi && Defis.EtoilesGagnees == 3, $"synthèse de l'eau réussie : « {Plat(Defis.TexteBanniere)} »");
            }
            else Verifier(false, $"synthèse de l'eau : 2 H₂ et 1 O₂ sur la paillasse ({string.Join(", ", Cles(cov))})");
        }

        // Défi 7 du Collège : combustion du méthane (CH₄ et O₂ prêts ; on ajoute un O₂), puis bilan du niveau
        Defis.AllerA(menu, 0, 6); yield return 1f;
        Verifier(ReactionsChimiques.Choisie == "ch4" && MemesCles(Cles(cov), "CH4", "O2") && am.GetActiveAtomCount() == 7,
            $"défi « combustion du méthane » : CH₄ et O₂ prêts ({string.Join(", ", Cles(cov))})");
        Presser("Ajouter_O2"); yield return 0.8f;
        {
            var carbone = AtomesDe(cov, "CH4").FirstOrDefault();
            var o2s = AtomesDe(cov, "O2");
            if (carbone != null && o2s.Count == 2)
            {
                carbone = cov.MoleculeDe(Cov(carbone)).atoms.First(x => CovalentBondSystem.ElementDeAtome(x).Symbole == "C").gameObject;
                Vector3 versJoueur = Camera.main.transform.position - carbone.transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                Vector3 cote = Vector3.Cross(Vector3.up, versJoueur);
                foreach (var (x, cible) in new[] { (o2s[0], carbone.transform.position + cote * 0.8f), (o2s[1], carbone.transform.position - cote * 0.8f) })
                {
                    var vrx = x.GetComponent<AtomeVR>();
                    vrx.tenuSimule = true; yield return 0.1f;
                    Tenir(x, cible); yield return 0.5f;
                    vrx.tenuSimule = false; Lacher(x); yield return 0.3f;
                }
                yield return 0.5f;
                Verifier(ReactionsChimiques.ReactionProposee == "ch4" && ReactionsChimiques.EtincelleVisible,
                    $"CH₄ + 2 O₂ rapprochés : étincelle proposée (« {Plat(ReactionsChimiques.TexteEtat)} »)");
                ReactionsChimiques.Declencher();
                yield return 3.5f;
                var exCh4 = ExplicationLiaison.Derniere;
                Verifier(Defis.Reussi && MemesCles(Cles(cov), "CO2", "H2O", "H2O") && Cov(carbone).liaisonsActives == 4 &&
                         exCh4.HasValue && exCh4.Value.corps.Contains("799") && exCh4.Value.sousTitre.Contains("802"),
                    $"combustion : CO₂ + 2 H₂O formés ({string.Join(", ", Cles(cov))}), bilan « {Plat(exCh4?.sousTitre ?? "")} »");
                Apercu("reaction_methane", carbone.transform.position + Vector3.up * 0.2f, 3f);
                yield return 8.5f;
                var fin = ExplicationLiaison.Derniere;
                int dTotal = Defis.EtoilesNiveau(0);   // H₂ 3, eau 0, CH₄ 1, CO₂ 0, NaCl 0, synthèse 3, combustion 3
                Verifier(Defis.Termine && dTotal == 10 && Plat(Defis.TexteBanniere).Contains("Niveau Collège terminé") && Plat(Defis.TexteBanniere).Contains("10/21") &&
                         fin.HasValue && fin.Value.type == "niveau_termine" && fin.Value.grand == "10/21" &&
                         Plat(fin.Value.corps).Contains("Eau H2O (pas encore réussi)") && fin.Value.corps.Contains("Lycée"),
                    $"fin du niveau Collège : « {Plat(Defis.TexteBanniere)} », bilan {fin?.grand} « {Plat(fin?.corps ?? "")} »");
                if (ExplicationLiaison.Racine != null) Apercu("defis_bilan", ExplicationLiaison.Racine.position, 0f);
            }
            else Verifier(false, $"combustion : CH₄ et 2 O₂ sur la paillasse ({string.Join(", ", Cles(cov))})");
        }

        // Lycée, défi 3 : HCN (liaison triple C≡N, puis H sur le carbone)
        Defis.AllerA(menu, 1, 2); yield return 0.5f;
        Verifier(Defis.TexteBanniere.Contains("Lycée · Défi 3/10") && Clignotent(cases).OrderBy(x => x).SequenceEqual(new[] { "C", "H", "N" }),
            $"Lycée, défi 3 : « {Plat(Defis.TexteBanniere)} », cases {string.Join(" ", Clignotent(cases))}");
        Cliquer(cases, "Carbone"); Cliquer(cases, "Azote"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        if (a.Count == 3)
        {
            Tenir(a[1], Pres(a[0], a[1], 0.42f)); yield return 1.5f; Lacher(a[1]);
            Tenir(a[2], Pres(a[0], a[2], 0.42f)); yield return 1.5f; Lacher(a[2]);
            Verifier(Defis.Reussi && Defis.Etoiles("hcn") == 3 && Cov(a[0]).liaisonsActives == 4, $"HCN formé : « {Plat(Defis.TexteBanniere)} »");
            Apercu("defi_hcn", a[0].transform.position + Vector3.up * 0.2f, 1.6f);
        }
        else Verifier(false, $"défi HCN : 3 atomes apparus ({a.Count})");

        // Piège de HCN : H lié d'abord à l'azote, puis le carbone arrive → le H passe sur le carbone, C≡N triple
        Defis.AllerA(menu, 1, 2); yield return 0.5f;
        Cliquer(cases, "Carbone"); Cliquer(cases, "Azote"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        if (a.Count == 3)
        {
            Tenir(a[2], Pres(a[1], a[2], 0.42f)); yield return 1.5f; Lacher(a[2]);
            bool hSurN = Cov(a[1]).liaisonsActives == 1 && Cov(a[2]).liaisonsActives == 1;
            Tenir(a[0], Pres(a[1], a[0], 0.42f)); yield return 1.5f; Lacher(a[0]);
            yield return 1f;
            var exHcn = ExplicationLiaison.Derniere;
            Verifier(hSurN && Defis.Reussi && Cov(a[0]).liaisonsActives == 4 && Cov(a[1]).liaisonsActives == 3 && MemesCles(Cles(cov), "HCN") &&
                     exHcn.HasValue && Plat(exHcn.Value.corps).Contains("quitté"),
                $"H d'abord sur N, puis C : le H passe sur C, HCN complet ({string.Join(", ", Cles(cov))}), « {Plat(exHcn?.corps ?? "").Substring(0, System.Math.Min(160, Plat(exHcn?.corps ?? "").Length))} »");
            Apercu("defi_hcn_reorganise", a[0].transform.position + Vector3.up * 0.2f, 1.6f);
        }
        else Verifier(false, $"piège HCN : 3 atomes apparus ({a.Count})");

        // Lycée, défi 4 : MgCl₂
        Defis.AllerA(menu, 1, 3); yield return 0.5f;
        Cliquer(cases, "Magnesium"); Cliquer(cases, "Chlore"); Cliquer(cases, "Chlore");
        yield return 1.2f;
        a = am.GetActiveAtomCount() == 3 ? am.GetActiveAtoms() : a;
        if (am.GetActiveAtomCount() == 3)
        {
            Tenir(a[1], Pres(a[0], a[1], 0.4f)); yield return 5f; Lacher(a[1]);
            Verifier(!Defis.Reussi, "MgCl : pas encore réussi (Mg⁺ n'est pas stable)");
            Tenir(a[2], Pres(a[0], a[2], 0.4f)); yield return 5f; Lacher(a[2]);
            Verifier(Defis.Reussi, $"défi MgCl₂ réussi : « {Plat(Defis.TexteBanniere)} »");
        }
        else Verifier(false, $"défi MgCl₂ : 3 atomes apparus ({am.GetActiveAtomCount()})");

        // Lycée, défi 6 : AlCl₃
        Defis.AllerA(menu, 1, 5); yield return 0.5f;
        cases.First(c => ElementsChimiques.Trouver(c.elementName)?.Symbole == "Al").SelectElementFromTable();
        Cliquer(cases, "Chlore"); Cliquer(cases, "Chlore"); Cliquer(cases, "Chlore");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        if (a.Count == 4)
        {
            foreach (var x in a.Skip(1)) { Tenir(x, Pres(a[0], x, 0.4f)); yield return 5f; Lacher(x); }
            Verifier(Defis.Reussi && Defis.Etoiles("alcl3") == 3 && Defis.ErreursDefi == 0, $"défi AlCl₃ réussi sans erreur comptée ({Defis.ErreursDefi}) : « {Plat(Defis.TexteBanniere)} »");
        }
        else Verifier(false, $"défi AlCl₃ : 4 atomes apparus ({a.Count})");

        // Lycée, défi 7 : liaison hydrogène, puis passage à la synthèse de HCl
        Defis.AllerA(menu, 1, 6); yield return 0.5f;
        Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        Cliquer(cases, "Oxygen"); Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        if (a.Count == 6)
        {
            foreach (var (c, x) in new[] { (a[0], a[1]), (a[0], a[2]), (a[3], a[4]), (a[3], a[5]) })
            { Tenir(x, Pres(c, x, 0.42f)); yield return 1.2f; Lacher(x); }
            var vr = a[3].GetComponent<AtomeVR>();
            vr.tenuSimule = true; yield return 0.1f;
            Tenir(a[3], a[1].transform.position + (a[1].transform.position - a[0].transform.position).normalized * 0.5f);
            yield return 1f;
            vr.tenuSimule = false; Lacher(a[3]);
            Verifier(Defis.Reussi, $"défi liaison hydrogène réussi : « {Plat(Defis.TexteBanniere)} »");
            yield return 8.5f;
            Verifier(Defis.Index == 7 && Defis.TexteBanniere.Contains("Défi 8/10") && ReactionsChimiques.Choisie == "hcl" && MemesCles(Cles(cov), "Cl2", "H2"),
                $"défi 8 (synthèse de HCl) lancé : « {Plat(Defis.TexteBanniere)} », réactifs prêts ({string.Join(", ", Cles(cov))})");
        }
        else Verifier(false, $"défi liaison hydrogène : 6 atomes apparus ({a.Count})");

        // Synthèse de HCl : H₂ + Cl₂ déjà dans les bonnes proportions, on rapproche et on déclenche
        {
            var h2s = AtomesDe(cov, "H2");
            var cl2s = AtomesDe(cov, "Cl2");
            if (h2s.Count == 1 && cl2s.Count == 1)
            {
                Vector3 versJoueur = Camera.main.transform.position - h2s[0].transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                var vrx = cl2s[0].GetComponent<AtomeVR>();
                vrx.tenuSimule = true; yield return 0.1f;
                Tenir(cl2s[0], h2s[0].transform.position + versJoueur * 0.7f); yield return 0.5f;
                vrx.tenuSimule = false; Lacher(cl2s[0]); yield return 0.8f;
                bool propose = ReactionsChimiques.ReactionProposee == "hcl";
                ReactionsChimiques.Declencher();
                yield return 3.5f;
                Verifier(propose && Defis.Reussi && MemesCles(Cles(cov), "ClH", "ClH"), $"synthèse de HCl réussie ({string.Join(", ", Cles(cov))}) : « {Plat(Defis.TexteBanniere)} »");
            }
            else Verifier(false, $"synthèse de HCl : H₂ et Cl₂ sur la paillasse ({string.Join(", ", Cles(cov))})");
        }

        // Lycée, défi 9 : synthèse de l'ammoniac (N₂ + 3 H₂), puis bilan du niveau
        Defis.AllerA(menu, 1, 8); yield return 1f;
        Presser("Ajouter_H2"); yield return 0.8f;
        Presser("Ajouter_H2"); yield return 0.8f;
        {
            var n2 = AtomesDe(cov, "N2").FirstOrDefault();
            var h2s = AtomesDe(cov, "H2");
            if (n2 != null && h2s.Count == 3)
            {
                Vector3 versJoueur = Camera.main.transform.position - n2.transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                Vector3 cote = Vector3.Cross(Vector3.up, versJoueur);
                var cibles = new[] { n2.transform.position + cote * 0.7f, n2.transform.position - cote * 0.7f, n2.transform.position + versJoueur * 0.7f };
                for (int i = 0; i < 3; i++)
                {
                    var vrx = h2s[i].GetComponent<AtomeVR>();
                    vrx.tenuSimule = true; yield return 0.1f;
                    Tenir(h2s[i], cibles[i]); yield return 0.5f;
                    vrx.tenuSimule = false; Lacher(h2s[i]); yield return 0.3f;
                }
                yield return 0.5f;
                bool propose = ReactionsChimiques.ReactionProposee == "nh3";
                ReactionsChimiques.Declencher();
                yield return 3.5f;
                Verifier(propose && Defis.Reussi && MemesCles(Cles(cov), "H3N", "H3N"), $"synthèse de l'ammoniac réussie ({string.Join(", ", Cles(cov))}) : « {Plat(Defis.TexteBanniere)} »");
            }
            else Verifier(false, $"synthèse de l'ammoniac : N₂ et 3 H₂ sur la paillasse ({string.Join(", ", Cles(cov))})");
        }

        // Lycée, défi 10 : décomposition de l'eau oxygénée (2 H₂O₂ → 2 H₂O + O₂), puis bilan du niveau
        Defis.AllerA(menu, 1, 9); yield return 1f;
        Verifier(ReactionsChimiques.Choisie == "h2o2" && MemesCles(Cles(cov), "H2O2") && am.GetActiveAtomCount() == 4,
            $"défi « eau oxygénée » : H₂O₂ prêt ({string.Join(", ", Cles(cov))})");
        Presser("Ajouter_H2O2"); yield return 0.8f;
        {
            var hh = AtomesDe(cov, "H2O2");
            if (hh.Count == 2)
            {
                Vector3 versJoueur = Camera.main.transform.position - hh[0].transform.position; versJoueur.y = 0f; versJoueur.Normalize();
                var vrx = hh[1].GetComponent<AtomeVR>();
                vrx.tenuSimule = true; yield return 0.1f;
                Tenir(hh[1], hh[0].transform.position + versJoueur * 0.7f); yield return 0.5f;
                vrx.tenuSimule = false; Lacher(hh[1]); yield return 0.8f;
                bool propose = ReactionsChimiques.ReactionProposee == "h2o2";
                ReactionsChimiques.Declencher();
                yield return 3.5f;
                var exH2o2 = ExplicationLiaison.Derniere;
                Verifier(propose && Defis.Reussi && MemesCles(Cles(cov), "H2O", "H2O", "O2") && exH2o2.HasValue && exH2o2.Value.corps.Contains("146"),
                    $"décomposition de l'eau oxygénée ({string.Join(", ", Cles(cov))}) : « {Plat(Defis.TexteBanniere)} », bilan « {Plat(exH2o2?.sousTitre ?? "")} »");
                Apercu("reaction_h2o2", hh[0].transform.position + Vector3.up * 0.2f, 3f);
                yield return 8.5f;
                var fin = ExplicationLiaison.Derniere;
                Verifier(Defis.Termine && Plat(Defis.TexteBanniere).Contains("Niveau Lycée terminé") && fin.HasValue && fin.Value.type == "niveau_termine" &&
                         fin.Value.corps.Contains("étoiles qui manquent"),
                    $"fin du niveau Lycée : « {Plat(Defis.TexteBanniere)} », bilan {fin?.grand}");
            }
            else Verifier(false, $"eau oxygénée : 2 H₂O₂ sur la paillasse ({string.Join(", ", Cles(cov))})");
        }

        // Retour au choix du niveau : scores à jour, reprise au premier défi pas encore réussi, effacement des scores
        menu.OnQuitterClicked(); yield return 0.5f;
        Verifier(!Defis.Ouvert && !GameObject.Find("BanniereDefi"), "Quitter : fin du mode Défis, bannière masquée");
        menu.OnDefisClicked(); yield return 0.5f;
        {
            var dCollege = GameObject.Find("Niveau_college")?.GetComponentInChildren<TMPro.TextMeshPro>();
            Verifier(dCollege != null && Plat(dCollege.text).Contains("10/21") && Plat(dCollege.text).Contains("4 réussis"),
                $"choix du niveau à jour : « {Plat(dCollege?.text ?? "?")} »");
        }
        Presser("Niveau_college"); yield return 0.5f;
        Verifier(Defis.Actif && Defis.Index == 1, $"Collège repris au premier défi pas encore réussi : défi {Defis.Index + 1} (eau)");
        menu.ToggleMenuVisibility(); yield return 0.2f;
        menu.OnDefisClicked(); yield return 0.3f;   // reprise du défi en cours
        menu.OnQuitterClicked(); yield return 0.3f;
        menu.OnDefisClicked(); yield return 0.5f;

        // ================= 6 bis. Mode enseignant
        log.AppendLine("\n-- 6 bis. Mode enseignant");
        Enseignant.ToutRemettre();
        Presser("BoutonEnseignant"); yield return 0.4f;
        Verifier(Enseignant.Ouvert && !Enseignant.Deverrouille && !Defis.ChoixOuvert && GameObject.Find("Touche_5") != null,
            "bouton « Enseignant » : clavier du code à la place du choix du niveau");
        foreach (char ch in "0000") Enseignant.Taper(ch);
        yield return 0.2f;
        Verifier(!Enseignant.Deverrouille && Enseignant.Message.Contains("incorrect"), $"mauvais code : refusé (« {Enseignant.Message} »)");
        Presser("Touche_1"); yield return 0.4f;
        foreach (char ch in "234") Enseignant.Taper(ch);
        yield return 0.3f;
        Verifier(Enseignant.Deverrouille && GameObject.Find("NiveauImpose_1") != null && GameObject.Find("Defi_co2") != null && GameObject.Find("Elements_2") != null,
            "code 1234 (touche 1 visée, puis 2-3-4) : réglages affichés");
        { var pe = GameObject.Find("PanneauEnseignant"); if (pe != null) Apercu("enseignant_reglages", pe.transform.position, 0f); }
        Presser("NiveauImpose_1"); yield return 0.4f;
        Presser("Defi_co2"); yield return 0.4f;
        Presser("Elements_1"); yield return 0.4f;
        Presser("Tutoriel_1"); yield return 0.4f;
        Verifier(Enseignant.TutorielAuLancement == 1 && Tutoriel.ALancerAuDemarrage, "réglage enseignant : tutoriel à chaque lancement");
        Verifier(Enseignant.NiveauImpose == 0 && !Enseignant.DefiPropose("co2") && Enseignant.Elements == 1 && Defis.DefisDe(0).Length == 6,
            $"réglages : niveau Collège imposé, défi CO₂ retiré ({Defis.DefisDe(0).Length} défis), éléments du collège");
        // On ne peut pas retirer tous les défis d'un niveau
        foreach (var d in Defis.Niveaux[0].defis.Where(x => x.id != "co2")) Enseignant.BasculerDefi(d.id);
        Verifier(Defis.DefisDe(0).Length == 1, $"il reste au moins un défi au Collège ({Defis.DefisDe(0).Length})");
        foreach (var d in Defis.Niveaux[0].defis.Where(x => x.id != "co2" && !Enseignant.DefiPropose(x.id))) Enseignant.BasculerDefi(d.id);
        Presser("FermerEnseignant"); yield return 0.5f;
        {
            var dCollege = GameObject.Find("Niveau_college")?.GetComponentInChildren<TMPro.TextMeshPro>();
            Verifier(!Enseignant.Ouvert && Defis.ChoixOuvert && dCollege != null && GameObject.Find("Niveau_lycee") == null &&
                     Plat(dCollege.text).Contains("10/18") && Plat(dCollege.text).Contains("6 défis") && Plat(dCollege.text).Contains("enseignant"),
                $"Fermer : choix du niveau avec le seul Collège, sans CO₂ (« {Plat(dCollege?.text ?? "?")} »)");
            var dChoix = GameObject.Find("ChoixNiveauDefis");
            if (dChoix != null) Apercu("defis_niveau_impose", dChoix.transform.position, 0f);
        }
        Presser("Niveau_college"); yield return 0.5f;
        Verifier(Defis.Actif && Defis.TexteBanniere.Contains("Défi 2/6"), $"le niveau imposé démarre : « {Plat(Defis.TexteBanniere)} »");

        // Effacer les scores depuis le panneau enseignant (confirmation)
        menu.OnQuitterClicked(); yield return 0.3f;
        menu.OnDefisClicked(); yield return 0.5f;
        Presser("BoutonEnseignant"); yield return 0.4f;
        foreach (char ch in "1234") Enseignant.Taper(ch);
        yield return 0.3f;
        Presser("EffacerScoresEnseignant"); yield return 0.4f;
        Verifier(Defis.EtoilesNiveau(0) == 10, "Effacer les scores : un premier appui demande confirmation");
        Presser("EffacerScoresEnseignant"); yield return 0.4f;
        Verifier(Defis.EtoilesNiveau(0) == 0 && Defis.EtoilesNiveau(1) == 0 && Enseignant.Message.Contains("effacés"), "second appui : scores effacés");

        // Changer le code
        Presser("ChangerCode"); yield return 0.4f;
        foreach (char ch in "4321") Enseignant.Taper(ch);
        yield return 0.3f;
        Verifier(Enseignant.Code == "4321" && Enseignant.Deverrouille, "nouveau code enregistré");
        Presser("FermerEnseignant"); yield return 0.4f;
        menu.OnQuitterClicked(); yield return 0.5f;
        Verifier(!Defis.Ouvert && !Enseignant.Ouvert && !GameObject.Find("ChoixNiveauDefis"), "Quitter : choix du niveau et panneau enseignant fermés");

        // Éléments du collège : en visualisation, le krypton est refusé, l'oxygène accepté
        menu.OnVisualiserAtomeClicked(); yield return 0.3f;
        cases.First(c => ElementsChimiques.Trouver(c.elementName)?.Symbole == "Kr").SelectElementFromTable();
        yield return 0.5f;
        Verifier(am.GetActiveAtomCount() == 0 && Enseignant.TexteAvis != null && Plat(Enseignant.TexteAvis).Contains("pas au programme"),
            $"visualisation : Kr refusé (« {Plat(Enseignant.TexteAvis ?? "")} »)");
        Apercu("enseignant_element_refuse", cases.First(c => ElementsChimiques.Trouver(c.elementName)?.Symbole == "Kr").transform.position, 1.5f);
        Cliquer(cases, "Oxygen"); yield return 0.8f;
        Verifier(am.GetActiveAtomCount() == 1, "visualisation : O accepté");
        menu.OnQuitterClicked(); yield return 0.5f;
        menu.OnLiaisonCovalenteClicked(); yield return 0.6f;
        {
            var dClign = Clignotent(cases);
            var dHors = dClign.Where(sy => !Enseignant.ElementAutorise(sy)).ToList();
            Verifier(dClign.Count > 0 && dHors.Count == 0 && dClign.Contains("C") && !dClign.Contains("Br"),
                $"liaison covalente : seules les cases du collège clignotent ({string.Join(" ", dClign)})");
        }
        menu.OnQuitterClicked(); yield return 0.5f;
        Enseignant.ToutRemettre();

        // ================= 6 ter. Fiches : plus de bouton « Écouter » (pas de synthèse vocale sur le Quest)
        log.AppendLine("\n-- 6 ter. Fiches sans lecture à voix haute");
        menu.OnLiaisonCovalenteClicked(); yield return 0.3f;
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen");
        yield return 1.2f;
        a = am.GetActiveAtoms();
        Tenir(a[1], Pres(a[0], a[1], 0.45f)); yield return 1.5f; Lacher(a[1]);
        Verifier(ExplicationLiaison.Racine != null && ExplicationLiaison.Racine.Find("Ecouter") == null, "fiche d'explication sans bouton « Écouter »");
        menu.OnQuitterClicked(); yield return 0.5f;
        menu.OnVisualiserAtomeClicked(); yield return 0.3f;
        Cliquer(cases, "Oxygen"); yield return 1f;
        {
            var fiche = GameObject.Find("FicheElement");
            Verifier(fiche != null && fiche.transform.Find("Ecouter") == null, "fiche d'un élément sans bouton « Écouter »");
        }
        menu.OnQuitterClicked(); yield return 0.5f;
        Defis.EffacerScores();

        // ================= 7. Tutoriel de prise en main
        log.AppendLine("\n-- 7. Tutoriel de prise en main");
        Enseignant.ToutRemettre();
        Tutoriel.Fait = false;
        {
            bool premiere = Tutoriel.ALancerAuDemarrage;
            Enseignant.TutorielAuLancement = 2; bool jamais = !Tutoriel.ALancerAuDemarrage;
            Enseignant.TutorielAuLancement = 0; Tutoriel.Fait = true; bool dejaFait = !Tutoriel.ALancerAuDemarrage;
            Enseignant.TutorielAuLancement = 1; bool toujours = Tutoriel.ALancerAuDemarrage;
            Verifier(premiere && jamais && dejaFait && toujours, "lancement automatique : la 1re fois, puis plus ; « jamais » et « à chaque lancement » respectés");
            Enseignant.ToutRemettre();
            Tutoriel.Fait = false;
        }
        {
            var mainMenu = Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == "MainMenu" && g.scene.IsValid());
            if (!mainMenu.activeSelf) menu.ToggleMenuVisibility();
            yield return 0.4f;
            var bTuto = mainMenu.transform.Find("Tutoriel");
            var quitterMenu = mainMenu.transform.Find("Quitter");
            var defisMenu = mainMenu.transform.Find("Défis");
            Verifier(bTuto != null && quitterMenu != null && defisMenu != null && bTuto.position.y < defisMenu.position.y && quitterMenu.position.y < bTuto.position.y,
                "bouton « Tutoriel » dans le menu, entre « Défis » et « Quitter »");
            Apercu("menu_tutoriel", bTuto != null ? bTuto.position : mainMenu.transform.position, 0f);
            bTuto?.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>().selectEntered.Invoke(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs());
            yield return 0.6f;
            Verifier(Tutoriel.Actif && Tutoriel.Etape == 0 && !mainMenu.activeSelf && Plat(Tutoriel.Titre).Contains("Bienvenue") && Montre(Tutoriel.Panneau.gameObject),
                $"bouton « Tutoriel » : le menu se cache, panneau « {Plat(Tutoriel.Titre ?? "")} »");
            var cam = Camera.main;
            Vector3 versPanneau = Tutoriel.Panneau.position - cam.transform.position;
            Verifier(versPanneau.magnitude > 0.6f && versPanneau.magnitude < 1.1f && Vector3.Dot(versPanneau.normalized, cam.transform.forward) > 0.6f && Tutoriel.Panneau.position.y < cam.transform.position.y - 0.2f,
                $"panneau devant le joueur, sous les yeux (à {versPanneau.magnitude:0.00} m, {cam.transform.position.y - Tutoriel.Panneau.position.y:0.00} m plus bas)");
            Apercu("tutoriel_bienvenue", Tutoriel.Panneau.position, 0f);

            Presser("TutoCommencer"); yield return 1.4f;
            var cible = Tutoriel.CibleMarche;
            Verifier(Tutoriel.Etape == 1 && cible.HasValue && Montre(GameObject.Find("DisqueTutoriel")) && Tutoriel.PointeFleche.HasValue,
                $"« Commencer » : étape 1, disque vert au sol à {(cible.HasValue ? Vector3.Distance(new Vector3(cam.transform.position.x, cible.Value.y, cam.transform.position.z), cible.Value) : -1f):0.0} m, flèche au-dessus");
            if (cible.HasValue) Apercu("tutoriel_marche", cible.Value + Vector3.up * 0.6f, 0f);
            // Le joueur marche jusqu'au disque
            var cc = Object.FindObjectOfType<CharacterController>();
            Vector3 departRig = cc != null ? cc.transform.position : Vector3.zero;
            Quaternion rotRig = cc != null ? cc.transform.rotation : Quaternion.identity;
            if (cc != null && cible.HasValue)
            {
                Vector3 decalage = cam.transform.position - cc.transform.position;
                cc.enabled = false;
                cc.transform.position = new Vector3(cible.Value.x - decalage.x, cc.transform.position.y, cible.Value.z - decalage.z);
                cc.enabled = true;
            }
            yield return 1.4f;
            Verifier(Tutoriel.Etape == 2 && Plat(Tutoriel.Titre).Contains("Pivoter"), $"arrivé sur le disque : étape 2 « {Plat(Tutoriel.Titre ?? "")} »");
            // Un cran de pivot au joystick droit
            if (cc != null) cc.transform.RotateAround(cam.transform.position, Vector3.up, 30f);
            yield return 1.4f;
            Verifier(Tutoriel.Etape == 3, $"pivot de 30° : étape 3 (« {Plat(Tutoriel.Titre ?? "")} »)");
            menu.ToggleMenuVisibility(); yield return 1.4f;
            yield return 0.2f;
            Verifier(Tutoriel.Etape == 4 && mainMenu.activeSelf && Tutoriel.PointeFleche.HasValue && Montre(Tutoriel.Panneau.gameObject),
                "bouton Menu : le menu s'ouvre, étape 4, la flèche montre « Visualiser un atome », le panneau reste visible");
            if (Tutoriel.PointeFleche.HasValue) Apercu("tutoriel_menu", Tutoriel.PointeFleche.Value, 0f);
            menu.OnVisualiserAtomeClicked(); yield return 1.4f;
            yield return 0.2f;
            var caseH = cases.First(c => c.elementName == "Hydrogen").GetComponent<Renderer>();
            float dFleche = Tutoriel.PointeFleche.HasValue ? Vector3.Distance(Tutoriel.PointeFleche.Value, caseH.bounds.center) : -1f;
            Verifier(Tutoriel.Etape == 5 && dFleche > 0f && dFleche < 0.2f && Clignotent(cases).SequenceEqual(new[] { "H" }),
                $"« Visualiser un atome » : étape 5, flèche sur la case H (à {dFleche:0.00} m), seule H clignote");
            Apercu("tutoriel_case_h", caseH.bounds.center, 0f);
            Cliquer(cases, "Hydrogen"); yield return 1.4f;
            yield return 0.2f;
            var atomeTuto = am.GetActiveAtoms().LastOrDefault();
            Verifier(Tutoriel.Etape == 6 && atomeTuto != null && Tutoriel.PointeFleche.HasValue && Tutoriel.PointeFleche.Value.y > atomeTuto.transform.position.y,
                "case H visée : l'atome apparaît, étape 6, flèche au-dessus de l'atome");
            if (atomeTuto != null) Apercu("tutoriel_attraper", atomeTuto.transform.position, 0f);
            // Le menu pendant le tutoriel : l'atome est masqué, pas le panneau du tutoriel
            menu.ToggleMenuVisibility(); yield return 0.4f;
            bool pausePanneau = Montre(Tutoriel.Panneau.gameObject) && !Montre(atomeTuto);
            menu.ToggleMenuVisibility(); yield return 0.4f;
            Verifier(pausePanneau && Montre(atomeTuto) && Tutoriel.Etape == 6, "Menu pendant le tutoriel : l'atome est masqué mais le panneau du tutoriel reste ; reprise à l'étape 6");
            var vrTuto = atomeTuto != null ? atomeTuto.GetComponent<AtomeVR>() : null;
            if (vrTuto != null) vrTuto.tenuSimule = true;
            yield return 0.4f;
            bool tenuVu = Plat(Tutoriel.Corps ?? "").Contains("Tu le tiens");
            if (vrTuto != null) vrTuto.tenuSimule = false;
            yield return 1.4f;
            Verifier(tenuVu && Tutoriel.Etape == 7 && Plat(Tutoriel.Titre).Contains("Bravo") && GameObject.Find("TutoTerminer") != null,
                $"atome attrapé (« Tu le tiens ! ») puis posé : étape 7 « {Plat(Tutoriel.Titre ?? "")} »");
            Apercu("tutoriel_fin", Tutoriel.Panneau.position, 0f);
            Presser("TutoTerminer"); yield return 0.5f;
            Verifier(!Tutoriel.Actif && Tutoriel.Fait && !Tutoriel.ALancerAuDemarrage, "« Terminer » : le tutoriel se ferme et ne se relancera plus tout seul");
            if (cc != null) { cc.enabled = false; cc.transform.SetPositionAndRotation(departRig, rotRig); cc.enabled = true; }
        }
        menu.OnQuitterClicked(); yield return 0.5f;
        {
            // « Passer » : le menu revient ; « Étape suivante » après 25 s ; les défis interrompent le tutoriel
            Tutoriel.Fait = false;
            Tutoriel.Demarrer(menu); yield return 0.5f;
            Presser("TutoCommencer"); yield return 1.4f;
            bool avantDelai = !Tutoriel.BoutonSuivantVisible;
            Tutoriel.SimulerAttente(30f); yield return 0.3f;
            bool apresDelai = Tutoriel.BoutonSuivantVisible;
            Presser("TutoSuivant"); yield return 1.4f;
            Verifier(avantDelai && apresDelai && Tutoriel.Etape == 2, $"bloqué 25 s : bouton « Étape suivante », qui passe à l'étape 2 ({Tutoriel.Etape})");
            yield return 0.4f;
            Presser("TutoPasser"); yield return 0.5f;
            var mainMenu = Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == "MainMenu" && g.scene.IsValid());
            Verifier(!Tutoriel.Actif && Tutoriel.Fait && mainMenu.activeSelf, "« Passer le tutoriel » : il se ferme, ne se relancera plus, le menu réapparaît");
            Tutoriel.Demarrer(menu); yield return 0.5f;
            menu.OnDefisClicked(); yield return 0.6f;
            Verifier(!Tutoriel.Actif && Defis.ChoixOuvert, "« Défis » pendant le tutoriel : le tutoriel s'efface");
            Defis.Arreter();
        }
        menu.OnQuitterClicked(); yield return 0.5f;

        // ================= 8. Profils d'élèves
        log.AppendLine("\n-- 8. Profils d'élèves");
        Enseignant.ToutRemettre();
        Defis.EffacerScores();
        Tutoriel.Fait = true;   // l'invité a déjà vu le tutoriel
        int IdEleve(string nom) => Eleves.Liste.FirstOrDefault(e => e.nom == nom)?.id ?? -1;
        string TexteDe(string nom) => Plat(GameObject.Find(nom)?.GetComponentInChildren<TMPro.TextMeshPro>()?.text ?? "?");
        menu.OnDefisClicked(); yield return 0.5f;
        Verifier(Defis.ChoixOuvert && GameObject.Find("BoutonEleve") == null && GameObject.Find("BoutonEnseignant") != null, "sans liste d'élèves : rien ne change pour l'élève");
        Presser("BoutonEnseignant"); yield return 0.4f;
        foreach (char ch in "1234") Enseignant.Taper(ch);
        yield return 0.4f;
        Apercu("eleves_reglages", GameObject.Find("PanneauEnseignant").transform.position, 0f);
        Presser("GererEleves"); yield return 0.4f;
        Presser("AjouterEleve"); yield return 0.4f;
        Presser("ValiderNom"); yield return 0.4f;
        Verifier(Eleves.Nombre == 0 && Enseignant.Message.Contains("Écris"), $"prénom vide refusé (« {Enseignant.Message} »)");
        Presser("Lettre_L"); yield return 0.4f;
        Presser("Lettre_É"); yield return 0.4f;
        Presser("Lettre_B"); yield return 0.4f;
        Presser("CorrigerNom"); yield return 0.4f;
        Presser("Lettre_A"); yield return 0.4f;
        Verifier(Enseignant.NomSaisi == "Léa" && Enseignant.Message == "", $"clavier : L, É, B, Corriger, A donne « {Enseignant.NomSaisi} »");
        Apercu("eleves_clavier", GameObject.Find("PanneauEnseignant").transform.position, 0f);
        Presser("ValiderNom"); yield return 0.4f;
        foreach (char ch in "JEAN--MARC") Enseignant.TaperLettre(ch);
        Verifier(Enseignant.NomSaisi == "Jean-Marc", $"on enchaîne sur le prénom suivant, majuscules automatiques (« {Enseignant.NomSaisi} »)");
        Presser("ValiderNom"); yield return 0.4f;
        foreach (char ch in "LÉA") Enseignant.TaperLettre(ch);
        Presser("ValiderNom"); yield return 0.4f;
        Verifier(Eleves.Nombre == 2 && Enseignant.Message.Contains("déjà"), $"prénom en double refusé (« {Enseignant.Message} »)");
        for (int k = 0; k < 3; k++) { Presser("CorrigerNom"); yield return 0.4f; }
        foreach (char ch in "INÈS") Enseignant.TaperLettre(ch);
        Presser("ValiderNom"); yield return 0.4f;
        Presser("FinirNom"); yield return 0.4f;
        typeof(Eleves).GetField("registre", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);   // comme après un redémarrage
        Verifier(Eleves.Liste.Select(e => e.nom).SequenceEqual(new[] { "Inès", "Jean-Marc", "Léa" }), $"liste relue du casque, par ordre alphabétique : {string.Join(", ", Eleves.Liste.Select(e => e.nom))}");
        Verifier(TexteDe("Eleve_" + IdEleve("Léa")).Contains("0/21"), $"tableau de l'enseignant : « {TexteDe("Eleve_" + IdEleve("Léa"))} »");
        Presser("RetourReglages"); yield return 0.4f;
        Presser("FermerEnseignant"); yield return 0.5f;
        Verifier(ChoixEleve.Ouvert && !Defis.ChoixOuvert && GameObject.Find("ChoixEleve_" + IdEleve("Inès")) != null, "avec une liste : « Qui es-tu ? » avant le choix du niveau");
        Apercu("eleves_choix", GameObject.Find("PanneauChoixEleve").transform.position, 0f);

        // Léa : son tutoriel, puis un défi à son nom
        Presser("ChoixEleve_" + IdEleve("Léa")); yield return 0.6f;
        Verifier(Eleves.Courant == IdEleve("Léa") && Tutoriel.Actif && !ChoixEleve.Ouvert && !Defis.Ouvert, "Léa n'a jamais fait le tutoriel : il se lance pour elle, même si l'invité l'a déjà fait");
        Presser("TutoPasser"); yield return 0.5f;
        menu.OnDefisClicked(); yield return 0.5f;
        Verifier(Defis.ChoixOuvert && TexteDe("BoutonEleve").Contains("Léa"), $"Défis : plus de question, bouton « {TexteDe("BoutonEleve")} »");
        Apercu("eleves_niveaux", GameObject.Find("ChoixNiveauDefis").transform.position, 0f);
        Defis.AllerA(menu, 0, 0); yield return 0.5f;
        Verifier(Plat(Defis.TexteBanniere).Contains("Léa"), $"bannière du défi : « {Plat(Defis.TexteBanniere)} »");
        Cliquer(cases, "Hydrogen"); Cliquer(cases, "Hydrogen"); yield return 1.2f;
        a = am.GetActiveAtoms();
        Tenir(a[1], Pres(a[0], a[1], 0.45f)); yield return 1.5f; Lacher(a[1]);
        Verifier(Defis.Reussi && Defis.Etoiles("h2", IdEleve("Léa")) == 3 && Defis.Etoiles("h2", IdEleve("Inès")) == 0 && Defis.Etoiles("h2", Eleves.Invite) == 0,
            "H₂ réussi : 3 étoiles pour Léa, rien pour les autres ni pour l'invité");
        menu.OnQuitterClicked(); yield return 0.5f;

        // Le casque change de main
        menu.OnDefisClicked(); yield return 0.5f;
        Presser("BoutonEleve"); yield return 0.4f;
        Presser("ChoixEleve_" + IdEleve("Inès")); yield return 0.6f;
        Verifier(Tutoriel.Actif && Defis.EtoilesNiveau(0) == 0, "Inès prend le casque : son tutoriel, aucune étoile");
        Presser("TutoPasser"); yield return 0.5f;
        menu.OnDefisClicked(); yield return 0.5f;
        Presser("BoutonEleve"); yield return 0.4f;
        Presser("ChoixEleve_" + IdEleve("Léa")); yield return 0.6f;
        Verifier(!Tutoriel.Actif && Defis.ChoixOuvert && Defis.EtoilesNiveau(0) == 3, "Léa le reprend : pas de tutoriel, ses 3 étoiles sont là");

        // Suivi par l'enseignant
        Presser("BoutonEnseignant"); yield return 0.4f;
        foreach (char ch in "1234") Enseignant.Taper(ch);
        yield return 0.4f;
        Presser("GererEleves"); yield return 0.4f;
        int lea = IdEleve("Léa");
        Verifier(TexteDe("Eleve_" + lea).Contains("1/7") && TexteDe("Eleve_" + lea).Contains("3/21") && TexteDe("Eleve_" + IdEleve("Inès")).Contains("0/21"),
            $"tableau : « {TexteDe("Eleve_" + lea)} » / « {TexteDe("Eleve_" + IdEleve("Inès"))} »");
        Apercu("eleves_tableau", GameObject.Find("PanneauEnseignant").transform.position, 0f);
        Presser("Eleve_" + lea); yield return 0.4f;
        Verifier(TexteDe("Detail_college").Contains("3/21") && TexteDe("Detail_lycee").Split('/').Length > 10, "détail de Léa : les étoiles défi par défi");
        Apercu("eleves_detail", GameObject.Find("PanneauEnseignant").transform.position, 0f);
        Presser("RenommerEleve"); yield return 0.4f;
        foreach (char ch in " B") Enseignant.TaperLettre(ch);
        Presser("ValiderNom"); yield return 0.4f;
        Verifier(Eleves.Nom(lea) == "Léa B" && Defis.Etoiles("h2", lea) == 3, $"renommée « {Eleves.Nom(lea)} », étoiles gardées");
        Presser("EffacerScoresEleve"); yield return 0.4f;
        bool scoresGardes = Defis.Etoiles("h2", lea) == 3;
        Presser("EffacerScoresEleve"); yield return 0.4f;
        Verifier(scoresGardes && Defis.Etoiles("h2", lea) == 0, "effacer ses scores : au second appui seulement");
        Presser("SupprimerEleve"); yield return 0.4f;
        bool toujoursLa = Eleves.Nombre == 3;
        Presser("SupprimerEleve"); yield return 0.4f;
        Verifier(toujoursLa && Eleves.Nombre == 2 && !Eleves.Choisi && Eleves.Courant == Eleves.Invite, "supprimer : au second appui ; le casque redemandera qui joue");
        Verifier(Eleves.Ajouter("Léa", out _).id != lea, "une nouvelle Léa ne reprend pas le numéro de l'ancienne");

        // Liste de classe importée et résultats pour Excel (dossier d'échange séparé : le vrai n'est pas touché)
        string dossierEssai = Path.Combine(Application.temporaryCachePath, "EssaiFichiersClasse");
        FichiersClasse.PourTests(dossierEssai);
        Presser("RetourReglages"); yield return 0.4f;
        Presser("GererEleves"); yield return 0.4f;
        Presser("ImporterEleves"); yield return 0.4f;
        Verifier(Enseignant.Message.Contains("Aucune liste") && File.Exists(Path.Combine(dossierEssai, "LISEZ-MOI.txt")) && TexteDe("DossierEchange").Contains("EssaiFichiersClasse"),
            $"import sans fichier : « {Enseignant.Message} », mode d'emploi déposé dans le dossier affiché");
        byte[] Latin1(string t) => t.Select(ch => (byte)ch).ToArray();   // le « CSV (séparateur : point-virgule) » d'Excel en français
        File.WriteAllBytes(Path.Combine(dossierEssai, "Élèves 5e A.csv"), Latin1("N°;Nom;Prénom;Classe\r\n1;DUPONT;Marie-Ève;5A\r\n2;N'Diaye;Moussa;5A\r\n3;Martin;Inès;5A\r\n4;;Inès;5A\r\n\r\n"));
        Presser("ImporterEleves"); yield return 0.4f;
        var importes = new[] { "Marie-Ève DUPONT", "Moussa N'Diaye", "Inès Martin" };
        Verifier(importes.All(n => IdEleve(n) > 0) && Eleves.Nombre == 6 && Enseignant.Message.Contains("3 élèves ajoutés") && Enseignant.Message.Contains("1 déjà"),
            $"CSV d'Excel (Windows-1252, titres, numéros) : {string.Join(", ", Eleves.Liste.Select(e => e.nom))} · « {Enseignant.Message} »");
        Apercu("eleves_import", GameObject.Find("PanneauEnseignant").transform.position, 0f);
        var unicode = new List<byte> { 0xFF, 0xFE };
        unicode.AddRange(Encoding.Unicode.GetBytes("Léa\r\nJean Paul\r\n"));
        var lus16 = FichiersClasse.LireNoms(unicode.ToArray());
        var lus8 = FichiersClasse.LireNoms(Encoding.UTF8.GetBytes("Liste de la classe de 5e A\nZoé\n   \nzoé\nAna;12\nMaximilien-Alexandre De La Fontaine\n"));
        Verifier(lus16.SequenceEqual(new[] { "Léa", "Jean Paul" }) && lus8.Count == 3 && lus8[0] == "Zoé" && lus8[1] == "Ana" && lus8[2].Length <= FichiersClasse.LongueurNomMax,
            $"texte Unicode et UTF-8 : {string.Join(" | ", lus16)} / {string.Join(" | ", lus8)} (titre, doublon, numéro et ligne vide ignorés)");
        string prefixe = (string)typeof(Defis).GetField("PrefixeEtoiles", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).GetValue(null);
        PlayerPrefs.SetInt(Eleves.ClePour(prefixe + "h2", IdEleve("Moussa N'Diaye")), 2);
        Presser("ExporterResultats"); yield return 0.4f;
        var classeurs = Directory.GetFiles(dossierEssai, "resultats_*.xlsx");
        string feuilleXlsx = "";
        var parties = new List<string>();
        if (classeurs.Length == 1)
            using (var zip = System.IO.Compression.ZipFile.OpenRead(classeurs[0]))
                foreach (var entree in zip.Entries)
                    using (var lecteur = new StreamReader(entree.Open()))
                    {
                        string contenu = lecteur.ReadToEnd();
                        System.Xml.Linq.XDocument.Parse(contenu);   // XML bien formé, sinon exception
                        parties.Add(entree.FullName);
                        if (entree.FullName == "xl/worksheets/sheet1.xml") feuilleXlsx = contenu;
                    }
        string ligneMoussa = feuilleXlsx.Split(new[] { "<row " }, System.StringSplitOptions.None).FirstOrDefault(r => r.Contains(">Moussa N&apos;Diaye<")) ?? "";
        Verifier(classeurs.Length == 1 && parties.Count == 6 && Enseignant.Message.Contains(".xlsx") && Enseignant.Message.Contains("6 lignes")
                 && System.Text.RegularExpressions.Regex.Matches(feuilleXlsx, "<row ").Count == 7 && feuilleXlsx.Contains("Collège · ") && ligneMoussa.Contains("<v>2</v>"),
            $"export Excel : {Path.GetFileName(classeurs.FirstOrDefault() ?? "aucun fichier")}, {parties.Count} parties XML valides, « {Enseignant.Message} », 2 étoiles de Moussa dans sa ligne");
        foreach (string n in importes) Eleves.Supprimer(IdEleve(n));
        FichiersClasse.PourTests(null);
        Directory.Delete(dossierEssai, true);

        // Grande classe : plusieurs pages
        for (int k = 0; k < 20; k++) Eleves.Ajouter("Zoé " + (char)('A' + k), out _);
        Presser("RetourReglages"); yield return 0.4f;
        Presser("GererEleves"); yield return 0.4f;
        Presser("PageSuivante"); yield return 0.4f;
        Verifier(GameObject.Find("PagePrecedente") != null && GameObject.Find("PageSuivante") != null && GameObject.Find("Eleve_" + IdEleve("Inès")) == null, "23 élèves : tableau de l'enseignant sur 3 pages");
        Apercu("eleves_tableau_plein", GameObject.Find("PanneauEnseignant").transform.position, 0f);
        menu.OnQuitterClicked(); yield return 0.5f;

        // Au lancement de l'application
        var menuPrincipal = Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == "MainMenu" && g.scene.IsValid());
        ChoixEleve.AuLancement(menu); yield return 0.4f;
        Verifier(ChoixEleve.Ouvert && !menuPrincipal.activeSelf, "au lancement : « Qui es-tu ? », menu caché");
        Apercu("eleves_choix_plein", GameObject.Find("PanneauChoixEleve").transform.position, 0f);
        Presser("ElevesSuivants"); yield return 0.4f;
        Verifier(GameObject.Find("ChoixEleve_" + IdEleve("Zoé T")) != null && GameObject.Find("ElevesSuivants") == null, "« Suivants » : deuxième page de prénoms");
        Presser("ElevesPrecedents"); yield return 0.4f;
        Presser("ChoixEleve_" + IdEleve("Inès")); yield return 0.5f;
        Verifier(!ChoixEleve.Ouvert && !Tutoriel.Actif && menuPrincipal.activeSelf && Eleves.Courant == IdEleve("Inès"), "Inès a déjà vu le tutoriel : le menu s'affiche");
        ChoixEleve.AuLancement(menu); yield return 0.4f;
        menu.ToggleMenuVisibility(); yield return 0.4f;
        Verifier(!ChoixEleve.Ouvert && menuPrincipal.activeSelf && !menu.EnPause, "bouton Menu pendant « Qui es-tu ? » : le panneau laisse la place au menu");
        menu.OnQuitterClicked(); yield return 0.5f;
        Eleves.PourTests();
        Defis.EffacerScores();

        // ================= 5. Objets du labo attrapables
        log.AppendLine("\n-- 5. Objets du labo attrapables");
        var objets = ObjetsAttrapables.Objets.Where(o => o != null).ToList();
        Verifier(objets.Count >= 100 && objets.All(o => o.useGravity && !o.isKinematic && o.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable>() != null),
            $"{objets.Count} objets attrapables avec gravité ({string.Join(", ", objets.Select(o => System.Text.RegularExpressions.Regex.Replace(o.name, "_[0-9]+$", "")).Distinct())})");
        int collisions = objets.Sum(o => o.GetComponentsInChildren<Collider>().Length);
        Verifier(ObjetsAttrapables.ConvexesAuLancement == 0 && objets.All(o => o.GetComponentsInChildren<MeshCollider>().All(mc => mc.convex)),
            $"collisions convexes préparées dans la scène ({ObjetsAttrapables.ConvexesAuLancement} à recalculer au lancement, impossible sur le casque ; {collisions} colliders)");
        var livres = objets.Where(o => o.name.StartsWith("Livre_")).ToList();
        Verifier(livres.Count >= 34 && livres.All(l => l.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; }).size.magnitude < 0.9f),
            $"{livres.Count} livres attrapables un par un");
        var departs = objets.ToDictionary(o => o, o => o.position);
        foreach (var o in objets) o.WakeUp();   // pire cas : tout est réveillé en même temps
        yield return 4f;
        var bouges = objets.Where(o => Vector3.Distance(o.position, departs[o]) > 0.03f).ToList();
        Verifier(bouges.Count == 0, $"au repos, rien ne tombe ni ne glisse ({bouges.Count} objets déplacés de plus de 3 cm : " +
            $"{string.Join(", ", bouges.Take(10).Select(o => $"{o.name} {o.position - departs[o]}"))})");

        var chaise = objets.FirstOrDefault(o => o.name.StartsWith("Chaise_"));
        var fiole = objets.FirstOrDefault(o => o.name.StartsWith("Fiole_"));
        if (chaise != null && fiole != null)
        {
            float solChaise = chaise.position.y, tableFiole = fiole.position.y;
            chaise.transform.position += Vector3.up * 0.6f; chaise.velocity = Vector3.zero; chaise.WakeUp();
            fiole.transform.position += Vector3.up * 0.4f; fiole.velocity = Vector3.zero; fiole.WakeUp();
            Physics.SyncTransforms();
            yield return 3f;
            Verifier(Mathf.Abs(chaise.position.y - solChaise) < 0.06f && chaise.velocity.magnitude < 0.05f,
                $"chaise lâchée de 60 cm : retombe au sol (écart {chaise.position.y - solChaise:+0.00;-0.00} m)");
            Verifier(Mathf.Abs(fiole.position.y - tableFiole) < 0.06f,
                $"fiole lâchée de 40 cm : retombe sur la table sans la traverser (écart {fiole.position.y - tableFiole:+0.00;-0.00} m)");
            Apercu("objets_apres_chute", chaise.position + Vector3.up * 0.3f, 2f);
        }
        else Verifier(false, "une chaise et une fiole trouvées");
    }

    // ---------------------------------------------------------------- outils

    static ElementChimique E(string s) => ElementsChimiques.Trouver(s);

    static void VerifierMolecule(string[] symboles, string formule, string nom)
    {
        var (f, n) = FormuleChimique.Molecule(symboles.Select(E));
        Verifier(f == formule && n == nom, $"{string.Join("+", symboles)} -> {f} ({n})");
    }

    static void VerifierIonique((string s, int q)[] ions, string formule, string nom, int charge)
    {
        var r = FormuleChimique.Ionique(ions.Select(i => (E(i.s), i.q)));
        Verifier(r.formule == formule && r.nom == nom && r.charge == charge, $"{string.Join(" + ", ions.Select(i => i.s + i.q.ToString("+0;-0")))} -> {r.formule} ({r.nom}), charge {r.charge}");
    }

    static List<string> Clignotent(List<AtomClickable> cases) =>
        cases.Where(c => ElementHighlighter.Instance.IsBlinking(c)).Select(c => ElementsChimiques.Trouver(c.elementName)?.Symbole ?? c.elementName).ToList();

    static void Cliquer(List<AtomClickable> cases, string nom) => cases.First(c => c.elementName == nom).SelectElementFromTable();

    /// <summary>Au moins un rendu actif (objet visible).</summary>
    static bool Montre(GameObject g) => g != null && g.activeInHierarchy && g.GetComponentsInChildren<Renderer>().Any(r => r.enabled);

    static string Plat(string riche) => System.Text.RegularExpressions.Regex.Replace(riche, "<[^>]+>", "").Replace("\n", " / ");

    static AtomController Cov(GameObject g) => g.GetComponent<AtomController>();

    /// <summary>Formules (clés de Hill) des molécules complètes, triées.</summary>
    static List<string> Cles(CovalentBondSystem cov) => cov.Molecules.Where(CovalentBondSystem.EstComplete)
        .Select(m => FormuleChimique.CleHill(m.atoms.Where(x => x != null).Select(CovalentBondSystem.ElementDeAtome))).OrderBy(x => x).ToList();

    static bool MemesCles(List<string> cles, params string[] formules) =>
        cles.SequenceEqual(formules.Select(FormuleChimique.CleHill).OrderBy(x => x));

    /// <summary>Un atome de chaque molécule complète de cette formule.</summary>
    static List<GameObject> AtomesDe(CovalentBondSystem cov, string formule) => cov.Molecules.Where(CovalentBondSystem.EstComplete)
        .Where(m => FormuleChimique.CleHill(m.atoms.Where(x => x != null).Select(CovalentBondSystem.ElementDeAtome)) == FormuleChimique.CleHill(formule))
        .Select(m => m.atoms.First(x => x != null).gameObject).ToList();

    /// <summary>Appuie sur un bouton XR créé par le jeu (comme le rayon de la manette).</summary>
    static void Presser(string nom)
    {
        var g = GameObject.Find(nom);
        var b = g != null ? g.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRSimpleInteractable>() : null;
        if (b != null) b.selectEntered.Invoke(new UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs());
        else log.AppendLine($"   (bouton « {nom} » introuvable)");
    }

    static float EcartMin(List<GameObject> atomes)
    {
        float m = float.MaxValue;
        for (int i = 0; i < atomes.Count; i++)
            for (int j = i + 1; j < atomes.Count; j++)
                m = Mathf.Min(m, Vector3.Distance(atomes[i].transform.position, atomes[j].transform.position));
        return m;
    }
    static IonAtomController Ion(GameObject g) => g.GetComponent<IonAtomController>();

    static Vector3 Pres(GameObject cible, GameObject depuis, float distance)
    {
        Vector3 dir = depuis.transform.position - cible.transform.position;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector3.right;
        return cible.transform.position + dir.normalized * distance;
    }

    static void Tenir(GameObject g, Vector3 position)
    {
        g.GetComponent<Rigidbody>().isKinematic = true;
        g.transform.position = position;
        Physics.SyncTransforms();
    }

    static void Lacher(GameObject g)
    {
        var vr = g.GetComponent<AtomeVR>();
        typeof(AtomeVR).GetMethod("AuLacher", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(vr, new object[] { null });
    }

    /// <summary>Rendu vu depuis la position du joueur (yeux à 1,6 m), dans la direction de la cible.</summary>
    /// <summary>Angle horizontal et distance de la fiche d'explication, vue des yeux, par rapport à la direction d'un point.</summary>
    static string AngleFiche(Vector3 cible)
    {
        var cam = Camera.main;
        if (cam == null || ExplicationLiaison.Racine == null) return "?";
        Vector3 o = cam.transform.position, a = cible - o, b = ExplicationLiaison.Racine.position - o;
        a.y = 0f; b.y = 0f;
        return $"{Vector3.SignedAngle(a, b, Vector3.up):0}°, {b.magnitude:0.00} m, hauteur {ExplicationLiaison.Racine.position.y - o.y:+0.00;-0.00} m / yeux à {o.y:0.00} m";
    }

    static void Apercu(string nom, Vector3 cible, float recul)
    {
        Directory.CreateDirectory(DossierApercus);
        var cam = Camera.main;
        Vector3 joueur = cam != null ? cam.transform.position : Vector3.zero;
        Vector3 dir = cible - new Vector3(joueur.x, cible.y, joueur.z);
        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
        // recul 0 : vue depuis les yeux du joueur ; sinon, caméra rapprochée sur la ligne joueur -> cible
        Vector3 pos = recul > 0f ? cible - dir.normalized * recul : joueur;
        if (recul > 0f) pos.y = cible.y + 0.1f;

        // Éclairage d'appoint pour l'aperçu (en mode batch, l'éclairage ambiant de la scène n'est pas calculé)
        var ambiance = (RenderSettings.ambientMode, RenderSettings.ambientLight);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.75f);

        var go = new GameObject("__Apercu");
        var c = go.AddComponent<Camera>();
        c.fieldOfView = recul > 0f ? 60f : 75f; c.nearClipPlane = 0.02f;
        c.stereoTargetEye = StereoTargetEyeMask.None;
        var rt = new RenderTexture(1280, 720, 24);
        c.targetTexture = rt;
        go.transform.position = pos;
        go.transform.LookAt(cible);
        c.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        File.WriteAllBytes($"{DossierApercus}/{nom}.png", tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        (RenderSettings.ambientMode, RenderSettings.ambientLight) = ambiance;
    }
}
