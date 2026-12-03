using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Nettoyage de la scène principale :
///  - interacteurs XR parasites (sans manette ni commande) sur les racines des mains et sur deux cases du tableau ;
///  - scripts manquants ;
///  - composants de l'ancien système d'associations (ElementAssociationManager, ChemicalReactionManager) ;
///  - ancien labo « Mon_labo » (désactivé, mais embarqué dans l'APK) archivé en prefab dans Assets/Archives.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod NettoyageScene.Lancer -logFile nettoyage.log
/// </summary>
public static class NettoyageScene
{
    [MenuItem("Virtual Chimie/Nettoyer la scène (interacteurs parasites, scripts manquants, ancien labo)")]
    public static void Lancer()
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var scene = EditorSceneManager.GetActiveScene();
        var log = new StringBuilder("[NettoyageScene]\n");
        string Chemin(Transform t) { string c = t.name; for (var x = t.parent; x != null; x = x.parent) c = x.name + "/" + c; return c; }

        // 1. Interacteurs sans manette ni suivi : rayons ou prises qui ne peuvent rien sélectionner
        //    (les interacteurs « Poke » des mains, eux, fonctionnent sans manette : on les garde)
        foreach (var i in Object.FindObjectsOfType<XRBaseControllerInteractor>(true).ToList())
        {
            if (i.GetComponentInParent<XRBaseController>(true) != null) continue;
            string chemin = Chemin(i.transform);
            // Retirer aussi l'interacteur des groupes d'interaction qui le référencent
            foreach (var g in Object.FindObjectsOfType<XRInteractionGroup>(true))
            {
                var so = new SerializedObject(g);
                var membres = so.FindProperty("m_StartingGroupMembers");
                if (membres == null) continue;
                for (int k = membres.arraySize - 1; k >= 0; k--)
                    if (membres.GetArrayElementAtIndex(k).objectReferenceValue == i)
                    {
                        membres.DeleteArrayElementAtIndex(k);
                        if (k < membres.arraySize && membres.GetArrayElementAtIndex(k).objectReferenceValue == null) membres.DeleteArrayElementAtIndex(k);
                        log.AppendLine($"  retiré du groupe {Chemin(g.transform)}");
                    }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var ligne = i.GetComponent<LineRenderer>();
            Object.DestroyImmediate(i, true);
            log.AppendLine($"Interacteur parasite retiré : {chemin}");
        }

        // 2. Scripts manquants
        int manquants = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
            manquants += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        log.AppendLine($"Scripts manquants retirés : {manquants}");

        // 3. Ancien système d'associations (remplacé par ElementsChimiques / BondCompatibilityManager)
        foreach (var nom in new[] { "ElementAssociationManager", "ChemicalReactionManager" })
            foreach (var c in Object.FindObjectsOfType<MonoBehaviour>(true).Where(c => c != null && c.GetType().Name == nom).ToList())
            {
                log.AppendLine($"Composant retiré : {nom} sur {Chemin(c.transform)}");
                Object.DestroyImmediate(c, true);
            }

        // 4. Ancien labo : archivé en prefab (hors du build), retiré de la scène
        var ancien = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Mon_labo");
        if (ancien != null)
        {
            Directory.CreateDirectory("Assets/Archives");
            string chemin = "Assets/Archives/Mon_labo (ancien labo).prefab";
            bool ok;
            PrefabUtility.SaveAsPrefabAsset(ancien, chemin, out ok);
            if (ok)
            {
                Object.DestroyImmediate(ancien);
                log.AppendLine($"Ancien labo archivé dans {chemin} et retiré de la scène");
            }
            else log.AppendLine("ÉCHEC de l'archivage de Mon_labo : laissé dans la scène");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool enregistre = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        log.AppendLine($"Scène enregistrée : {enregistre}");
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(enregistre ? 0 : 1);
    }
}
