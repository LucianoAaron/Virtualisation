using System.Collections.Generic;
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
    public static PanneauFlottant Panneau => panneau;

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
        panneau.PlacerPresDuJoueur(position, ZonesAGarderVisibles());
        panneau.gameObject.SetActive(true);
        Derniere = e;
    }

    /// <summary>Nombre de zones à garder visibles (atomes, emplacements…) que le panneau cache en ce moment — pour les tests.</summary>
    public static int ZonesCachees => panneau != null && panneau.gameObject.activeSelf ? panneau.CompterZonesCachees(ZonesAGarderVisibles()) : 0;

    /// <summary>
    /// Ce que le panneau ne doit pas cacher : les atomes présents, l'endroit où le prochain apparaîtra
    /// (les emplacements suivants comptent moins), et en mode Réactions le choix des réactions et les emplacements des molécules.
    /// </summary>
    static List<(Vector3 centre, float rayon, float poids)> ZonesAGarderVisibles()
    {
        var zones = new List<(Vector3 centre, float rayon, float poids)>();
        var am = Object.FindObjectOfType<AtomManager>();
        if (am != null)
        {
            foreach (var a in am.GetActiveAtoms())
                if (a != null) zones.Add((a.transform.position, 0.15f, 1f));
            int rang = 0;
            foreach (var p in am.EmplacementsApparition()) zones.Add((p, 0.18f, Poids(rang++)));
        }
        zones.AddRange(ReactionsChimiques.ZonesAGarderVisibles());
        zones.AddRange(FondEtiquette.Zones());   // bannière du défi, équation, noms des molécules…
        if (Tutoriel.Zone is var z && z.HasValue) zones.Add(z.Value);
        return zones;
    }

    /// <summary>Le prochain emplacement libre compte comme un atome ; le suivant un peu ; les autres à peine.</summary>
    public static float Poids(int rangEmplacementLibre) => rangEmplacementLibre == 0 ? 1f : rangEmplacementLibre == 1 ? 0.4f : 0.1f;

    public static void Masquer()
    {
        Derniere = null;
        if (panneau != null) panneau.gameObject.SetActive(false);
    }
}
