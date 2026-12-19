using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Profils des élèves qui se partagent le casque. La liste est saisie par l'enseignant (mode enseignant, « Élèves ») ;
/// chaque élève a ses étoiles et son tutoriel. Sans liste, ou pour un « Invité », tout va dans les scores communs du
/// casque, comme avant les profils.
/// Un numéro d'élève n'est jamais réutilisé : un élève supprimé puis recréé repart de zéro.
/// </summary>
public static class Eleves
{
    [Serializable] public class Eleve { public int id; public string nom; }
    [Serializable] class Registre { public int prochainId = 1; public List<Eleve> eleves = new List<Eleve>(); }

    public const int Invite = 0;
    public const int LongueurMax = 16;
    const string Cle = "VirtualChimie.Eleves";

    static string espace = "";   // espace séparé pour les tests : la vraie liste n'est jamais touchée
    static Registre registre;

    static Registre R
    {
        get
        {
            if (registre == null)
            {
                string json = PlayerPrefs.GetString(Cle + espace, "");
                try { registre = json.Length > 0 ? JsonUtility.FromJson<Registre>(json) : null; }
                catch (ArgumentException e) { Debug.LogError("[Eleves] Liste illisible : " + e.Message); }
                if (registre == null) registre = new Registre();
            }
            return registre;
        }
    }

    static void Enregistrer()
    {
        PlayerPrefs.SetString(Cle + espace, JsonUtility.ToJson(R));
        PlayerPrefs.Save();
    }

    /// <summary>Élèves par ordre alphabétique.</summary>
    public static List<Eleve> Liste => R.eleves.OrderBy(e => e.nom, StringComparer.InvariantCultureIgnoreCase).ToList();
    public static int Nombre => R.eleves.Count;
    public static string Nom(int id) => R.eleves.FirstOrDefault(e => e.id == id)?.nom ?? "Invité";

    // ---------- Élève en cours ----------

    /// <summary>Élève qui a le casque (0 : invité).</summary>
    public static int Courant { get; private set; }
    /// <summary>Quelqu'un a répondu à « Qui es-tu ? » depuis le lancement (invité compris).</summary>
    public static bool Choisi { get; private set; }

    public static void Choisir(int id)
    {
        Courant = R.eleves.Any(e => e.id == id) ? id : Invite;
        Choisi = true;
        Debug.Log($"[Eleves] Élève choisi : n° {Courant}.");
    }

    /// <summary>Clé d'enregistrement propre à un élève ; celle du casque pour l'invité.</summary>
    public static string ClePour(string cle, int id) => id == Invite ? cle : $"{cle}.{espace}E{id}";

    // ---------- Gestion de la liste (enseignant) ----------

    /// <summary>Ajoute un élève ; renvoie null et la raison si le nom est vide ou déjà pris.</summary>
    public static Eleve Ajouter(string nom, out string refus)
    {
        nom = Nettoyer(nom);
        refus = Refus(nom, -1);
        if (refus != null) return null;
        var e = new Eleve { id = R.prochainId++, nom = nom };
        R.eleves.Add(e);
        Enregistrer();
        return e;
    }

    public static bool Renommer(int id, string nom, out string refus)
    {
        nom = Nettoyer(nom);
        refus = Refus(nom, id);
        var e = R.eleves.FirstOrDefault(x => x.id == id);
        if (refus != null || e == null) return false;
        e.nom = nom;
        Enregistrer();
        return true;
    }

    /// <summary>Retire l'élève avec ses étoiles et son tutoriel.</summary>
    public static void Supprimer(int id)
    {
        if (R.eleves.RemoveAll(e => e.id == id) == 0) return;
        Defis.EffacerScores(id);
        Tutoriel.Oublier(id);
        if (Courant == id) { Courant = Invite; Choisi = false; }
        Enregistrer();
    }

    static string Refus(string nom, int saufId) =>
        nom.Length == 0 ? "Écris d'abord un prénom."
        : R.eleves.Any(e => e.id != saufId && string.Equals(e.nom, nom, StringComparison.InvariantCultureIgnoreCase))
            ? $"« {nom} » est déjà dans la liste : ajoute une initiale."
        : null;

    static bool Separateur(char c) => c == ' ' || c == '-' || c == '\'';
    static string Nettoyer(string nom) => (nom ?? "").Trim(' ', '-', '\'');

    /// <summary>Ajoute une lettre tapée au clavier : majuscule au début de chaque mot, jamais deux séparateurs de suite.</summary>
    public static string Taper(string saisie, char c)
    {
        bool debutMot = saisie.Length == 0 || Separateur(saisie[saisie.Length - 1]);
        if (saisie.Length >= LongueurMax || (Separateur(c) && debutMot)) return saisie;
        return saisie + (debutMot ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
    }

    /// <summary>Pour les tests : liste vide dans un espace séparé, la vraie liste de l'enseignant n'est pas touchée.</summary>
    public static void PourTests()
    {
        espace = "Test";
        registre = null;
        foreach (var e in R.eleves.ToList()) Supprimer(e.id);
        Courant = Invite;
        Choisi = false;
    }
}
