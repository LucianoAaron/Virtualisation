using UnityEngine;

/// <summary>
/// Panneau qui explique la dernière liaison formée (ou pourquoi elle ne peut pas se former) :
/// comment, pourquoi, ce qui est en jeu. Placé à côté de la liaison, tourné vers le joueur ;
/// remplacé à chaque nouvelle liaison, masqué quand on nettoie la scène ou qu'on change de mode.
/// </summary>
public static class ExplicationLiaison
{
    static PanneauFlottant panneau;
    static float depuis;

    /// <summary>Dernière explication affichée (null si le panneau est masqué) — pour les tests.</summary>
    public static Explication? Derniere { get; private set; }
    public static Transform Racine => panneau != null && panneau.gameObject.activeSelf ? panneau.transform : null;
    public static float DernierRecouvrement => panneau != null ? panneau.DernierRecouvrement : 0f;

    public static void Afficher(Explication e, Vector3 position)
    {
        // Un « pas de liaison » (deux atomes frôlés en passant) ne remplace pas aussitôt l'explication d'une liaison
        // qui vient de se former : on laisse le temps de la lire.
        if (e.type == "impossible" && Derniere.HasValue && Derniere.Value.type != "impossible" && Time.time - depuis < 6f)
            return;
        depuis = Time.time;
        if (panneau == null)
        {
            panneau = PanneauFlottant.Creer("ExplicationLiaison", 0.95f, 0.32f);
            panneau.Echelle = 0.8f;   // près du joueur (1,3 m) : texte de 2,6 cm, panneau de 76 cm
        }
        panneau.Remplir(e.couleur, e.grand, e.titre, e.sousTitre, e.corps);
        panneau.PlacerPresDuJoueur(position);
        panneau.gameObject.SetActive(true);
        Derniere = e;
    }

    public static void Masquer()
    {
        Derniere = null;
        if (panneau != null) panneau.gameObject.SetActive(false);
    }
}
