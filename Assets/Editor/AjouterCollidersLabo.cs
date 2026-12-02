using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Donne un collider à chaque objet du laboratoire qui n'en a pas encore.
/// Les grands éléments (murs, sol, bureaux) ont déjà un MeshCollider (InstallerNouveauLabo) ;
/// les autres reçoivent un BoxCollider ajusté à leur mesh : léger sur Quest, suffisant pour
/// bloquer le joueur et les atomes.
/// Vérifie ensuite que le joueur n'est pas coincé au départ et que le rayon de pointage
/// atteint toujours le tableau périodique et les menus.
///   Unity.exe -batchmode -projectPath "..." -executeMethod AjouterCollidersLabo.Lancer -logFile colliders.log
/// </summary>
public static class AjouterCollidersLabo
{
    const float EpaisseurMin = 0.01f;   // m : les objets plats (feuilles, cahiers) gardent un collider utilisable

    [MenuItem("Virtual Chimie/Ajouter un collider à tous les objets du labo")]
    public static void Lancer()
    {
        string chemin = EditorBuildSettings.scenes.First(s => s.enabled).path;
        if (Application.isBatchMode) EditorSceneManager.OpenScene(chemin);
        var log = new StringBuilder("[Colliders]\n");
        var scene = EditorSceneManager.GetActiveScene();
        var labo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "NouveauLabo");
        if (labo == null) { Debug.LogError("NouveauLabo introuvable"); if (Application.isBatchMode) EditorApplication.Exit(1); return; }

        int avant = labo.GetComponentsInChildren<Collider>(true).Length, ajoutes = 0;
        foreach (var mf in labo.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<Renderer>() == null || mf.GetComponent<Collider>() != null) continue;
            Bounds b = mf.sharedMesh.bounds;                // repère local : suit rotation et échelle de l'objet
            var box = Undo.AddComponent<BoxCollider>(mf.gameObject);
            box.center = b.center;
            Vector3 echelle = mf.transform.lossyScale;
            box.size = new Vector3(
                Mathf.Max(b.size.x, EpaisseurMin / Mathf.Max(Mathf.Abs(echelle.x), 1e-6f)),
                Mathf.Max(b.size.y, EpaisseurMin / Mathf.Max(Mathf.Abs(echelle.y), 1e-6f)),
                Mathf.Max(b.size.z, EpaisseurMin / Mathf.Max(Mathf.Abs(echelle.z), 1e-6f)));
            ajoutes++;
        }
        Physics.SyncTransforms();
        log.AppendLine($"Colliders du labo : {avant} -> {avant + ajoutes} ({ajoutes} BoxColliders ajoutés)");

        bool ok = Verifier(scene, labo, log);
        EditorSceneManager.MarkSceneDirty(scene);
        if (ok) ok = EditorSceneManager.SaveScene(scene);
        log.AppendLine($"Scène enregistrée : {ok}");
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Verifier(UnityEngine.SceneManagement.Scene scene, GameObject labo, StringBuilder log)
    {
        bool ok = true;
        GameObject Racine(string n) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == n);
        bool DuLabo(Collider c) => c.transform.IsChildOf(labo.transform) && c.name != "SolDeSecurite";

        // 1. Le joueur ne démarre pas dans un objet (capsule de 1,8 m posée sur le sol)
        var rig = Racine("XR Origin Hands (XR Rig)");
        Vector3 pieds = rig.transform.position;
        var coincé = Physics.OverlapCapsule(pieds + Vector3.up * 0.35f, pieds + Vector3.up * 1.6f, 0.3f)
            .Where(DuLabo).Where(c => !c.name.Contains("Plaster")).ToArray();
        log.AppendLine(coincé.Length == 0 ? "Départ du joueur : libre -> OK"
            : "Départ du joueur : DANS " + string.Join(", ", coincé.Select(c => c.name)));
        ok &= coincé.Length == 0;

        // 2. Le rayon de pointage atteint le tableau et les menus depuis la position de départ
        Vector3 tete = pieds + Vector3.up * 1.6f;
        var cibles = new[] { "Table périodique", "MainMenu", "SubMenu" }.Select(Racine).Where(g => g != null).ToList();
        int tires = 0, bloques = 0;
        foreach (var g in cibles)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            for (float fx = 0.1f; fx < 1f; fx += 0.2f)
                for (float fy = 0.1f; fy < 1f; fy += 0.2f)
                {
                    Vector3 p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, fx), Mathf.Lerp(b.min.y, b.max.y, fy), b.min.z);
                    Vector3 d = p - tete;
                    tires++;
                    var obstacle = Physics.RaycastAll(tete, d.normalized, d.magnitude - 0.02f).Where(h => DuLabo(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                    if (obstacle.collider != null)
                    {
                        bloques++;
                        if (bloques <= 10) log.AppendLine($"   rayon vers '{g.name}' {p} bloqué par '{obstacle.collider.name}' à {obstacle.distance:0.00} m");
                    }
                }
        }
        log.AppendLine($"Rayons vers le tableau et les menus : {tires - bloques}/{tires} dégagés -> {(bloques == 0 ? "OK" : "À VOIR")}");
        return ok;
    }
}
