using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Aperçus des portes et des angles de la salle, fond magenta : tout trou dans le décor apparaît en rose.
/// Mêmes cadrages que le script Blender vues_porte.py (comparaison original / Quest / Unity).
/// </summary>
public static class ApercuPortes
{
    public static void Lancer()
    {
        EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var labo = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "NouveauLabo");
        var rs = labo.GetComponentsInChildren<Renderer>();
        Bounds salle = rs.First(r => r.name == "SM_Classroom_MI_PlasterWallClean_0").bounds;
        float sol = labo.transform.position.y;
        Debug.Log($"[ApercuPortes] salle {salle.min} {salle.max}");
        // Intégrité après réexportation : chaque renderer a son mesh, chaque MeshCollider aussi
        int sansMesh = labo.GetComponentsInChildren<MeshFilter>(true).Count(f => f.sharedMesh == null);
        int collidersVides = labo.GetComponentsInChildren<MeshCollider>(true).Count(c => c.sharedMesh == null);
        int manquants = labo.GetComponentsInChildren<Transform>(true).Count(t => PrefabUtility.IsAddedGameObjectOverride(t.gameObject) == false && t.GetComponents<Component>().Any(c => c == null));
        Debug.Log($"[ApercuPortes] intégrité : {labo.GetComponentsInChildren<MeshFilter>(true).Length} meshes, {sansMesh} sans mesh, " +
                  $"{labo.GetComponentsInChildren<MeshCollider>(true).Length} MeshColliders dont {collidersVides} vides, " +
                  $"{labo.GetComponentsInChildren<BoxCollider>(true).Length} BoxColliders, {manquants} composants manquants");

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.4f, 0.4f, 0.4f);   // éclairage contrasté : le relief des moulures ressort
        var lampe = new GameObject("__Lampe").AddComponent<Light>();
        lampe.type = LightType.Directional; lampe.intensity = 1.2f; lampe.shadows = LightShadows.None;
        lampe.transform.rotation = Quaternion.Euler(35f, 60f, 0f);
        var go = new GameObject("__Cam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 58.7f; cam.nearClipPlane = 0.02f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.magenta;
        var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt;
        Directory.CreateDirectory("Builds/Apercus/Portes");

        void Vue(string nom, Vector3 cible, float recul, float h)
        {
            Vector3 d = new Vector3(salle.center.x - cible.x, 0, salle.center.z - cible.z).normalized;
            Vector3 pos = new Vector3(cible.x, sol + h, cible.z) + d * recul;
            go.transform.position = pos; go.transform.LookAt(cible);
            cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply();
            File.WriteAllBytes($"Builds/Apercus/Portes/unity_{nom}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        var portes = rs.Where(r => r.name.Contains("MI_Doors")).OrderBy(r => r.name).ToList();
        for (int i = 0; i < portes.Count; i++)
        {
            var c = portes[i].bounds.center;
            Debug.Log($"[ApercuPortes] porte{i} {portes[i].name} centre {c} taille {portes[i].bounds.size}");
            Vue($"porte{i}", new Vector3(c.x, sol + 1.2f, c.z), 2.6f, 1.6f);
        }
        var coins = new[] { (salle.min.x, salle.min.z), (salle.min.x, salle.max.z), (salle.max.x, salle.min.z), (salle.max.x, salle.max.z) };
        for (int i = 0; i < coins.Length; i++)
            Vue($"angle{i}", new Vector3(coins[i].Item1, sol + 1.8f, coins[i].Item2), 3.0f, 1.6f);

        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
    }
}
