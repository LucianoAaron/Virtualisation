using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Panneau « Qui es-tu ? » : l'élève choisit son prénom dans la liste de l'enseignant (ou « Invité »).
/// Il s'ouvre au lancement de l'application s'il y a une liste, et depuis le choix du niveau des défis quand le casque
/// change de main.
/// </summary>
public class ChoixEleve : MonoBehaviour
{
    public const int ParPage = 15;
    const int Colonnes = 3;

    static ChoixEleve instance;
    GameObject panneau;
    int page;
    System.Action apres;

    public static bool Ouvert => instance != null && instance.panneau != null && instance.panneau.activeSelf;

    static void Creer()
    {
        if (instance == null) instance = new GameObject("ChoixEleve").AddComponent<ChoixEleve>();
    }

    /// <summary>Au démarrage de l'application : « Qui es-tu ? » s'il y a une liste, puis le tutoriel si cet élève ne l'a pas fait.</summary>
    public static void AuDemarrage(MenuManager m)
    {
        if (Eleves.Nombre == 0) { Tutoriel.AuDemarrage(m); return; }
        Creer();
        instance.StartCoroutine(instance.OuvrirApres(m, 1.2f));   // le temps que le suivi de la tête soit en place
    }

    IEnumerator OuvrirApres(MenuManager m, float delai)
    {
        yield return new WaitForSeconds(delai);
        if (Defis.Ouvert || Tutoriel.Actif || m.GetCurrentMode() != MenuManager.EAppMode.None) yield break;   // déjà occupé
        AuLancement(m);
    }

    /// <summary>Demande l'élève, puis lance son tutoriel ou montre le menu.</summary>
    public static void AuLancement(MenuManager m)
    {
        m.OnQuitterClicked();   // le menu laisse la place
        Ouvrir(() => { if (!Tutoriel.LancerSiBesoin(m)) m.ToggleMenuVisibility(); });
    }

    /// <summary>Ouvre le panneau ; apres est appelé une fois l'élève choisi (pas si le panneau est fermé autrement).</summary>
    public static void Ouvrir(System.Action apres)
    {
        Creer();
        instance.apres = apres;
        instance.page = 0;
        instance.Construire();
    }

    public static void Fermer()
    {
        if (!Ouvert) return;
        instance.panneau.SetActive(false);
        instance.apres = null;
    }

    void Choisir(int id)
    {
        Eleves.Choisir(id);
        var suite = apres;
        Fermer();
        suite?.Invoke();
    }

    void Construire()
    {
        if (panneau != null) Destroy(panneau);
        panneau = new GameObject("PanneauChoixEleve");
        var t = panneau.transform;
        var liste = Eleves.Liste;
        int pages = Mathf.Max(1, (liste.Count + ParPage - 1) / ParPage);
        page = Mathf.Clamp(page, 0, pages - 1);

        EtiquetteChimie.Bloc(t, "TitreEleve", "<b>Qui es-tu ?</b>\n<size=55%><color=#9FB0C8>Vise ton prénom : tes étoiles seront enregistrées à ton nom.</color></size>",
            new Vector3(0f, 0.42f, 0f), new Vector2(2f, 0.24f), 0.7f);
        var visibles = liste.Skip(page * ParPage).Take(ParPage).ToList();
        for (int i = 0; i < visibles.Count; i++)
        {
            int id = visibles[i].id;
            var b = EtiquetteChimie.Bouton(t, $"ChoixEleve_{id}", $"<b>{visibles[i].nom}</b>",
                new Vector3((i % Colonnes - 1) * 0.68f, 0.18f - (i / Colonnes) * 0.18f, 0f), new Vector2(0.64f, 0.15f), 0.5f, () => Choisir(id));
            EtiquetteChimie.AjusterTexte(b);
        }
        float y = 0.18f - Mathf.CeilToInt(visibles.Count / (float)Colonnes) * 0.18f - 0.03f;
        EtiquetteChimie.Bouton(t, "ChoixInvite", "<color=#9FB0C8>Je ne suis pas dans la liste</color>", new Vector3(0f, y, 0f), new Vector2(0.8f, 0.12f), 0.34f, () => Choisir(Eleves.Invite));
        if (page > 0)
            EtiquetteChimie.Bouton(t, "ElevesPrecedents", "« Précédents", new Vector3(-0.72f, y, 0f), new Vector2(0.54f, 0.12f), 0.34f, () => { page--; Construire(); });
        if (page < pages - 1)
            EtiquetteChimie.Bouton(t, "ElevesSuivants", "Suivants »", new Vector3(0.72f, y, 0f), new Vector2(0.54f, 0.12f), 0.34f, () => { page++; Construire(); });

        var am = FindObjectOfType<AtomManager>();
        if (am != null && am.SpawnPoint != null)
            t.position = am.SpawnPoint.position + Vector3.up * 0.6f + am.SpawnPoint.forward * 0.6f;   // comme le choix du niveau
        EtiquetteChimie.TournerVersJoueur(t);
    }
}
