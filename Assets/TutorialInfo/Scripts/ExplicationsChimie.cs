using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Une explication à afficher : titre, grand repère (ex. « O–H »), sous-titre, texte, couleur.</summary>
public struct Explication
{
    public string type;       // "covalente", "ionique", "hydrogene", "impossible"
    public string grand, titre, sousTitre, corps;
    public Color couleur;
}

/// <summary>
/// Textes pédagogiques affichés quand une liaison se forme (ou ne peut pas se former) :
/// comment elle se forme, pourquoi, et ce qui est en jeu (électrons, électronégativité, énergie, charges).
/// </summary>
public static class ExplicationsChimie
{
    static readonly Color CouleurCovalente = new Color(0.42f, 0.80f, 0.47f);
    static readonly Color CouleurIonique = new Color(1.00f, 0.72f, 0.30f);
    static readonly Color CouleurHydrogene = new Color(0.30f, 0.85f, 1.00f);
    static readonly Color CouleurImpossible = new Color(0.85f, 0.45f, 0.45f);

    const string Titre = "<color=#9FB0C8><b>{0}</b></color>\n";

    // Énergies moyennes de liaison (kJ/mol). Clé : symboles par ordre alphabétique, séparés par - = ou #.
    static readonly Dictionary<string, int> Energies = new Dictionary<string, int>
    {
        { "H-H", 436 }, { "H-O", 463 }, { "H-N", 391 }, { "C-H", 413 }, { "C-C", 348 }, { "C=C", 614 }, { "C#C", 839 },
        { "O=O", 498 }, { "N#N", 945 }, { "N=N", 418 }, { "N-N", 163 }, { "O-O", 146 }, { "C=O", 745 }, { "C-O", 358 },
        { "C-N", 293 }, { "C=N", 615 }, { "C#N", 891 }, { "Cl-H", 431 }, { "F-H", 567 }, { "Br-H", 366 }, { "H-I", 299 },
        { "H-S", 363 }, { "H-P", 322 }, { "Cl-Cl", 242 }, { "F-F", 155 }, { "Br-Br", 193 }, { "I-I", 151 },
        { "C-Cl", 328 }, { "C-F", 485 }, { "Br-C", 276 }, { "C-I", 240 }, { "C-S", 272 }, { "C=S", 573 }, { "C-Si", 318 },
        { "N-O", 201 }, { "N=O", 607 }, { "O=S", 523 }, { "Cl-P", 326 }, { "F-P", 490 }, { "B-F", 613 }, { "B-H", 389 },
        { "B-Cl", 456 }, { "H-Si", 323 }, { "O-Si", 452 }, { "Cl-Si", 381 }, { "F-Si", 565 }, { "Cl-N", 200 }, { "F-N", 272 },
        { "Cl-O", 206 }, { "F-O", 190 }, { "Cl-S", 255 }, { "H-Se", 276 }, { "As-H", 247 }, { "Ge-H", 288 }, { "S-S", 266 },
        { "P-P", 201 }, { "Si-Si", 226 }, { "Cl-F", 253 }, { "Br-Cl", 218 }, { "Cl-I", 208 }, { "Br-I", 175 },
    };

    static readonly int[] GazNobles = { 2, 10, 18, 36, 54, 86 };

    // ---------------------------------------------------------------- covalente

    /// <param name="liaisonsLibres">Liaisons encore possibles dans la molécule après celle-ci.</param>
    public static Explication Covalente(ElementChimique a, ElementChimique b, int ordre, int liaisonsLibres, string formule, string nomMolecule,
                                        string rearrangement = null)
    {
        string sorte = ordre >= 3 ? "triple" : ordre == 2 ? "double" : "simple";
        string trait = ordre >= 3 ? "≡" : ordre == 2 ? "=" : "–";
        string doublets = ordre > 1 ? $"{ordre} doublets d'électrons" : "1 doublet d'électrons";

        string comment = string.Format(Titre, "Comment ?") +
            $"{a.Symbole} et {b.Symbole} mettent chacun {ordre} électron{S(ordre)} en commun : ils partagent {doublets} " +
            $"(liaison {sorte}). Ces électrons appartiennent désormais aux deux atomes à la fois.\n";

        string pourquoi = string.Format(Titre, "Pourquoi ?") + Besoin(a) + "\n" + (b != a ? Besoin(b) + "\n" : "") +
            "En partageant leurs électrons, les atomes complètent leur couche externe : ils deviennent plus stables.\n";

        float dchi = Mathf.Abs(a.Electronegativite - b.Electronegativite);
        var plus = a.Electronegativite >= b.Electronegativite ? a : b;
        var moins = plus == a ? b : a;
        string polarite = dchi < 0.4f
            ? "liaison non polarisée : le doublet est partagé presque équitablement."
            : $"liaison polarisée : {plus.Symbole} attire davantage le doublet (charge partielle δ−), {moins.Symbole} porte δ+.";
        string enJeu = string.Format(Titre, "Ce qui est en jeu") +
            $"Électronégativité : {a.Symbole} {ElementsChimiques.Nombre(a.Electronegativite)} · {b.Symbole} {ElementsChimiques.Nombre(b.Electronegativite)} → " +
            $"Δχ = {ElementsChimiques.Nombre(dchi)} : {polarite}\n";
        int? energie = Energie(a, b, ordre);
        if (energie.HasValue)
            enJeu += $"Énergie : environ {energie} kJ/mol libérés en formant la liaison {a.Symbole}{trait}{b.Symbole} ; il faut la même énergie pour la casser.\n";

        string bilan = liaisonsLibres == 0
            ? $"\n<color=#7CFC8A>{formule}{(nomMolecule != null ? " (" + nomMolecule + ")" : "")} est complète : chaque atome a sa couche externe pleine.</color>"
            : $"\n<color=#FFC857>Encore {liaisonsLibres} liaison{S(liaisonsLibres)} possible{S(liaisonsLibres)} : approche un autre atome compatible.</color>";

        return new Explication
        {
            type = "covalente", couleur = CouleurCovalente,
            grand = $"{a.Symbole}{trait}{b.Symbole}",
            titre = $"Liaison covalente {sorte}",
            sousTitre = $"{a.Nom} – {b.Nom}",
            corps = (rearrangement != null ? rearrangement + "\n" : "") + comment + "\n" + pourquoi + "\n" + enJeu.TrimEnd('\n') + bilan,
        };
    }

    /// <summary>Une liaison covalente de la molécule : ses deux atomes et son ordre (1, 2 ou 3).</summary>
    public struct LiaisonMolecule { public ElementChimique a, b; public int ordre; }

    // Ce qu'il est bon de savoir sur quelques molécules courantes
    static readonly Dictionary<string, string> Anecdotes = new Dictionary<string, string>
    {
        { "eau", "Molécule coudée (104,5°) et polaire : O porte δ−, les H δ+. C'est ce qui permet à l'eau de dissoudre le sel et de former des liaisons hydrogène." },
        { "dihydrogène", "Le plus léger de tous les gaz ; il brûle dans le dioxygène en donnant de l'eau." },
        { "dioxygène", "Liaison double O=O ; c'est le gaz que nous respirons (21 % de l'air)." },
        { "diazote", "Liaison triple N≡N, très solide : c'est pour cela que le diazote (78 % de l'air) réagit si peu." },
        { "dioxyde de carbone", "Molécule linéaire O=C=O : ses deux liaisons polarisées se compensent, la molécule n'est pas polaire." },
        { "monoxyde de carbone", "Gaz incolore, inodore et très toxique." },
        { "méthane", "Molécule en tétraèdre (angles de 109,5°) : c'est le principal constituant du gaz naturel." },
        { "ammoniac", "Molécule pyramidale (107°) : l'azote garde un doublet non liant." },
        { "chlorure d'hydrogène", "Dissous dans l'eau, il donne l'acide chlorhydrique." },
        { "fluorure d'hydrogène", "Liaison H–F très polarisée : en solution, c'est l'acide fluorhydrique, qui attaque le verre." },
        { "dichlore", "Gaz jaune-vert toxique, utilisé pour désinfecter l'eau." },
        { "peroxyde d'hydrogène", "C'est l'eau oxygénée : elle se décompose lentement en eau et dioxygène." },
        { "éthylène", "Liaison double C=C : c'est le gaz qui fait mûrir les fruits." },
        { "acétylène", "Liaison triple C≡C : il brûle à plus de 3 000 °C (chalumeau)." },
    };

    /// <summary>Explication d'une molécule qui vient de devenir complète : toutes ses liaisons, la couche externe de chaque atome.</summary>
    /// <param name="atomes">Chaque atome et le nombre d'électrons qu'il partage (somme des ordres de ses liaisons).</param>
    public static Explication MoleculeComplete(List<(ElementChimique e, int partages)> atomes, List<LiaisonMolecule> liaisons,
                                               string formule, string nom, string rearrangement = null)
    {
        string Trait(int o) => o >= 3 ? "≡" : o == 2 ? "=" : "–";
        string Sorte(int o, int n) => (o >= 3 ? "triple" : o == 2 ? "double" : "simple") + S(n);
        var types = liaisons.Select(l =>
        {
            var x = new[] { l.a, l.b }.OrderBy(e => e.Electronegativite).ToArray();   // ex. H–O
            return (a: x[0], b: x[1], ordre: l.ordre);
        }).GroupBy(t => (t.a.Z, t.b.Z, t.ordre)).Select(g => (a: g.First().a, b: g.First().b, ordre: g.Key.ordre, n: g.Count())).ToList();

        string comment = string.Format(Titre, "Comment ?") +
            string.Join(", ", types.Select(t => $"{t.n} liaison{S(t.n)} {Sorte(t.ordre, t.n)} {t.a.Symbole}{Trait(t.ordre)}{t.b.Symbole}")) +
            ". Chaque liaison est un doublet d'électrons partagé (deux doublets pour une double, trois pour une triple).\n";

        string pourquoi = string.Format(Titre, "Pourquoi cette formule ?");
        foreach (var g in atomes.GroupBy(x => x.e.Z))
        {
            var (e, partages) = g.First();
            int ev = e.ElectronsValence, cible = e.Z <= 2 ? 2 : 8;
            if (ev < 0) continue;
            pourquoi += $"{e.Symbole} : {ev} électron{S(ev)} de valence + {partages} partagé{S(partages)} = {ev + partages} sur sa couche externe " +
                        $"({(cible == 2 ? "duet" : "octet")}{(ev + partages == cible ? " atteint" : "")}).\n";
        }
        pourquoi += "Plus aucun atome ne cherche d'électron : la molécule est stable, elle ne fait plus d'autre liaison.\n";

        string enJeu = string.Format(Titre, "Ce qui est en jeu");
        foreach (var t in types)
        {
            float dchi = t.b.Electronegativite - t.a.Electronegativite;
            enJeu += $"{t.a.Symbole}{Trait(t.ordre)}{t.b.Symbole} : Δχ = {ElementsChimiques.Nombre(dchi)}, " +
                     (dchi < 0.4f ? "non polarisée.\n" : $"polarisée ({t.b.Symbole} δ−, {t.a.Symbole} δ+).\n");
        }
        var energies = types.Select(t => (t, e: Energie(t.a, t.b, t.ordre))).ToList();
        if (energies.All(x => x.e.HasValue))
        {
            int total = energies.Sum(x => x.e.Value * x.t.n);
            enJeu += $"Énergie : il faut environ {total} kJ/mol pour séparer tous ses atomes " +
                     $"({string.Join(" + ", energies.Select(x => (x.t.n > 1 ? x.t.n + " × " : "") + x.e.Value))}).\n";
        }
        if (nom != null && Anecdotes.TryGetValue(nom, out string anecdote)) enJeu += anecdote;

        return new Explication
        {
            type = "covalente", couleur = CouleurCovalente,
            grand = formule,
            titre = nom != null ? $"{char.ToUpper(nom[0])}{nom.Substring(1)}" : $"Molécule {formule}",
            sousTitre = $"molécule complète · {liaisons.Count} liaison{S(liaisons.Count)} covalente{S(liaisons.Count)}",
            corps = (rearrangement != null ? rearrangement + "\n" : "") + comment + "\n" + pourquoi + "\n" + enJeu.TrimEnd('\n'),
        };
    }

    /// <summary>Texte quand une liaison a été rompue pour en former une plus solide (ex. H₂ + O : H quitte H pour O).</summary>
    public static string Rearrangement(ElementChimique quitte, ElementChimique ancien, int ordreAncien, ElementChimique nouveau, int ordreNouveau)
    {
        int? eAncien = Energie(quitte, ancien, ordreAncien), eNouveau = Energie(quitte, nouveau, ordreNouveau);
        string pourquoi = eAncien.HasValue && eNouveau.HasValue
            ? $"la liaison {nouveau.Symbole}–{quitte.Symbole} ({eNouveau} kJ/mol) est plus solide que {ancien.Symbole}–{quitte.Symbole} ({eAncien} kJ/mol) : l'ensemble devient plus stable."
            : $"{nouveau.Symbole} forme une liaison plus solide avec lui.";
        return string.Format(Titre, "Ce qui vient de se passer") +
               $"{quitte.Symbole} a quitté son partenaire {ancien.Symbole} pour se lier à {nouveau.Symbole} : {pourquoi}\n";
    }

    static string Besoin(ElementChimique e)
    {
        int ev = e.ElectronsValence;
        int cible = e.Z <= 2 ? 2 : 8;
        string regle = cible == 2 ? "règle du duet" : "règle de l'octet";
        if (ev < 0) return $"{e.Symbole} forme habituellement {e.ValenceCovalente} liaison{S(e.ValenceCovalente)}.";
        if (cible - ev == e.ValenceCovalente)
            return $"{e.Symbole} a {ev} électron{S(ev)} de valence : il lui en manque {cible - ev} pour en avoir {cible} sur sa couche externe ({regle}), " +
                   $"d'où {e.ValenceCovalente} liaison{S(e.ValenceCovalente)}.";
        return $"{e.Symbole} a {ev} électrons de valence et forme habituellement {e.ValenceCovalente} liaison{S(e.ValenceCovalente)} " +
               (e.Symbole == "B" ? "(exception : le bore se contente de 6 électrons)." : ".");
    }

    /// <summary>Énergie moyenne de la liaison (kJ/mol), null si absente de la table.</summary>
    public static int? EnergieLiaison(ElementChimique a, ElementChimique b, int ordre) => Energie(a, b, ordre);

    static int? Energie(ElementChimique a, ElementChimique b, int ordre)
    {
        string sep = ordre >= 3 ? "#" : ordre == 2 ? "=" : "-";
        var s = new[] { a.Symbole, b.Symbole }.OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
        return Energies.TryGetValue(s[0] + sep + s[1], out int e) ? e : (int?)null;
    }

    // ---------------------------------------------------------------- ionique

    /// <summary>Explication du transfert d'un électron du donneur vers l'accepteur (charges déjà mises à jour).</summary>
    public static Explication Ionique(IonAtomController donneur, IonAtomController accepteur, List<IonAtomController> groupe)
    {
        var d = Element(donneur);
        var a = Element(accepteur);
        int qd = donneur.chargeFormelle, qa = accepteur.chargeFormelle;
        string ionD = d.Symbole + ElementsChimiques.ExposantCharge(qd);
        string ionA = a.Symbole + ElementsChimiques.ExposantCharge(qa);

        string comment = string.Format(Titre, "Comment ?") +
            $"{d.Symbole} cède 1 électron à {a.Symbole} : il devient l'ion {ionD}, {a.Symbole} devient l'ion {ionA}. " +
            "Il n'y a pas de partage : l'électron change d'atome.\n" +
            "Les deux ions, de charges opposées, s'attirent : c'est une attraction électrostatique.\n";

        float dchi = a.Electronegativite - d.Electronegativite;
        string pourquoi = string.Format(Titre, "Pourquoi ?") +
            $"{d.Symbole} est un {(d.Famille == FamilleChimique.MetalTransition ? "métal de transition" : "métal")} : il perd facilement ses électrons de valence. " +
            $"{a.Symbole} est un non-métal : il en gagne facilement.\n" +
            $"Δχ = {ElementsChimiques.Nombre(a.Electronegativite)} − {ElementsChimiques.Nombre(d.Electronegativite)} = {ElementsChimiques.Nombre(dchi)} : " +
            $"{a.Symbole} attire bien plus fortement les électrons.\n" +
            Stabilite(d, qd, donneur.PeutDonner) + "\n" + Stabilite(a, qa, accepteur.PeutRecevoir) + "\n";

        string enJeu = string.Format(Titre, "Ce qui est en jeu") +
            $"Taille : {ionD} est plus petit que l'atome {d.Symbole} ({d.RayonIonique:0} pm contre {d.RayonAtomique:0}), " +
            $"{ionA} plus gros que l'atome {a.Symbole} ({a.RayonIonique:0} pm contre {a.RayonAtomique:0}).\n";

        var r = FormuleChimique.Ionique(groupe.Where(i => i != null).Select(i => (Element(i), i.chargeFormelle)));
        string bilan = r.complet
            ? $"\n<color=#7CFC8A>{r.formule}{(r.nom != null ? " (" + r.nom + ")" : "")} est neutre : autant de charges + que de charges −. " +
              "Dans un solide, des milliards d'ions s'empilent ainsi en cristal.</color>"
            : $"\n<color=#FFC857>{(r.charge != 0 ? $"Charge totale {(r.charge > 0 ? "+" : "")}{r.charge} : " : "Pas encore fini : ")}" +
              (donneur.PeutDonner ? $"{ionD} peut encore céder un électron, approche un autre {a.Symbole}." :
               accepteur.PeutRecevoir ? $"{ionA} peut encore recevoir un électron, approche un autre {d.Symbole}." :
               "le composé n'est pas encore neutre.") +
              (r.conseil != null ? " " + r.conseil + "." : "") + "</color>";

        return new Explication
        {
            type = "ionique", couleur = CouleurIonique,
            grand = $"{ionD} {ionA}",
            titre = "Liaison ionique",
            sousTitre = $"transfert d'électron : {d.Nom} → {a.Nom}",
            corps = comment + "\n" + pourquoi + "\n" + enJeu.TrimEnd('\n') + bilan,
        };
    }

    // L'ion a-t-il la configuration d'un gaz noble ?
    static string Stabilite(ElementChimique e, int charge, bool peutEncore)
    {
        string ion = e.Symbole + ElementsChimiques.ExposantCharge(charge);
        int electrons = e.Z - charge;
        if (GazNobles.Contains(electrons))
            return $"{ion} a la même configuration électronique que le {ElementsChimiques.ParZ(electrons).Nom.ToLowerInvariant()} " +
                   $"({ElementsChimiques.ParZ(electrons).Symbole}) : couche externe complète, très stable.";
        if (peutEncore)
            return $"{ion} n'a pas encore sa couche externe complète : il peut {(charge > 0 ? "céder" : "recevoir")} encore " +
                   $"{(charge > 0 ? Mathf.Abs(e.Charges.Max() - charge) : Mathf.Abs(e.Charges.Min() - charge))} électron(s).";
        return $"{ion} est un ion courant et stable de {e.Nom.ToLowerInvariant()}.";
    }

    /// <summary>Deux atomes rapprochés en mode ionique qui ne peuvent pas se lier : pourquoi.</summary>
    public static Explication IoniqueImpossible(IonAtomController x, IonAtomController y)
    {
        var a = Element(x);
        var b = Element(y);
        string texte;
        bool metalA = a.Cation, metalB = b.Cation;
        if (metalA && metalB)
            texte = $"{a.Symbole} et {b.Symbole} sont deux métaux : tous deux ont tendance à <b>perdre</b> des électrons, aucun ne veut en recevoir.\n" +
                    "Une liaison ionique demande un métal (qui cède) et un non-métal (qui reçoit).";
        else if (!metalA && !metalB)
            texte = $"{a.Symbole} et {b.Symbole} sont deux non-métaux : tous deux veulent <b>gagner</b> des électrons, aucun ne veut en céder.\n" +
                    "Entre non-métaux, les atomes partagent leurs électrons : c'est une liaison covalente (menu Liaison covalente).";
        else
        {
            var metal = metalA ? x : y;
            var nonMetal = metalA ? y : x;
            var em = Element(metal);
            var en = Element(nonMetal);
            if (!metal.PeutDonner)
                texte = $"{em.Symbole}{ElementsChimiques.ExposantCharge(metal.chargeFormelle)} a déjà cédé tous ses électrons de valence : " +
                        $"il ne peut plus en donner. Il garde une couche externe complète.";
            else if (!nonMetal.PeutRecevoir)
                texte = $"{en.Symbole}{ElementsChimiques.ExposantCharge(nonMetal.chargeFormelle)} a déjà sa couche externe complète : " +
                        "il ne peut plus recevoir d'électron.";
            else
                texte = $"La différence d'électronégativité entre {em.Symbole} et {en.Symbole} est trop faible " +
                        $"(Δχ = {ElementsChimiques.Nombre(Mathf.Abs(en.Electronegativite - em.Electronegativite))}) : " +
                        "l'électron ne passe pas d'un atome à l'autre.";
        }
        return new Explication
        {
            type = "impossible", couleur = CouleurImpossible,
            grand = $"{a.Symbole} × {b.Symbole}",
            titre = "Pas de liaison ionique",
            sousTitre = $"{a.Nom} et {b.Nom}",
            corps = texte,
        };
    }

    /// <summary>
    /// Deux atomes collés en mode covalent qui ne peuvent pas se lier : celui (ou ceux) qui n'a plus d'électron à partager,
    /// et pourquoi. moleculeX / moleculeY : formule de leur molécule si elle est complète (sinon null).
    /// </summary>
    public static Explication CovalenteImpossible(ElementChimique a, int valenceA, int liaisonsA, string moleculeA,
                                                  ElementChimique b, int valenceB, int liaisonsB, string moleculeB)
    {
        string Raison(ElementChimique e, int valence, int liaisons, string molecule)
        {
            if (valence <= 0)
                return $"{e.Symbole} ({e.Nom.ToLowerInvariant()}) est un gaz noble : sa couche externe est déjà pleine, il ne partage aucun électron.";
            string atome = "un atome " + De(e.Nom.ToLowerInvariant());
            string texte = $"{e.Symbole} a déjà {liaisons} liaison{S(liaisons)} : c'est son maximum, {atome} ne partage " +
                           (valence == 1 ? "qu'un électron" : $"que {valence} électrons") + ". Sa couche externe est complète.";
            if (molecule != null) texte += $"\nLa molécule {molecule} est complète : elle ne forme plus de liaison covalente.";
            return texte;
        }
        bool saturéA = valenceA - liaisonsA <= 0, saturéB = valenceB - liaisonsB <= 0;
        string corps = string.Format(Titre, "Pourquoi ?");
        if (saturéA) corps += Raison(a, valenceA, liaisonsA, moleculeA) + "\n";
        if (saturéB && !(a == b && saturéA && moleculeA == moleculeB && liaisonsA == liaisonsB)) corps += Raison(b, valenceB, liaisonsB, moleculeB) + "\n";
        corps += "Une liaison covalente demande que <b>chacun</b> des deux atomes ait encore un électron célibataire à mettre en commun.\n\n" +
                 string.Format(Titre, "Que faire ?") +
                 "Approche un atome qui a encore de la place (son étiquette dit « incomplète »), ou ajoute-en un depuis le tableau. " +
                 "Pour défaire une liaison, écarte franchement ses deux atomes.";
        return new Explication
        {
            type = "impossible", couleur = CouleurImpossible,
            grand = $"{a.Symbole} × {b.Symbole}",
            titre = "Pas de liaison",
            sousTitre = $"{a.Nom} et {b.Nom}",
            corps = corps,
        };
    }

    /// <summary>« d'hydrogène », « de carbone ».</summary>
    static string De(string nom) => "aeiouyhéèêâîô".IndexOf(char.ToLowerInvariant(nom.Length > 0 ? nom[0] : 'x')) >= 0 ? "d'" + nom : "de " + nom;

    static ElementChimique Element(IonAtomController ion) =>
        ElementsChimiques.Trouver(ion.elementName) ?? ElementsChimiques.Trouver(ion.elementSymbol);

    // ---------------------------------------------------------------- hydrogène

    /// <summary>Mode d'emploi du mode liaison hydrogène, affiché quand on le choisit.</summary>
    public static Explication GuideHydrogene()
    {
        string corps =
            string.Format(Titre, "Le principe") +
            "Une liaison hydrogène n'unit pas deux atomes : c'est une <b>attraction entre deux molécules</b>. " +
            "Le H d'une molécule, lié à un atome très électronégatif (O, N ou F), est attiré par le O, N ou F d'une molécule voisine.\n\n" +
            string.Format(Titre, "1. Construis une molécule") +
            "Clique O, puis H deux fois. Rapproche chaque H du O : deux liaisons covalentes se forment, c'est une molécule d'eau H<sub>2</sub>O.\n\n" +
            string.Format(Titre, "2. Construis-en une deuxième") +
            "Même chose : O, H, H. (On peut aussi faire HF avec F et H, ou NH<sub>3</sub> avec N et trois H.)\n\n" +
            string.Format(Titre, "3. Approche-les") +
            "Une molécule complète se déplace d'un bloc : attrape un de ses atomes et approche un de ses H du O de l'autre molécule. " +
            "Des pointillés bleus apparaissent : c'est la liaison hydrogène.";
        return new Explication
        {
            type = "guide_hydrogene", couleur = CouleurHydrogene,
            grand = "H···O",
            titre = "Liaison hydrogène",
            sousTitre = "mode d'emploi",
            corps = corps,
        };
    }

    /// <summary>Après une molécule complète en mode liaison hydrogène : la suite.</summary>
    public static string SuiteHydrogene(int moleculesCompletes, bool porteHPolarise) =>
        "\n\n" + string.Format(Titre, "Pour la liaison hydrogène") +
        (!porteHPolarise
            ? "Cette molécule n'a pas de H lié à O, N ou F : elle ne fera pas de liaison hydrogène. Construis plutôt H<sub>2</sub>O, NH<sub>3</sub> ou HF."
            : moleculesCompletes < 2
                ? "Construis maintenant une deuxième molécule, puis approche un de ses H de l'atome O, N ou F de celle-ci."
                : "Attrape une molécule (elle se déplace d'un bloc) et approche un de ses H du O, N ou F de l'autre : des pointillés bleus apparaîtront.");

    /// <param name="porteur">Atome qui porte le H (O, N ou F de la première molécule).</param>
    /// <param name="accepteur">Atome qui attire le H (O, N ou F de l'autre molécule).</param>
    public static Explication Hydrogene(ElementChimique porteur, string formuleDonneur, ElementChimique accepteur, string formuleAccepteur)
    {
        var h = ElementsChimiques.Trouver("H");
        float dchi = porteur.Electronegativite - h.Electronegativite;
        string comment = string.Format(Titre, "Comment ?") +
            $"Le H de la molécule {formuleDonneur}, lié à {porteur.Symbole}, est attiré par un doublet non liant du {accepteur.Symbole} " +
            $"de l'autre molécule ({formuleAccepteur}). Les pointillés le rappellent : ce n'est pas un partage d'électrons, " +
            "c'est une attraction <b>entre deux molécules</b>.\n";
        string pourquoi = string.Format(Titre, "Pourquoi ?") +
            $"{porteur.Symbole} est très électronégatif (χ = {ElementsChimiques.Nombre(porteur.Electronegativite)}, " +
            $"Δχ avec H = {ElementsChimiques.Nombre(dchi)}) : il tire vers lui le doublet de la liaison {porteur.Symbole}–H. " +
            "Le H se retrouve presque « nu », avec une charge partielle δ+.\n" +
            $"{accepteur.Symbole} porte une charge partielle δ− et des doublets non liants : il attire ce H δ+.\n";
        string enJeu = string.Format(Titre, "Ce qui est en jeu") +
            "Énergie : environ 20 kJ/mol, soit une vingtaine de fois moins qu'une liaison covalente O–H (463 kJ/mol). " +
            "Elle se forme et se rompt facilement.\n" +
            "Pourtant, elle explique que l'eau bout à 100 °C (et non vers −80 °C comme sans elle), que la glace flotte, " +
            "et elle relie les deux brins de l'ADN.";
        return new Explication
        {
            type = "hydrogene", couleur = CouleurHydrogene,
            grand = $"{porteur.Symbole}–H···{accepteur.Symbole}",
            titre = "Liaison hydrogène",
            sousTitre = $"entre {formuleDonneur} et {formuleAccepteur}",
            corps = comment + "\n" + pourquoi + "\n" + enJeu,
        };
    }

    /// <summary>Panneau du début d'un défi : objectif, consigne, indice, cases utiles.</summary>
    public static Explication Defi(string niveau, int numero, int total, string objectif, string consigne, string indice, string[] elements) => new Explication
    {
        type = "defi", couleur = new Color(1f, 0.78f, 0.34f),
        grand = $"{numero}/{total}",
        titre = $"Défi {numero}",
        sousTitre = $"Défis · niveau {niveau}",
        corps = string.Format(Titre, "Objectif") + objectif + "\n\n" +
                string.Format(Titre, "Comment faire") + consigne +
                (elements.Length > 0 ? " Seules les cases utiles clignotent sur le tableau (" + string.Join(", ", elements) + ")." : "") + "\n\n" +
                string.Format(Titre, "Indice") + indice + "\n\n" +
                string.Format(Titre, "Score") + SpriteEtoiles.Texte(3) + " si tu réussis sans l'indice de secours (il arrive au bout de 2 minutes) " +
                "et sans liaison refusée (2 erreurs sont permises). Une étoile de moins pour chacun.\n\n" +
                "<color=#9FB0C8>Le jeu vérifie tout seul : dès que c'est réussi, tu passes au défi suivant. " +
                "Bouton Menu : pause.</color>",
    };

    /// <summary>Fin d'un niveau de défis : étoiles de chaque défi (meilleur score) et total.</summary>
    public static Explication NiveauTermine(string niveau, IList<(string nom, int etoiles)> defis, int total, int max, string suite) => new Explication
    {
        type = "niveau_termine", couleur = new Color(0.49f, 0.99f, 0.54f),
        grand = $"{total}/{max}",
        titre = total == max ? "Score parfait !" : $"Niveau {niveau} terminé",
        sousTitre = $"Défis · niveau {niveau}",
        corps = string.Format(Titre, "Ton bilan") +
                string.Join("\n", defis.Select(d => SpriteEtoiles.Texte(d.etoiles) + "  " + (d.etoiles > 0 ? d.nom : $"<color=#9FB0C8>{d.nom} (pas encore réussi)</color>"))) +
                "\n\n" + string.Format(Titre, "Total") + $"{SpriteEtoiles.Une} {total} étoiles sur {max}\n\n" + suite,
    };

    // ---------------------------------------------------------------- réactions

    /// <summary>
    /// Bilan d'énergie d'une réaction : total des liaisons cassées et formées (kJ/mol) et détail, ex. « 2 × H–H (436) + 1 × O=O (498) ».
    /// Une énergie non nulle dans la liste remplace celle de la table (ex. C=O dans CO₂ : 799).
    /// </summary>
    public static (int casser, int former, string detailCasser, string detailFormer) BilanEnergie(
        IEnumerable<(ElementChimique a, ElementChimique b, int ordre, int energie)> cassees,
        IEnumerable<(ElementChimique a, ElementChimique b, int ordre, int energie)> formees)
    {
        (int total, string detail) Somme(IEnumerable<(ElementChimique a, ElementChimique b, int ordre, int energie)> liaisons)
        {
            var groupes = liaisons
                .Select(l => (nom: NomLiaison(l.a, l.b, l.ordre), e: l.energie > 0 ? l.energie : Energie(l.a, l.b, l.ordre) ?? 0))
                .GroupBy(x => (x.nom, x.e)).Select(g => (g.Key.nom, g.Key.e, n: g.Count())).ToList();
            return (groupes.Sum(g => g.n * g.e), string.Join(" + ", groupes.Select(g => $"{g.n} × {g.nom} ({g.e})")));
        }
        var c = Somme(cassees);
        var f = Somme(formees);
        return (c.total, f.total, c.detail, f.detail);
    }

    static string NomLiaison(ElementChimique a, ElementChimique b, int ordre)
    {
        string trait = ordre >= 3 ? "≡" : ordre == 2 ? "=" : "–";
        // H toujours en second (O–H, N–H, C–H), sinon dans l'ordre de la formule
        var paire = new[] { a.Symbole, b.Symbole }.OrderBy(s => s == "H" ? 1 : 0).ThenBy(s => s, System.StringComparer.Ordinal).ToArray();
        return paire[0] + trait + paire[1];
    }

    /// <summary>Après une réaction : ce qui s'est passé, conservation des atomes, bilan d'énergie, dans la vie.</summary>
    public static Explication Reaction(string nom, string equation, string anecdote, string detailCasser, int casser,
                                       string detailFormer, int former, Dictionary<string, int> atomes, string exces)
    {
        int delta = former - casser;
        // Ordre de Hill (C, puis H, puis les autres) : « 1 C, 4 H et 4 O »
        var termes = atomes.OrderBy(kv => kv.Key == "C" ? 0 : kv.Key == "H" ? 1 : 2).ThenBy(kv => kv.Key, System.StringComparer.Ordinal)
                           .Select(kv => $"{kv.Value} {kv.Key}").ToList();
        string liste = termes.Count > 1 ? string.Join(", ", termes.Take(termes.Count - 1)) + " et " + termes.Last() : termes.FirstOrDefault();
        string corps =
            string.Format(Titre, "Ce qui s'est passé") +
            "L'étincelle a apporté l'énergie nécessaire pour casser les liaisons des réactifs. Les atomes libérés se sont " +
            "aussitôt réassociés autrement : de nouvelles liaisons, de nouvelles molécules, les produits.\n\n" +
            string.Format(Titre, "Rien ne se perd, rien ne se crée") +
            $"Avant : {liste}. Après : {liste}. Ce sont les mêmes atomes, simplement réarrangés : c'est pour cela qu'une " +
            "équation doit être équilibrée (Lavoisier, 1789).\n\n" +
            string.Format(Titre, "Bilan d'énergie") +
            $"Casser : {detailCasser} = {casser} kJ/mol (il faut les fournir)\n" +
            $"Former : {detailFormer} = {former} kJ/mol (ils sont libérés)\n" +
            (delta >= 0
                ? $"Les nouvelles liaisons sont plus solides : {delta} kJ/mol libérés. La réaction est <b>exothermique</b>, elle dégage de la chaleur."
                : $"Les nouvelles liaisons sont moins solides : {-delta} kJ/mol absorbés. La réaction est <b>endothermique</b>, elle refroidit son entourage.") +
            "\n\n" + string.Format(Titre, "Dans la vie") + anecdote +
            (exces != null ? $"\n\n<color=#9FB0C8>{exces} n'a pas réagi : il était en excès.</color>" : "");
        return new Explication
        {
            type = "reaction", couleur = new Color(1f, 0.62f, 0.26f),
            grand = equation.Split('→').Last().Trim(),   // les produits : l'équation entière ne tient pas dans la colonne
            titre = nom,
            sousTitre = equation + (delta >= 0 ? $"\nexothermique : {delta} kJ/mol libérés" : $"\nendothermique : {-delta} kJ/mol absorbés"),
            corps = corps,
        };
    }

    /// <summary>Mode d'emploi du mode Réactions chimiques.</summary>
    public static Explication GuideReactions() => new Explication
    {
        type = "guide_reactions", couleur = new Color(1f, 0.62f, 0.26f),
        grand = "A + B → C",
        titre = "Réactions chimiques",
        sousTitre = "mode d'emploi",
        corps = string.Format(Titre, "Le principe") +
                "Une réaction chimique, ce n'est pas construire une molécule atome par atome : ce sont des molécules entières " +
                "(les réactifs) dont les liaisons se cassent, puis dont les atomes se regroupent autrement pour former " +
                "de nouvelles molécules (les produits). Aucun atome n'apparaît ni ne disparaît.\n\n" +
                string.Format(Titre, "1. Choisis une réaction") +
                "Dans la liste devant toi. Les réactifs apparaissent tout prêts : une molécule de chaque.\n\n" +
                string.Format(Titre, "2. Équilibre l'équation") +
                "Compte les atomes de chaque côté de la flèche. Ajoute des molécules avec les boutons « + » de la paillasse ; " +
                "jette celles en trop dans la corbeille.\n\n" +
                string.Format(Titre, "3. Rapproche-les") +
                "Une molécule se déplace d'un bloc. Quand tout y est, une étincelle jaune apparaît ; s'il manque une molécule, " +
                "une étiquette te dit laquelle.\n\n" +
                string.Format(Titre, "4. Touche l'étincelle") +
                "Elle apporte l'énergie qui casse les liaisons. Observe les mêmes atomes se réarranger.",
    };

    /// <summary>Après le choix d'une réaction : les réactifs sont là, il faut équilibrer.</summary>
    /// <summary>Explication d'une réaction acide-base : échange d'un proton H⁺ entre l'acide et la base.</summary>
    public static Explication AcideBase(string nom, string equation, string anecdote, string acide, string basique,
                                        string acideApres, string baseApres, string donneur, string accepteur,
                                        Dictionary<string, int> atomes, string exces)
    {
        var termes = atomes.OrderBy(kv => kv.Key == "C" ? 0 : kv.Key == "H" ? 1 : 2).ThenBy(kv => kv.Key, System.StringComparer.Ordinal)
                           .Select(kv => $"{kv.Value} {kv.Key}").ToList();
        string liste = termes.Count > 1 ? string.Join(", ", termes.Take(termes.Count - 1)) + " et " + termes.Last() : termes.FirstOrDefault();
        string corps =
            string.Format(Titre, "Ce qui s'est passé") +
            $"{acide} a cédé un proton H<sup>+</sup> (un atome d'hydrogène sans son électron) à {basique}. " +
            $"La liaison {donneur}–H s'est cassée, mais {donneur} a gardé les deux électrons de la liaison : {acide} est devenu {acideApres}. " +
            $"Le doublet non liant de {accepteur} (les points roses) s'est mis en commun avec le proton et forme la nouvelle liaison {accepteur}–H : " +
            $"{basique} est devenu {baseApres}.\n\n" +
            string.Format(Titre, "Acide et base (Brønsted, 1923)") +
            "Un <b>acide</b> est une espèce qui peut céder un proton H<sup>+</sup>. Une <b>base</b> est une espèce qui peut le capter, " +
            "grâce à un doublet non liant. Une réaction acide-base est un simple échange de proton : pas besoin d'étincelle, " +
            "elle se fait dès que les deux espèces se rencontrent (en vrai, dans l'eau).\n\n" +
            string.Format(Titre, "Rien ne se perd, rien ne se crée") +
            $"Avant : {liste}. Après : {liste}. Les charges aussi se conservent : il y a autant de charges + que de charges − " +
            "de chaque côté de l'équation.\n\n" +
            string.Format(Titre, "Dans la vie") + anecdote +
            (exces != null ? $"\n\n<color=#9FB0C8>{exces} n'a pas réagi : il était en excès.</color>" : "");
        return new Explication
        {
            type = "reaction", couleur = new Color(0.5f, 0.85f, 1f),
            grand = equation.Split('→').Last().Trim(),
            titre = nom,
            sousTitre = equation + "\nréaction acide-base : échange d'un proton H<sup>+</sup>",
            corps = corps,
        };
    }

    public static Explication ReactionChoisie(string nom, string squelette) => new Explication
    {
        type = "reaction_choisie", couleur = new Color(1f, 0.62f, 0.26f),
        grand = "?",
        titre = nom,
        sousTitre = squelette + " : à équilibrer",
        corps = string.Format(Titre, "Les réactifs sont prêts") +
                "Une molécule de chaque est posée sur la paillasse, déjà formée : ici, on ne construit pas les molécules, " +
                "on les fait réagir.\n\n" +
                string.Format(Titre, "Mais l'équation n'est pas équilibrée") +
                $"{squelette} : compte les atomes de chaque sorte à gauche et à droite de la flèche. Ils doivent être " +
                "aussi nombreux des deux côtés, car une réaction ne crée ni ne détruit d'atomes.\n\n" +
                string.Format(Titre, "À toi") +
                "Ajoute les molécules qui manquent avec les boutons « + », rapproche-les, puis touche l'étincelle.",
    };

    static string S(int n) => n > 1 ? "s" : "";
}
