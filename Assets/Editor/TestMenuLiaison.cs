using System.Collections;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Test en mode Play du menu : le rayon de la manette droite sélectionne les boutons par le vrai chemin XR
/// (XRInteractionManager.SelectEnter), puis on suit l'état des menus image par image.
/// </summary>
[InitializeOnLoad]
public static class TestMenuLiaison
{
    const string Cle = "VirtualChimie.TestMenuLiaison";
    static readonly StringBuilder log = new StringBuilder("[TestMenu]\n");
    static IEnumerator scenario;
    static int echecs;

    static TestMenuLiaison()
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
        Application.logMessageReceived += (m, p, t) => { if (t == LogType.Exception || t == LogType.Error) log.AppendLine("   ERREUR JEU : " + m.Split('\n')[0]); };
        scenario = Scenario();
        EditorApplication.update += Avancer;
    }

    static int attente;
    static void Avancer()
    {
        if (attente-- > 0) return;
        bool suite;
        try { suite = scenario.MoveNext(); } catch (System.Exception ex) { log.AppendLine("EXCEPTION " + ex); echecs++; suite = false; }
        if (suite) { attente = scenario.Current is int n ? n : 0; return; }
        EditorApplication.update -= Avancer;
        SessionState.EraseBool(Cle);
        log.AppendLine($"RÉSULTAT : {echecs} échec(s)");
        Debug.Log(log.ToString());
        EditorApplication.Exit(echecs == 0 ? 0 : 1);
    }

    static GameObject Racine(string nom) =>
        Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == nom && g.scene.IsValid() && g.transform.parent == null);

    static void Etat(string quand)
    {
        var mm = MenuManager.Instance;
        log.AppendLine($"  {quand,-38} MainMenu={Racine("MainMenu").activeSelf} SubMenu={Racine("SubMenu").activeSelf} mode={mm.GetCurrentMode()}");
    }

    static IEnumerator Scenario()
    {
        Eleves.PourTests();
        yield return 200;   // laisser démarrer la scène (~ quelques secondes en mode batch)
        var gestionnaire = Object.FindObjectOfType<XRInteractionManager>();
        var rayon = Resources.FindObjectsOfTypeAll<XRRayInteractor>().First(r => r.gameObject.scene.IsValid() && r.name == "Ray Interactor" && r.transform.parent.name == "Right Controller");
        // Sans casque, le gestionnaire de modalité laisse la manette éteinte : on l'allume comme quand le Quest la suit
        var modalite = Object.FindObjectOfType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>();
        if (modalite != null) modalite.enabled = false;
        for (var t = rayon.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
        yield return 5;
        log.AppendLine($"  rayon manette droite actif={rayon.isActiveAndEnabled}");
        XRSimpleInteractable Bouton(string nom) => Resources.FindObjectsOfTypeAll<XRSimpleInteractable>().First(b => b.name == nom && b.gameObject.scene.IsValid());
        Etat("au démarrage");
        {
            // Aperçu du menu principal (4 boutons) vu de la place du joueur
            var rig = Object.FindObjectsOfType<Transform>().First(t => t.name.StartsWith("XR Origin"));
            var menuP = Racine("MainMenu");
            var cible = menuP.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith("Cadre")).bounds.center;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white * 0.75f;
            var go = new GameObject("__Cam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 8f; cam.stereoTargetEye = StereoTargetEyeMask.None;
            go.transform.position = rig.position + Vector3.up * 1.6f; go.transform.LookAt(menuP.transform.Find("Défis") != null ? menuP.transform.Find("Défis").position : cible);
            var rt = new RenderTexture(960, 720, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(960, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); tex.Apply();
            System.IO.Directory.CreateDirectory("Builds/Apercus/Menus");
            System.IO.File.WriteAllBytes("Builds/Apercus/Menus/menu_4_boutons.png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
            var defis = menuP.transform.Find("Défis");
            log.AppendLine($"  bouton Défis : {(defis != null ? "présent" : "ABSENT")}");
            if (defis == null) echecs++;
        }

        foreach (string nom in new[] { "Réaliser liaison", "Visualiser atome" })
        {
            // Partir du menu principal affiché, comme le joueur
            if (!Racine("MainMenu").activeSelf) { MenuManager.Instance.ToggleMenuVisibility(); yield return 5; }
            Etat($"avant « {nom} »");
            var b = Bouton(nom);
            log.AppendLine($"  bouton actif={b.isActiveAndEnabled}, sélectionnable par le rayon={b.IsSelectableBy(rayon)}");
            gestionnaire.SelectEnter((IXRSelectInteractor)rayon, b);
            for (int i = 1; i <= 4; i++) { yield return 1; Etat($"  image {i} après « {nom} »"); }
            if (rayon.hasSelection) gestionnaire.SelectExit((IXRSelectInteractor)rayon, rayon.firstInteractableSelected);
            yield return 30;
            Etat($"  0,5 s après « {nom} »");
            if (nom == "Réaliser liaison" && !Racine("SubMenu").activeSelf) { echecs++; log.AppendLine("  ÉCHEC : le sous-menu n'est pas affiché"); }
            MenuManager.Instance.OnQuitterClicked();
            yield return 5;
        }

        // ---- Réactions : par le bouton du menu principal
        {
            if (!Racine("MainMenu").activeSelf) { MenuManager.Instance.ToggleMenuVisibility(); yield return 5; }
            Etat("avant « Réactions »");
            gestionnaire.SelectEnter((IXRSelectInteractor)rayon, Bouton("Réactions"));
            yield return 2;
            if (rayon.hasSelection) gestionnaire.SelectExit((IXRSelectInteractor)rayon, rayon.firstInteractableSelected);
            yield return 30;
            Etat($"  0,5 s après « Réactions » (type {MenuManager.Instance.GetCurrentBondType()})");
            if (MenuManager.Instance.GetCurrentBondType() != MenuManager.EBondType.Reaction || !ReactionsChimiques.ModeActif ||
                Racine("SubMenu").activeSelf || Racine("MainMenu").activeSelf)
            { echecs++; log.AppendLine("  ÉCHEC : le bouton Réactions doit lancer le mode Réactions et fermer les menus"); }
            MenuManager.Instance.OnQuitterClicked();
            yield return 5;
        }

        // ---- Défis : par le bouton, en partant du menu principal, puis après être passé par le sous-menu
        foreach (string chemin in new[] { "menu principal", "après le sous-menu" })
        {
            if (!Racine("MainMenu").activeSelf) { MenuManager.Instance.ToggleMenuVisibility(); yield return 5; }
            if (chemin == "après le sous-menu")
            {
                gestionnaire.SelectEnter((IXRSelectInteractor)rayon, Bouton("Réaliser liaison"));
                yield return 3;
                if (rayon.hasSelection) gestionnaire.SelectExit((IXRSelectInteractor)rayon, rayon.firstInteractableSelected);
                Etat("  sous-menu ouvert");
                MenuManager.Instance.ToggleMenuVisibility(); yield return 3;   // Menu : referme
                Etat("  Menu (referme)");
                MenuManager.Instance.ToggleMenuVisibility(); yield return 3;   // Menu : rouvre le menu principal
            }
            Etat($"avant « Défis » ({chemin})");
            gestionnaire.SelectEnter((IXRSelectInteractor)rayon, Bouton("Défis"));
            for (int i = 1; i <= 3; i++) { yield return 1; Etat($"  image {i} après « Défis »"); }
            if (rayon.hasSelection) gestionnaire.SelectExit((IXRSelectInteractor)rayon, rayon.firstInteractableSelected);
            yield return 60;
            Etat($"  1 s après « Défis » (choix du niveau={Defis.ChoixOuvert})");
            if (!Defis.ChoixOuvert) { echecs++; log.AppendLine("  ÉCHEC : « Défis » doit ouvrir le choix du niveau"); }
            if (Racine("SubMenu").activeSelf || Racine("MainMenu").activeSelf) { echecs++; log.AppendLine("  ÉCHEC : un menu reste affiché pendant le choix du niveau"); }
            Defis.ChoisirNiveau(0); yield return 30;
            Etat($"  niveau Collège choisi (défi actif={Defis.Actif})");
            if (!Defis.Actif) { echecs++; log.AppendLine("  ÉCHEC : le niveau choisi doit lancer un défi"); }
            // Pause pendant le défi puis reprise par Défis
            MenuManager.Instance.ToggleMenuVisibility(); yield return 3;
            Etat("  pause pendant le défi");
            gestionnaire.SelectEnter((IXRSelectInteractor)rayon, Bouton("Défis"));
            yield return 3;
            if (rayon.hasSelection) gestionnaire.SelectExit((IXRSelectInteractor)rayon, rayon.firstInteractableSelected);
            yield return 30;
            Etat("  reprise du défi");
            if (Racine("SubMenu").activeSelf || Racine("MainMenu").activeSelf) { echecs++; log.AppendLine("  ÉCHEC : un menu reste affiché après la reprise"); }
            MenuManager.Instance.OnQuitterClicked();
            yield return 5;
        }

        // ---- Cas du casque : deux rayons de la même main sélectionnent deux boutons dans la même image
        var rayonMain = Resources.FindObjectsOfTypeAll<XRRayInteractor>().FirstOrDefault(r => r.gameObject.scene.IsValid() && r.name == "Ray Interactor" && r.transform.parent.name == "Right Hand");
        if (rayonMain != null)
        {
            for (var t = rayonMain.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            yield return 5;
            foreach (bool mainDabord in new[] { false, true })
            {
                if (!Racine("MainMenu").activeSelf) { MenuManager.Instance.ToggleMenuVisibility(); yield return 5; }
                Etat($"avant double sélection ({(mainDabord ? "rayon main puis manette" : "manette puis rayon main")})");
                if (mainDabord) gestionnaire.SelectEnter((IXRSelectInteractor)rayonMain, Bouton("Réaliser liaison"));
                gestionnaire.SelectEnter((IXRSelectInteractor)rayon, Bouton("Défis"));
                if (!mainDabord) gestionnaire.SelectEnter((IXRSelectInteractor)rayonMain, Bouton("Réaliser liaison"));
                yield return 1;
                foreach (var r in new XRRayInteractor[] { rayon, rayonMain })
                    if (r.hasSelection) gestionnaire.SelectExit((IXRSelectInteractor)r, r.firstInteractableSelected);
                yield return 30;
                Etat($"  après la double sélection (choix du niveau={Defis.ChoixOuvert})");
                if (!Defis.ChoixOuvert || Racine("SubMenu").activeSelf || Racine("MainMenu").activeSelf)
                { echecs++; log.AppendLine("  ÉCHEC : le choix du niveau doit s'ouvrir et aucun menu ne doit rester affiché"); }
                MenuManager.Instance.OnQuitterClicked();
                yield return 5;
            }
        }
        else log.AppendLine("  (pas de rayon de main dans la scène : cas non testé)");
    }
}
