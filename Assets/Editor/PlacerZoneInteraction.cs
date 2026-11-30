using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Fixe le tableau périodique sur le mur face au joueur (+Z), juste à droite de la carte du monde,
/// et recentre sur lui les menus, le point d'apparition et la zone Proximity.
/// Fonctionne quelle que soit la position actuelle du tableau (il doit déjà regarder vers -Z).
/// Après l'enregistrement, la scène est rouverte pour vérifier que la position a bien été sauvée.
///   Unity.exe -batchmode -quit -projectPath "..." -executeMethod PlacerZoneInteraction.Lancer -logFile placer.log
/// </summary>
public static class PlacerZoneInteraction
{
    const string NomLabo = "NouveauLabo";
    const string NomTableau = "Table périodique";
    static readonly string[] Suiveurs = { "MainMenu", "SubMenu", "SpawnPoint", "Proximity" };
    const float LargeurTableau = 2.8f;    // m : largeur visée du tableau (la carte fait 2,07 m)
    const float EcartCarte = 0.20f;       // m entre le bord droit de la carte et le tableau
    const float EcartMur = 0.03f;         // m entre le dos du tableau et le mur
    const float BasTableau = 0.9f;        // m au-dessus du sol
    const float MargePlafond = 0.2f;      // m sous le plafond
    const float Tolerance = 0.02f;        // m : écart accepté à la vérification

    [MenuItem("Virtual Chimie/Fixer le tableau à côté de la carte")]
    public static void Lancer()
    {
        string chemin = EditorBuildSettings.scenes.First(s => s.enabled).path;
        if (Application.isBatchMode) EditorSceneManager.OpenScene(chemin);
        var log = new StringBuilder("[Placer]\n");
        bool ok = Placer(log, out Vector3 cible);
        if (ok)
        {
            ok = EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            log.AppendLine($"Scène enregistrée : {ok}");
        }
        if (ok && Application.isBatchMode)
        {
            // Vérification sur la scène relue depuis le disque
            EditorSceneManager.OpenScene(chemin);
            Bounds b = Englober(Racine(NomTableau));
            float ecart = Vector3.Distance(b.center, cible);
            ok = ecart < Tolerance;
            log.AppendLine($"Vérification après réouverture : centre du tableau {b.center}, écart à la cible {ecart * 100:0.0} cm -> {(ok ? "OK" : "ÉCHEC")}");
            foreach (string nom in Suiveurs)
            {
                var g = Racine(nom);
                if (g != null) log.AppendLine($"   '{nom}' relu à {g.transform.position}");
            }
            if (ok) Apercus(b);
        }
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Placer(StringBuilder log, out Vector3 cible)
    {
        cible = Vector3.zero;
        GameObject labo = Racine(NomLabo), tableau = Racine(NomTableau);
        if (labo == null || tableau == null) { log.AppendLine("Labo ou tableau introuvable."); return false; }
        Physics.SyncTransforms();
        Bounds salle = Englober(labo);
        Bounds bt = Englober(tableau);
        log.AppendLine($"Tableau actuel : centre={bt.center} taille={bt.size}");

        // Sol, plafond et mur +Z
        Vector3 milieu = new Vector3(salle.center.x, 2f, salle.center.z);
        var sol = Rayon(labo, milieu, Vector3.down);
        var plafond = Rayon(labo, milieu, Vector3.up);
        if (sol == null || plafond == null) { log.AppendLine("Sol ou plafond introuvable."); return false; }

        // La carte : panneau plat collé au mur +Z, de taille "affiche"
        float zMurApprox = salle.max.z;
        var candidats = labo.GetComponentsInChildren<Renderer>()
            .Where(r => r.bounds.size.z < 0.12f && r.bounds.max.z > zMurApprox - 0.8f
                        && r.bounds.size.x > 1.2f && r.bounds.size.x < 3.5f
                        && r.bounds.size.y > 0.8f && r.bounds.size.y < 2.2f
                        && r.bounds.center.y > 1.2f && r.bounds.center.y < 3f)
            .OrderByDescending(r => r.bounds.size.x * r.bounds.size.y).ToList();
        foreach (var c in candidats)
            log.AppendLine($"   panneau mural : '{c.name}' centre={c.bounds.center} taille={c.bounds.size} matériau={c.sharedMaterial?.name}");
        Renderer carte = candidats.FirstOrDefault(c => EstCarte(c)) ?? candidats.FirstOrDefault();
        if (carte == null) { log.AppendLine("Carte du monde introuvable : rien n'est modifié."); return false; }
        log.AppendLine($"Carte retenue : '{carte.name}' de x={carte.bounds.min.x:0.00} à x={carte.bounds.max.x:0.00}, y={carte.bounds.min.y:0.00}–{carte.bounds.max.y:0.00}");

        // Taille : largeur cible, sans dépasser la hauteur disponible sous le plafond.
        // Facteur relatif à la taille actuelle : relancer le script ne réduit pas une 2e fois.
        Transform t = tableau.transform;
        Bounds tableauAvant = bt;
        float hauteurMax = (plafond.Value.point.y - MargePlafond) - (sol.Value.point.y + BasTableau);
        float k = Mathf.Min(LargeurTableau / bt.size.x, hauteurMax / bt.size.y);
        if (Mathf.Abs(k - 1f) > 0.001f)
        {
            Undo.RecordObject(t, "Placer la zone d'interaction");
            t.localScale *= k;
            Physics.SyncTransforms();
            bt = Englober(tableau);
        }

        // Le tableau à droite de la carte (x croissant), centré en hauteur sur elle, dos au mur mesuré derrière lui
        float xCentre = carte.bounds.max.x + EcartCarte + bt.extents.x;
        float yCentre = Mathf.Max(carte.bounds.center.y, sol.Value.point.y + BasTableau + bt.extents.y);
        float zMur = float.MaxValue;
        for (float dx = -bt.extents.x; dx <= bt.extents.x; dx += 0.25f)
            for (float y = yCentre - bt.extents.y + 0.1f; y < yCentre + bt.extents.y; y += 0.3f)
            {
                var h = Rayon(labo, new Vector3(xCentre + dx, y, salle.center.z), Vector3.forward);
                if (h != null) zMur = Mathf.Min(zMur, h.Value.point.z);
            }
        if (zMur == float.MaxValue) { log.AppendLine("Mur introuvable derrière le tableau."); return false; }
        cible = new Vector3(xCentre, yCentre, zMur - EcartMur - bt.extents.z);

        // Déplacement (le RectTransform d'un canvas racine se sérialise via anchoredPosition3D)
        Deplacer(t, cible - bt.center);
        Physics.SyncTransforms();
        Bounds b = Englober(tableau);
        log.AppendLine($"Tableau placé : centre={b.center} taille={b.size} (mur z={zMur:0.00}, échelle x{k:0.00})");

        // Menus : même disposition relative au tableau (dans le creux du haut), à la même échelle.
        // Point d'apparition et Proximity : suivent le tableau en X, gardent leur hauteur et leur distance au mur.
        foreach (string nom in Suiveurs)
        {
            var g = Racine(nom);
            if (g == null) { log.AppendLine($"'{nom}' introuvable"); continue; }
            Vector3 avant = g.transform.position;
            if (nom.EndsWith("Menu") && Englober(g).size != Vector3.zero)
            {
                Vector3 relatif = Englober(g).center - tableauAvant.center;
                Vector3 centreVoulu = b.center + new Vector3(relatif.x * k, relatif.y * k, relatif.z);
                Undo.RecordObject(g.transform, "Placer la zone d'interaction");
                g.transform.localScale *= k;
                Physics.SyncTransforms();
                Deplacer(g.transform, centreVoulu - Englober(g).center);
            }
            else
                Deplacer(g.transform, new Vector3(b.center.x - tableauAvant.center.x, 0f, 0f));
            log.AppendLine($"'{nom}' : {avant} -> {g.transform.position} (échelle {g.transform.localScale.x:0.000})");
        }
        EditorSceneManager.MarkSceneDirty(tableau.scene);
        return true;
    }

    static bool EstCarte(Renderer r)
    {
        string n = (r.name + " " + r.sharedMaterial?.name + " " + r.sharedMaterial?.mainTexture?.name).ToLowerInvariant();
        return n.Contains("map") || n.Contains("carte") || n.Contains("world") || n.Contains("monde");
    }

    static void Deplacer(Transform t, Vector3 delta)
    {
        Undo.RecordObject(t, "Placer la zone d'interaction");
        if (t is RectTransform rt && rt.parent == null)
            rt.anchoredPosition3D += delta;     // écrit le champ sérialisé (m_AnchoredPosition + z)
        else
            t.position += delta;
        EditorUtility.SetDirty(t);
        if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
    }

    static GameObject Racine(string nom) =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == nom);

    static RaycastHit? Rayon(GameObject labo, Vector3 depart, Vector3 dir, float portee = 30f)
    {
        var touches = Physics.RaycastAll(depart, dir, portee)
            .Where(h => h.collider.transform.IsChildOf(labo.transform))
            .OrderBy(h => h.distance).ToArray();
        return touches.Length > 0 ? touches[0] : (RaycastHit?)null;
    }

    // Aperçus en ambiance uniforme (le mode batch ne calcule pas l'éclairage) : rien n'est enregistré
    static void Apercus(Bounds tableau)
    {
        var rig = Racine("XR Origin Hands (XR Rig)") ?? EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("XR Origin"));
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.75f);
        Directory.CreateDirectory("Builds/Apercus");
        var go = new GameObject("__ApercuCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        Vector3 tete = rig != null ? rig.transform.position + Vector3.up * 0.7f : tableau.center - Vector3.forward * 4f;
        var vues = new List<(string, Vector3, Vector3)>
        {
            ("tableau_face", new Vector3(tableau.center.x - 1f, 1.6f, tableau.min.z - 4.5f), tableau.center - Vector3.right * 1f),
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
    }

    static Bounds Englober(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
