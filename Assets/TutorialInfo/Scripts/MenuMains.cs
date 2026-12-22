using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>
/// Ouvrir le menu sans manette, avec les mains : le geste « menu » de Meta (paume gauche tournée vers soi, puis pincer
/// le pouce et l'index). Les mains n'ont pas de bouton Menu : l'action ToggleMenu (bouton Menu de la manette) ne se
/// déclenche jamais. Le casque signale ce geste dans les données de visée des mains (MetaAimFlags.MenuPressed).
/// </summary>
public class MenuMains : MonoBehaviour
{
    /// <summary>Nombre de fois où le geste a ouvert ou fermé le menu (pour les tests).</summary>
    public static int Gestes { get; private set; }

    bool gaucheAvant, droiteAvant;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Installer()
    {
        if (Object.FindObjectOfType<MenuManager>() == null || Object.FindObjectOfType<MenuMains>() != null) return;
        new GameObject("MenuMains").AddComponent<MenuMains>();
    }

    void Update()
    {
        // Main gauche : le geste menu de l'application. Main droite : réservé au menu du casque, mais on le
        // prend aussi s'il arrive jusqu'ici (certains casques le laissent passer).
        bool gauche = Presse(MetaAimHand.left), droite = Presse(MetaAimHand.right);
        if ((gauche && !gaucheAvant) || (droite && !droiteAvant)) Basculer();
        gaucheAvant = gauche;
        droiteAvant = droite;
    }

    static bool Presse(MetaAimHand main) =>
        main != null && main.added && ((MetaAimFlags)main.aimFlags.ReadValue() & MetaAimFlags.MenuPressed) != 0;

    /// <summary>Même effet que le bouton Menu de la manette.</summary>
    public static void Basculer()
    {
        var menu = MenuManager.Instance;
        if (menu == null) return;
        Gestes++;
        Debug.Log("[MenuMains] Geste menu de la main : menu ouvert/fermé.");
        menu.ToggleMenuVisibility();
    }
}
