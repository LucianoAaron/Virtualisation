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
    }
}
