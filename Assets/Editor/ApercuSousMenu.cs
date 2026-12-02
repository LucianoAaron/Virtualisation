using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Aperçu (lecture seule) : le sous-menu des liaisons vu des yeux du joueur, et ce qui pourrait le cacher.</summary>
public static class ApercuSousMenu
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        var main = racines.First(g => g.name == "MainMenu");
        var sub = racines.First(g => g.name == "SubMenu");
        var rig = racines.First(g => g.name.StartsWith("XR Origin"));
        Bounds bSub = Englober(sub);
        Debug.Log($"[ApercuSousMenu] sous-menu {bSub.center:F2} {bSub.size:F2}, menu principal {Englober(main).center:F2} {Englober(main).size:F2}");

        // Ce qui se trouve entre le joueur et le sous-menu
        Vector3 oeil = rig.transform.position + Vector3.up * 1.6f;
        foreach (var r in Object.FindObjectsOfType<Renderer>().Where(r => !r.transform.IsChildOf(sub.transform) && !r.transform.IsChildOf(main.transform)))
        {
            var b = r.bounds;
            if (b.size.sqrMagnitude == 0) continue;
            Ray rayon = new Ray(oeil, bSub.center - oeil);
            if (b.IntersectRay(rayon, out float d) && d < Vector3.Distance(oeil, bSub.center))
                Debug.Log($"[ApercuSousMenu] devant le sous-menu : {Chemin(r.transform)} à {d:0.00} m, bornes z {b.min.z:0.00}–{b.max.z:0.00}");
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * 0.75f;
        Directory.CreateDirectory("Builds/Apercus/Menus");
        foreach (var (nom, mainActif) in new[] { ("menu_principal", true), ("sous_menu", false) })
        {
            main.SetActive(mainActif); sub.SetActive(!mainActif);
            var go = new GameObject("__Cam"); var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.nearClipPlane = 0.02f;
            go.transform.position = oeil; go.transform.LookAt(bSub.center);
            var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes($"Builds/Apercus/Menus/{nom}.png", tex.EncodeToPNG());
            RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
        }
    }

    static Bounds Englober(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>(true);
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static string Chemin(Transform t) { string c = t.name; for (var x = t.parent; x != null; x = x.parent) c = x.name + "/" + c; return c; }
}
