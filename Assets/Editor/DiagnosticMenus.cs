using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Diagnostic en lecture seule des menus 3D : boutons, colliders, événements branchés.</summary>
public static class DiagnosticMenus
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var log = new StringBuilder("[DiagMenus]\n");
        foreach (string racine in new[] { "MainMenu", "SubMenu" })
        {
            var menu = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == racine);
            if (menu == null) { log.AppendLine($"{racine} introuvable"); continue; }
            log.AppendLine($"=== {racine} actif={menu.activeSelf} pos={menu.transform.position} rot={menu.transform.eulerAngles}");
            foreach (var t in menu.GetComponentsInChildren<Transform>(true))
            {
                var comps = t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).ToList();
                var col = t.GetComponent<Collider>();
                var rend = t.GetComponent<Renderer>();
                if (rend != null) log.AppendLine($"    rendu {t.name} : {rend.bounds.center:F3} taille {rend.bounds.size:F3}" +
                    (col is BoxCollider bc ? $" | box locale centre={bc.center:F3} taille={bc.size:F3} échelle={t.lossyScale:F3} rot={t.eulerAngles:F0}" : ""));
                log.AppendLine($"  {Chemin(t, menu.transform)} actif={t.gameObject.activeSelf} comps={string.Join(",", comps)}" +
                               (col != null ? $" collider={col.GetType().Name} bornes={col.bounds.center:F2}/{col.bounds.size:F2} enabled={col.enabled}" : ""));
                foreach (var c in t.GetComponents<MonoBehaviour>().Where(c => c != null))
                {
                    var so = new SerializedObject(c);
                    var it = so.GetIterator();
                    while (it.NextVisible(true))
                    {
                        if (it.propertyType != SerializedPropertyType.Generic || !it.type.Contains("Event")) continue;
                        var appels = it.FindPropertyRelative("m_PersistentCalls.m_Calls");
                        if (appels == null || appels.arraySize == 0) continue;
                        for (int i = 0; i < appels.arraySize; i++)
                        {
                            var a = appels.GetArrayElementAtIndex(i);
                            log.AppendLine($"      {c.GetType().Name}.{it.propertyPath} -> {a.FindPropertyRelative("m_Target").objectReferenceValue?.name}." +
                                           $"{a.FindPropertyRelative("m_MethodName").stringValue} (état {a.FindPropertyRelative("m_CallState").intValue})");
                        }
                    }
                    if (c is MenuButton mb) log.AppendLine($"      MenuButton type={mb.buttonType}");
                }
            }
        }
        foreach (var mm in Object.FindObjectsOfType<MenuManager>(true))
            log.AppendLine($"MenuManager sur '{mm.name}' : menuRoot={(mm.menuRoot != null ? Chemin(mm.menuRoot.transform, mm.menuRoot.transform.root) : "null")} " +
                           $"liaisonSubMenu={(mm.liaisonSubMenu != null ? Chemin(mm.liaisonSubMenu.transform, mm.liaisonSubMenu.transform.root) : "null")}");
        foreach (var mb in Object.FindObjectsOfType<MenuButton>(true)) log.AppendLine($"MenuButton sur {mb.name} type={mb.buttonType}");
        foreach (var it in Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.XRBaseControllerInteractor>(true))
            log.AppendLine($"Interacteur {it.GetType().Name} '{Chemin(it.transform, it.transform.root)}' manette={(it.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.XRBaseController>(true) is var ctl && ctl != null ? ctl.GetType().Name + "@" + ctl.name : "aucune")} actif={it.isActiveAndEnabled} déclenchement={it.selectActionTrigger} " +
                           $"couches={it.interactionLayers.value}" + (it is UnityEngine.XR.Interaction.Toolkit.XRRayInteractor r ? $" forceGrab={r.useForceGrab} longueur={r.maxRaycastDistance}" : ""));
        Debug.Log(log.ToString());
    }

    static string Chemin(Transform t, Transform racine)
    {
        string c = t.name;
        for (var x = t.parent; x != null && x != racine.parent; x = x.parent) c = x.name + "/" + c;
        return c;
    }
}
