using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Diagnostic en lecture seule des prefabs d'atomes : composants animés (Animator, Animation),
/// scripts présents et propriétés animées (positions des enfants ?).
/// </summary>
public static class DiagnosticPrefabsAtomes
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var am = Object.FindObjectOfType<AtomManager>();
        var log = new StringBuilder("[DiagPrefabs]\n");
        log.AppendLine($"{am.atomPrefabs.Length} prefabs, {am.elementNames.Length} noms");
        var scripts = new System.Collections.Generic.Dictionary<string, int>();
        for (int i = 0; i < am.atomPrefabs.Length; i++)
        {
            var p = am.atomPrefabs[i];
            if (p == null) { log.AppendLine($"{i} {am.elementNames.ElementAtOrDefault(i)} : prefab NULL"); continue; }
            foreach (var c in p.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null))
                scripts[c.GetType().Name] = scripts.TryGetValue(c.GetType().Name, out int n) ? n + 1 : 1;
            var animators = p.GetComponentsInChildren<Animator>(true);
            var animations = p.GetComponentsInChildren<Animation>(true);
            string nom = am.elementNames.ElementAtOrDefault(i);
            bool nomOk = p.GetComponent<AtomClickable>()?.elementName == nom;
            if (animators.Length + animations.Length > 0 || i < 3 || !nomOk)
            {
                log.AppendLine($"{i} {nom} -> '{p.name}' ({AssetDatabase.GetAssetPath(p)}) nomPrefab={p.GetComponent<AtomClickable>()?.elementName} animators={animators.Length} animations={animations.Length}");
                foreach (var a in animators)
                {
                    log.AppendLine($"     Animator sur '{a.name}' culling={a.cullingMode} controller={a.runtimeAnimatorController?.name} applyRootMotion={a.applyRootMotion}");
                    if (a.runtimeAnimatorController != null)
                        foreach (var clip in a.runtimeAnimatorController.animationClips.Distinct())
                            foreach (var b in AnimationUtility.GetCurveBindings(clip).Where(b => b.propertyName.Contains("Position") || b.propertyName.Contains("Scale")).GroupBy(b => b.path + "." + b.propertyName.Split('.')[0]).Take(6))
                                log.AppendLine($"        clip '{clip.name}' anime '{b.Key}'");
                }
                foreach (var a in animations)
                    log.AppendLine($"     Animation sur '{a.name}' culling={a.cullingType} clip={a.clip?.name}");
            }
        }
        log.AppendLine("Scripts dans les prefabs : " + string.Join(", ", scripts.OrderByDescending(k => k.Value).Select(k => $"{k.Key}×{k.Value}")));
        Debug.Log(log.ToString());
    }
}
