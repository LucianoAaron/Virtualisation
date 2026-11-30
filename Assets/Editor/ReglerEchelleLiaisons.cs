using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Met les systèmes de liaison à l'échelle des atomes VR (~25 cm de diamètre) dans la scène principale.
/// Les valeurs d'origine de l'IonBondSystem (attraction à 4 m, électron de 20 cm montant à 2 m…)
/// étaient prévues pour des atomes de plusieurs mètres.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod ReglerEchelleLiaisons.Lancer -logFile echelle.log
/// </summary>
public static class ReglerEchelleLiaisons
{
    [MenuItem("Virtual Chimie/Mettre les liaisons à l'échelle VR")]
    public static void Lancer()
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var log = new StringBuilder("[Echelle]\n");

        Regler<IonBondSystem>(log,
            ("distanceAttraction", 1.0f),
            ("distanceTransfertElectron", 0.5f),
            ("distanceReseauCristallin", 0.8f),
            ("espacementReseauCristallin", 0.45f),
            ("forceElectrostatique", 5f),
            ("vitesseMax", 1f),
            ("hauteurTrajectoireElectron", 0.25f),
            ("epaisseurLiaisonIonique", 0.012f),
            ("tailleNomMolecule", 0.5f),
            ("decalageVerticalNom", 0.3f));

        Regler<CovalentBondSystem>(log,
            ("epaisseurLiaison", 0.015f));

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        log.AppendLine($"Scène enregistrée : {ok}");
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static void Regler<T>(StringBuilder log, params (string champ, float valeur)[] reglages) where T : MonoBehaviour
    {
        foreach (var comp in Object.FindObjectsOfType<T>(true))
        {
            var so = new SerializedObject(comp);
            foreach (var (champ, valeur) in reglages)
            {
                var p = so.FindProperty(champ);
                if (p == null) { log.AppendLine($"{typeof(T).Name}.{champ} introuvable"); continue; }
                log.AppendLine($"{typeof(T).Name}.{champ} : {p.floatValue} -> {valeur}");
                p.floatValue = valeur;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
