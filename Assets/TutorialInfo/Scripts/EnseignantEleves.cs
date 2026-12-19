using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Pages « Élèves » du mode enseignant : la liste avec les étoiles de chacun, la saisie d'un prénom au clavier,
/// et le détail d'un élève (étoiles défi par défi, renommer, effacer ses scores, supprimer).
/// </summary>
public partial class Enseignant
{
    const int ElevesParPage = 8;

    int pageEleves;
    int eleveDetail;          // élève affiché en détail ou renommé ; 0 : nouvel élève
    string confirmation = "";  // action à confirmer par un second appui : « scores » ou « supprimer »
    TextMeshPro champNom;

    /// <summary>Prénom en cours de saisie (pour les tests).</summary>
    public static string NomSaisi => instance != null ? instance.saisie : "";

    void AllerPage(Etape e, string nouveauMessage = "")
    {
        etape = e;
        saisie = "";
        message = nouveauMessage;
        confirmation = "";
        confirmerEffacement = false;
        Construire();
    }

    void Bloc(string nom, string texte, Vector3 position, Vector2 taille, float police, TextAlignmentOptions alignement = TextAlignmentOptions.Center) =>
        EtiquetteChimie.Bloc(panneau.transform, nom, texte, position, taille, police, alignement);

    string LigneMessage(string defaut) =>
        $"\n<size=55%><color={(message.Length > 0 ? "#FFC857" : "#9FB0C8")}>{(message.Length > 0 ? message : defaut)}</color></size>";

    static string Score(int niveau, int eleve) =>
        $"{Defis.Niveaux[niveau].nom} {Defis.ReussisNiveau(niveau, eleve)}/{Defis.DefisDe(niveau).Length}  {SpriteEtoiles.Une} {Defis.EtoilesNiveau(niveau, eleve)}/{Defis.EtoilesMax(niveau)}";

    // ---------- Liste ----------

    void ConstruireEleves()
    {
        var liste = Eleves.Liste;
        int pages = Mathf.Max(1, (liste.Count + ElevesParPage - 1) / ElevesParPage);
        pageEleves = Mathf.Clamp(pageEleves, 0, pages - 1);
        Bloc("TitreEleves", $"<b>Élèves ({liste.Count})</b>" + LigneMessage(liste.Count == 0
                ? "Ajoute les prénoms : chaque élève choisira le sien au lancement."
                : "défis réussis et étoiles par niveau · vise un élève pour le détail"),
            new Vector3(0f, 0.68f, 0f), new Vector2(2.2f, 0.22f), 0.6f);
        var visibles = liste.Skip(pageEleves * ElevesParPage).Take(ElevesParPage).ToList();
        for (int i = 0; i < visibles.Count; i++)
        {
            var e = visibles[i];
            var b = Bouton($"Eleve_{e.id}", $"<b>{e.nom}</b><pos=36%>{Score(0, e.id)}<pos=69%>{Score(1, e.id)}",
                new Vector3(0f, 0.48f - i * 0.13f, 0f), new Vector2(2.2f, 0.115f), 0.36f, () => { eleveDetail = e.id; AllerPage(Etape.DetailEleve); });
            EtiquetteChimie.AjusterTexte(b, TextAlignmentOptions.Left);
        }
        float y = 0.48f - Mathf.Max(1, visibles.Count) * 0.13f - 0.03f;
        Bouton("AjouterEleve", "<color=#7CFC8A><b>Ajouter des élèves</b></color>", new Vector3(-0.42f, y, 0f), new Vector2(0.76f, 0.14f), 0.36f,
               () => { eleveDetail = 0; AllerPage(Etape.NomEleve); });
        Bouton("RetourReglages", "<b>Retour</b>", new Vector3(0.42f, y, 0f), new Vector2(0.76f, 0.14f), 0.36f, () => AllerPage(Etape.Reglages));
        if (pages < 2) return;
        if (pageEleves > 0)
            Bouton("PagePrecedente", "« Page", new Vector3(-0.97f, y, 0f), new Vector2(0.26f, 0.14f), 0.3f, () => { pageEleves--; Construire(); });
        if (pageEleves < pages - 1)
            Bouton("PageSuivante", "Page »", new Vector3(0.97f, y, 0f), new Vector2(0.26f, 0.14f), 0.3f, () => { pageEleves++; Construire(); });
    }

    // ---------- Saisie d'un prénom ----------

    void ConstruireNom()
    {
        Bloc("TitreNom", $"<b>{(eleveDetail == 0 ? "Nouvel élève" : "Renommer " + Eleves.Nom(eleveDetail))}</b>" +
                         LigneMessage("prénom, avec une initiale si deux élèves ont le même"),
            new Vector3(0f, 0.68f, 0f), new Vector2(2f, 0.22f), 0.6f);
        champNom = EtiquetteChimie.Bloc(panneau.transform, "ChampNom", "", new Vector3(0f, 0.46f, 0f), new Vector2(1.2f, 0.16f), 0.7f);
        AfficherSaisie();
        string[] rangees = { "AZERTYUIOP", "QSDFGHJKLM", "WXCVBN-'", "ÉÈÊËÀÇÎÏÔÜ" };
        for (int r = 0; r < rangees.Length; r++)
            for (int k = 0; k < rangees[r].Length; k++)
            {
                char c = rangees[r][k];
                Bouton("Lettre_" + c, $"<b>{c}</b>", new Vector3((k - (rangees[r].Length - 1) / 2f) * 0.2f, 0.27f - r * 0.17f, 0f),
                       new Vector2(0.18f, 0.15f), 0.5f, () => TaperLettre(c));
            }
        const float y = 0.27f - 4 * 0.17f;
        Bouton("Lettre_Espace", "Espace", new Vector3(-0.35f, y, 0f), new Vector2(0.66f, 0.15f), 0.36f, () => TaperLettre(' '));
        Bouton("CorrigerNom", "Corriger", new Vector3(0.35f, y, 0f), new Vector2(0.66f, 0.15f), 0.36f, CorrigerNom);
        Bouton("ValiderNom", $"<color=#7CFC8A><b>{(eleveDetail == 0 ? "Ajouter" : "Enregistrer")}</b></color>", new Vector3(-0.35f, y - 0.18f, 0f), new Vector2(0.66f, 0.15f), 0.4f, ValiderNom);
        Bouton("FinirNom", eleveDetail == 0 ? "<b>Terminé</b>" : "Annuler", new Vector3(0.35f, y - 0.18f, 0f), new Vector2(0.66f, 0.15f), 0.4f,
               () => AllerPage(eleveDetail == 0 ? Etape.Eleves : Etape.DetailEleve));
    }

    // Seul le champ change à chaque lettre : le clavier n'est pas reconstruit
    void AfficherSaisie() { if (champNom != null) champNom.text = $"<b>{saisie}</b><color=#FFC857>_</color>"; }

    /// <summary>Une lettre du clavier des prénoms.</summary>
    public static void TaperLettre(char c)
    {
        if (!Ouvert || instance.etape != Etape.NomEleve) return;
        instance.saisie = Eleves.Taper(instance.saisie, c);
        if (instance.message.Length > 0) { instance.message = ""; instance.Construire(); }   // le message du prénom précédent a fait son temps
        else instance.AfficherSaisie();
    }

    void CorrigerNom()
    {
        if (saisie.Length > 0) saisie = saisie.Substring(0, saisie.Length - 1);
        AfficherSaisie();
    }

    void ValiderNom()
    {
        string refus;
        if (eleveDetail == 0)
        {
            var e = Eleves.Ajouter(saisie, out refus);
            // On reste sur le clavier : l'enseignant enchaîne les prénoms de sa classe
            if (e != null) { AllerPage(Etape.NomEleve, $"« {e.nom} » ajouté à la liste ({Eleves.Nombre}). Prénom suivant ?"); return; }
        }
        else if (Eleves.Renommer(eleveDetail, saisie, out refus)) { AllerPage(Etape.DetailEleve, "nom modifié"); return; }
        message = refus;
        Construire();
    }

    // ---------- Détail d'un élève ----------

    void ConstruireDetail()
    {
        int id = eleveDetail;
        Bloc("TitreDetail", $"<b>{Eleves.Nom(id)}</b>" + LigneMessage("étoiles gagnées dans les défis proposés"),
            new Vector3(0f, 0.68f, 0f), new Vector2(2.2f, 0.22f), 0.6f);
        for (int n = 0; n < Defis.Niveaux.Length; n++)
            Bloc("Detail_" + Defis.Niveaux[n].id,
                $"<color=#FFC857><b>{Score(n, id)}</b></color>\n" +
                string.Join("\n", Defis.DefisDe(n).Select(d => $"{SpriteEtoiles.Texte(Defis.Etoiles(d.id, id))}  {d.nom}")),
                new Vector3((n - 0.5f) * 1.12f, 0.14f, 0f), new Vector2(1.08f, 0.78f), 0.5f, TextAlignmentOptions.TopLeft);

        Bouton("RenommerEleve", "Renommer", new Vector3(-0.84f, -0.36f, 0f), new Vector2(0.52f, 0.14f), 0.32f,
               () => { AllerPage(Etape.NomEleve); saisie = Eleves.Nom(id); AfficherSaisie(); });
        Bouton("EffacerScoresEleve", confirmation == "scores" ? "<color=#FF8A80>Sûr ? Appuie encore</color>" : "Effacer ses scores",
               new Vector3(-0.28f, -0.36f, 0f), new Vector2(0.52f, 0.14f), 0.32f, () =>
               {
                   if (confirmation != "scores") { confirmation = "scores"; Construire(); return; }
                   Defis.EffacerScores(id);
                   AllerPage(Etape.DetailEleve, "scores effacés");
               });
        Bouton("SupprimerEleve", confirmation == "supprimer" ? "<color=#FF8A80>Sûr ? Appuie encore</color>" : "Supprimer",
               new Vector3(0.28f, -0.36f, 0f), new Vector2(0.52f, 0.14f), 0.32f, () =>
               {
                   if (confirmation != "supprimer") { confirmation = "supprimer"; Construire(); return; }
                   string nom = Eleves.Nom(id);
                   Eleves.Supprimer(id);
                   AllerPage(Etape.Eleves, $"« {nom} » et ses scores sont supprimés");
               });
        Bouton("RetourEleves", "<b>Retour</b>", new Vector3(0.84f, -0.36f, 0f), new Vector2(0.52f, 0.14f), 0.34f, () => AllerPage(Etape.Eleves));
    }
}
