using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Place la zone d'interaction (tableau périodique, menus, point d'apparition) contre le mur
/// que le joueur voit au démarrage (+Z, en face des fenêtres), sur une portion de mur plate et dégagée.
/// Mur, sol, plafond et obstacles (fenêtres, colonnes, porte) sont mesurés par raycast sur les colliders du labo.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod PlacerZoneInteraction.Lancer -logFile placer.log
/// À lancer sur la scène telle qu'installée (le tableau encore à son ancienne place).
/// </summary>
public static class PlacerZoneInteraction
{
    const string NomLabo = "NouveauLabo";
    const string NomTableau = "Table périodique";
    static readonly string[] Suiveurs = { "MainMenu", "SubMenu", "SpawnPoint", "Proximity" };
    static readonly Vector3 DirMur = Vector3.forward;   // +Z : le mur en face du joueur au démarrage
    const float EcartMur = 0.03f;          // m entre le dos du tableau et le mur
    const float BasTableau = 0.9f;         // m au-dessus du sol
    const float MargePlafond = 0.2f;       // m sous le plafond
    const float ToleranceMur = 0.06f;      // m : écart de profondeur toléré pour un mur "plat"

    [MenuItem("Virtual Chimie/Placer le tableau et les menus face au joueur")]
    public static void Lancer()
    {
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
        var log = new StringBuilder("[Placer]\n");
        var racines = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        GameObject labo = racines.FirstOrDefault(g => g.name == NomLabo);
        GameObject tableau = racines.FirstOrDefault(g => g.name == NomTableau);
        GameObject rig = racines.FirstOrDefault(g => g.name.StartsWith("XR Origin"));
        if (labo == null || tableau == null) { Fin(log.Append("Labo ou tableau introuvable."), false); return; }

        Physics.SyncTransforms();
        Bounds salle = Englober(labo);
        Bounds bt = Englober(tableau);
        float xJoueur = rig != null ? rig.transform.position.x : salle.center.x;
        log.AppendLine($"Salle : centre={salle.center} taille={salle.size} | tableau avant : centre={bt.center} taille={bt.size}");

        // Sol et plafond au centre de la salle
        Vector3 milieu = new Vector3(salle.center.x, 2.0f, salle.center.z);
        float? ySol = Rayon(labo, milieu, Vector3.down)?.point.y;
        float? yPlafond = Rayon(labo, milieu, Vector3.up)?.point.y;
        if (ySol == null || yPlafond == null) { Fin(log.Append("Sol ou plafond introuvable, rien n'est modifié."), false); return; }

        // Taille finale du tableau
        float bas = ySol.Value + BasTableau;
        float k = Mathf.Min(1f, ((yPlafond.Value - MargePlafond) - bas) / bt.size.y);
        float largeur = bt.size.x * k, hauteur = bt.size.y * k;
        log.AppendLine($"Sol y={ySol:0.00}  plafond y={yPlafond:0.00}  -> tableau {largeur:0.00} x {hauteur:0.00} m (échelle x{k:0.00})");

        // Recherche d'une portion de mur plate et dégagée, la plus proche du joueur en X
        float zDepart = salle.center.z + salle.extents.z - 1.5f;
        var candidats = new List<(float x, float zMur, string raison)>();
        for (float x = salle.min.x + largeur / 2 + 0.3f; x <= salle.max.x - largeur / 2 - 0.3f; x += 0.25f)
        {
            var profondeurs = new List<float>(); string raison = null;
            for (float dx = -largeur / 2 - 0.1f; dx <= largeur / 2 + 0.1f && raison == null; dx += 0.25f)
                for (float y = bas; y <= bas + hauteur && raison == null; y += 0.25f)
                {
                    var h = Rayon(labo, new Vector3(x + dx, y, zDepart), DirMur, 3f);
                    if (h == null) raison = "trou";
                    else if (h.Value.collider.name.ToLower().Contains("glass")) raison = "fenêtre";
                    else profondeurs.Add(h.Value.point.z);
                }
            if (raison == null)
            {
                float med = profondeurs.OrderBy(p => p).ElementAt(profondeurs.Count / 2);
                if (profondeurs.Any(p => Mathf.Abs(p - med) > ToleranceMur)) raison = "relief (colonne, porte, panneau)";
                else { candidats.Add((x, profondeurs.Min(), null)); continue; }
            }
        }
        if (candidats.Count == 0) { Fin(log.Append("Aucune portion de mur plate et dégagée assez large : rien n'est modifié."), false); return; }
        var choix = candidats.OrderBy(c => Mathf.Abs(c.x - xJoueur)).First();
        log.AppendLine($"Portions de mur libres : {string.Join(", ", candidats.Select(c => c.x.ToString("0.00")))}  -> choix x={choix.x:0.00}, mur z={choix.zMur:0.00}");

        // Transformation rigide du groupe : demi-tour (le tableau regardait +Z, il doit regarder -Z)
        // pivot = centre de la face arrière du tableau, envoyé contre le mur
        Quaternion R = Quaternion.AngleAxis(180f, Vector3.up);
        Vector3 pivotAvant = new Vector3(bt.center.x, bt.center.y, bt.min.z);
        Vector3 pivotApres = new Vector3(choix.x, bt.center.y, choix.zMur - EcartMur);
        var groupe = new List<GameObject> { tableau };
        groupe.AddRange(Suiveurs.Select(n => racines.FirstOrDefault(r => r.name == n)).Where(g => g != null));
        foreach (var g in groupe)
        {
            Vector3 avant = g.transform.position;
            g.transform.SetPositionAndRotation(pivotApres + R * (avant - pivotAvant), R * g.transform.rotation);
            if (g != tableau) log.AppendLine($"'{g.name}' : {avant} -> {g.transform.position}");
        }

        // Mise à l'échelle du tableau autour du centre de sa face arrière, puis hauteur
        Transform t = tableau.transform;
        t.localScale *= k;
        t.position = pivotApres + (t.position - pivotApres) * k;
        Physics.SyncTransforms();
        Bounds b = Englober(tableau);
        t.position += new Vector3(0f, bas - b.min.y, (choix.zMur - EcartMur) - b.max.z);
        Physics.SyncTransforms();
        b = Englober(tableau);
        log.AppendLine($"Tableau après : centre={b.center} taille={b.size}");
        if (rig != null) log.AppendLine($"Distance joueur -> tableau : {Vector3.Distance(rig.transform.position, new Vector3(b.center.x, rig.transform.position.y, b.min.z)):0.0} m");

        EditorSceneManager.MarkSceneDirty(tableau.scene);
        bool ok = EditorSceneManager.SaveScene(tableau.scene);
        log.AppendLine($"Scène enregistrée : {ok}");
        Apercu(b, rig);
        Fin(log, ok);
    }

    static RaycastHit? Rayon(GameObject labo, Vector3 depart, Vector3 dir, float portee = 30f)
    {
        var touches = Physics.RaycastAll(depart, dir, portee)
            .Where(h => h.collider.transform.IsChildOf(labo.transform))
            .OrderBy(h => h.distance).ToArray();
        return touches.Length > 0 ? touches[0] : (RaycastHit?)null;
    }

    // Aperçus en ambiance uniforme (le mode batch ne calcule pas l'éclairage) : rien n'est enregistré
    static void Apercu(Bounds tableau, GameObject rig)
    {
        var ambiance = (RenderSettings.ambientMode, RenderSettings.ambientLight);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.75f);
        Directory.CreateDirectory("Builds/Apercus");
        var go = new GameObject("__ApercuCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        Vector3 tete = rig != null ? rig.transform.position + Vector3.up * 0.7f : tableau.center - Vector3.forward * 4f;
        var vues = new (string nom, Vector3 pos, Vector3 cible)[]
        {
            ("tableau_face", new Vector3(tableau.center.x, 1.6f, tableau.min.z - 3.5f), tableau.center),
            ("tableau_biais", new Vector3(tableau.center.x - 4f, 1.6f, tableau.min.z - 4.5f), tableau.center),
            ("joueur_depart", tete, tete + Vector3.forward),
        };
        foreach (var (nom, pos, cible) in vues)
        {
            go.transform.position = pos;
            go.transform.LookAt(cible);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"Builds/Apercus/{nom}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        (RenderSettings.ambientMode, RenderSettings.ambientLight) = ambiance;
    }

    static Bounds Englober(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void Fin(StringBuilder log, bool ok)
    {
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
