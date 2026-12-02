using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Diagnostic en lecture seule : caméras, parents et composants de suivi de tête du rig XR.</summary>
public static class DiagnosticCamera
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var log = new StringBuilder("[DiagCam]\n");
        foreach (var c in Resources.FindObjectsOfTypeAll<Camera>().Where(c => c.gameObject.scene.IsValid()))
        {
            log.AppendLine($"Caméra '{c.name}' tag={c.tag} actif={c.gameObject.activeInHierarchy} enabled={c.enabled} pos={c.transform.position} target={c.stereoTargetEye}");
            for (var t = c.transform; t != null; t = t.parent)
                log.AppendLine($"   {t.name} local={t.localPosition} rot={t.localEulerAngles} comps={string.Join(",", t.GetComponents<Component>().Select(x => x == null ? "MANQUANT" : x.GetType().Name))}");
        }
        foreach (var o in Object.FindObjectsOfType<MonoBehaviour>().Where(m => m != null && m.GetType().Name == "XROrigin"))
        {
            var so = new SerializedObject(o);
            log.AppendLine($"XROrigin sur '{o.name}' : Camera={so.FindProperty("m_Camera")?.objectReferenceValue?.name} Offset={so.FindProperty("m_CameraFloorOffsetObject")?.objectReferenceValue?.name} " +
                           $"mode={so.FindProperty("m_RequestedTrackingOriginMode")?.enumNames.ElementAtOrDefault(so.FindProperty("m_RequestedTrackingOriginMode").enumValueIndex)} yOffset={so.FindProperty("m_CameraYOffset")?.floatValue}");
        }
        Debug.Log(log.ToString());
    }
}
