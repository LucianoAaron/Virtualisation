using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Aperçu (lecture seule) : vue de dessus de la salle, une pièce du labo mise en évidence en rouge.</summary>
public static class ApercuMeshLabo
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var labo = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "NouveauLabo");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * 0.9f;
        var plafonds = labo.GetComponentsInChildren<Renderer>().Where(r => r.bounds.min.y > 2.3f || r.name.Contains("Beams") || r.name.Contains("HangingLamp") || r.name.Contains("VarnishedWood") || r.name.Contains("PlasterWallClean_0") && !r.name.Contains(".002")).ToList();
        foreach (var r in plafonds) r.enabled = false;
        Directory.CreateDirectory("Builds/Apercus/Objets");
        foreach (string nom in new[] { "SM_Classroom_MI_DeskAndChair_0", "SM_Classroom_MI_BookBlue_0", "SM_Classroom_MI_BookRed_0", "Drawer.001_MI_Shelf_0", "defaultobject_MI_Shelf2_0" })
        {
            var cible = labo.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == nom);
            if (cible == null) continue;
            var mats = cible.sharedMaterials;
            var rouge = new Material(Shader.Find("Universal Render Pipeline/Unlit")); rouge.color = Color.red;
            cible.sharedMaterials = mats.Select(_ => rouge).ToArray();
            var go = new GameObject("__Cam"); var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 5.2f;
            go.transform.position = new Vector3(0.44f, 10f, 0.75f); go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var rt = new RenderTexture(1600, 1000, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); tex.Apply();
            File.WriteAllBytes($"Builds/Apercus/Objets/dessus_{nom}.png", tex.EncodeToPNG());
            RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
            cible.sharedMaterials = mats;
            var mf = cible.GetComponent<MeshFilter>();
            Debug.Log($"[ApercuMesh] {nom} : {mf.sharedMesh.vertexCount} sommets, {mf.sharedMesh.subMeshCount} sous-meshes, bornes {cible.bounds.center:F2} {cible.bounds.size:F2}");
        }
    }
}
