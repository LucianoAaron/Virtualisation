using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Compteur de fluidité, à afficher depuis le mode enseignant (bouton « Fluidité ») : images par seconde,
/// pire image, part d'images en retard et temps du GPU, sur les 5 dernières secondes. Il flotte en bas du champ
/// de vision. Le bilan est aussi écrit dans le journal toutes les 10 s (lisible avec adb logcat -s Unity).
/// </summary>
public class Fluidite : MonoBehaviour
{
    const float Fenetre = 5f;   // s de mesure affichées
    static Fluidite instance;
    static bool visible;

    readonly Queue<(float t, float duree)> images = new Queue<(float, float)>();
    float sommeGpu; int nGpu;
    TextMeshPro texte;
    float prochainAffichage, prochainJournal;
    XRDisplaySubsystem affichage;

    /// <summary>Le compteur est affiché.</summary>
    public static bool Visible => visible;
    /// <summary>Dernier texte affiché (pour les tests).</summary>
    public static string Texte => instance != null && instance.texte != null ? instance.texte.text : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        if (instance == null) instance = new GameObject("Fluidite").AddComponent<Fluidite>();
    }

    public static void Basculer() { Installer(); visible = !visible; instance.MettreAJourAffichage(true); }

    void Update()
    {
        float maintenant = Time.unscaledTime;
        images.Enqueue((maintenant, Time.unscaledDeltaTime));
        while (images.Count > 0 && maintenant - images.Peek().t > Fenetre) images.Dequeue();
        if (affichage == null) affichage = Affichage();
        if (affichage != null && XRStats.TryGetGPUTimeLastFrame(out float gpu) && gpu > 0f) { sommeGpu += gpu; nGpu++; }

        if (maintenant >= prochainJournal && images.Count > 30)
        {
            prochainJournal = maintenant + 10f;
            Debug.Log("[Fluidite] " + Bilan(false));
        }
        if (maintenant >= prochainAffichage) { prochainAffichage = maintenant + 0.5f; MettreAJourAffichage(false); }
        else if (visible && texte != null) Placer();
    }

    static XRDisplaySubsystem Affichage()
    {
        var liste = new List<XRDisplaySubsystem>();
        SubsystemManager.GetInstances(liste);
        foreach (var d in liste) if (d.running) return d;
        return null;
    }

    float Frequence() => affichage != null && affichage.TryGetDisplayRefreshRate(out float f) && f > 1f ? f : 72f;

    string Bilan(bool riche)
    {
        float total = 0f, pire = 0f; int retard = 0;
        float budget = 1f / Frequence();
        foreach (var (_, d) in images) { total += d; pire = Mathf.Max(pire, d); if (d > budget * 1.5f) retard++; }
        float ips = total > 0f ? images.Count / total : 0f;
        float partRetard = images.Count > 0 ? 100f * retard / images.Count : 0f;
        string gpu = nGpu > 0 ? $"{sommeGpu / nGpu * 1000f:0.0} ms" : "—";
        sommeGpu = 0f; nGpu = 0;
        string couleur = ips >= Frequence() * 0.95f ? "#7CFC8A" : ips >= Frequence() * 0.8f ? "#FFC857" : "#FF8A80";
        return riche
            ? $"<color={couleur}><b>{ips:0} images/s</b></color> <size=70%>(objectif {Frequence():0})</size>\n" +
              $"<size=65%>pire image {pire * 1000f:0} ms · en retard {partRetard:0.0} % · GPU {gpu}</size>"
            : $"{ips:0.0} images/s (objectif {Frequence():0}), pire image {pire * 1000f:0} ms, en retard {partRetard:0.0} %, GPU {gpu}";
    }

    void MettreAJourAffichage(bool force)
    {
        if (!visible) { if (texte != null && texte.gameObject.activeSelf) texte.gameObject.SetActive(false); return; }
        if (texte == null)
        {
            texte = EtiquetteChimie.CreerAvecFond("CompteurFluidite", 4);
            texte.fontSize = 0.3f;
        }
        if (!texte.gameObject.activeSelf) texte.gameObject.SetActive(true);
        texte.text = images.Count > 2 || !force ? Bilan(true) : "mesure en cours…";
        Placer();
    }

    // En bas du champ de vision, à 1,2 m, sans gêner le centre
    void Placer()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 devant = cam.transform.forward; devant.y = 0f;
        if (devant.sqrMagnitude < 1e-4f) devant = cam.transform.up;
        texte.transform.position = cam.transform.position + devant.normalized * 1.2f + Vector3.down * 0.45f;
        EtiquetteChimie.TournerVersJoueur(texte.transform);
    }
}
