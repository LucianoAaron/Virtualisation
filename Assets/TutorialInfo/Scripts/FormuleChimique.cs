using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Formules et noms des molécules (liaisons covalentes) et des composés ioniques formés par le joueur.
/// Les formules sont en texte riche TextMeshPro (indices en &lt;sub&gt;, charges en &lt;sup&gt;).
/// </summary>
public static class FormuleChimique
{
    // Formule usuelle -> nom. La clé de recherche est la formule de Hill, calculée au chargement :
    // l'ordre dans lequel le joueur assemble les atomes n'a pas d'importance.
    static readonly (string formule, string nom)[] Molecules =
    {
        ("H2", "dihydrogène"), ("O2", "dioxygène"), ("N2", "diazote"), ("F2", "difluor"), ("Cl2", "dichlore"),
        ("Br2", "dibrome"), ("I2", "diiode"), ("O3", "ozone"),
        ("H2O", "eau"), ("H2O2", "peroxyde d'hydrogène"), ("CO2", "dioxyde de carbone"), ("CO", "monoxyde de carbone"),
        ("CH4", "méthane"), ("C2H6", "éthane"), ("C2H4", "éthylène"), ("C2H2", "acétylène"), ("C3H8", "propane"),
        ("NH3", "ammoniac"), ("N2H4", "hydrazine"), ("N2H2", "diazène"), ("NH2Cl", "chloramine"), ("HCN", "cyanure d'hydrogène"),
        ("C2N2", "cyanogène"),
        ("HF", "fluorure d'hydrogène"), ("HCl", "chlorure d'hydrogène"), ("HBr", "bromure d'hydrogène"), ("HI", "iodure d'hydrogène"),
        ("H2S", "sulfure d'hydrogène"), ("H2Se", "séléniure d'hydrogène"), ("PH3", "phosphine"), ("AsH3", "arsine"),
        ("SiH4", "silane"), ("GeH4", "germane"), ("BH3", "borane"),
        ("CH2O", "méthanal"), ("CH4O", "méthanol"), ("C2H6O", "éthanol"), ("CH2O2", "acide méthanoïque"),
        ("CH3F", "fluorométhane"), ("CH3Cl", "chlorométhane"), ("CH2Cl2", "dichlorométhane"), ("CHCl3", "chloroforme"),
        ("CCl4", "tétrachlorure de carbone"), ("CF4", "tétrafluorure de carbone"),
        ("NO", "monoxyde d'azote"), ("NO2", "dioxyde d'azote"), ("N2O", "protoxyde d'azote"),
        ("SO2", "dioxyde de soufre"), ("SO3", "trioxyde de soufre"), ("CS2", "disulfure de carbone"),
        ("PCl3", "trichlorure de phosphore"), ("PF3", "trifluorure de phosphore"), ("NF3", "trifluorure d'azote"),
        ("NCl3", "trichlorure d'azote"), ("BF3", "trifluorure de bore"), ("BCl3", "trichlorure de bore"),
        ("OF2", "difluorure d'oxygène"), ("Cl2O", "monoxyde de dichlore"), ("HOCl", "acide hypochloreux"),
        ("SiO2", "dioxyde de silicium"), ("SiF4", "tétrafluorure de silicium"), ("SiCl4", "tétrachlorure de silicium"),
        ("SCl2", "dichlorure de soufre"), ("XeF2", "difluorure de xénon"),
        ("ClF", "fluorure de chlore"), ("BrCl", "chlorure de brome"), ("ICl", "chlorure d'iode"), ("IBr", "bromure d'iode"),
    };

    // Nom de l'anion formé par un élément (composés ioniques)
    static readonly Dictionary<string, string> NomsAnions = new Dictionary<string, string>
    {
        { "F", "fluorure" }, { "Cl", "chlorure" }, { "Br", "bromure" }, { "I", "iodure" },
        { "O", "oxyde" }, { "S", "sulfure" }, { "Se", "séléniure" }, { "Te", "tellurure" }, { "N", "nitrure" },
    };

    static Dictionary<string, (string formule, string nom)> parHill;

    /// <summary>Description d'une molécule covalente : formule usuelle et nom (null si inconnu).</summary>
    public static (string formule, string nom) Molecule(IEnumerable<ElementChimique> atomes)
    {
        var compte = Compter(atomes.Where(e => e != null).Select(e => e.Symbole));
        if (compte.Count == 0) return ("?", null);
        Charger();
        string hill = Hill(compte);
        if (parHill.TryGetValue(hill, out var connue)) return (Indices(connue.formule), connue.nom);
        return (Indices(hill), null);
    }

    /// <summary>
    /// Description d'un groupe d'ions. Il est <c>complet</c> quand il est neutre ET que chaque ion a une charge
    /// usuelle (Mg⁺ + Cl⁻ est neutre mais pas fini : le magnésium forme Mg²⁺). Sinon : les ions présents,
    /// la charge totale et le composé final qu'on peut former.
    /// </summary>
    public static (string formule, string nom, int charge, string conseil, bool complet) Ionique(IEnumerable<(ElementChimique element, int charge)> ions)
    {
        var liste = ions.Where(i => i.element != null).ToList();
        if (liste.Count == 0) return ("?", null, 0, null, false);
        int total = liste.Sum(i => i.charge);
        var cations = liste.Where(i => i.charge > 0).GroupBy(i => (i.element, i.charge)).ToList();
        var anions = liste.Where(i => i.charge < 0).GroupBy(i => (i.element, i.charge)).ToList();
        bool stables = liste.All(i => i.charge != 0 && i.element.Charges.Contains(i.charge));

        if (total == 0 && stables)
        {
            // Formule réduite : cations puis anions, indices divisés par leur PGCD
            var groupes = cations.Concat(anions).ToList();
            int pgcd = groupes.Select(g => g.Count()).Aggregate(Pgcd);
            string formule = string.Concat(groupes.Select(g => g.Key.element.Symbole + Indice(g.Count() / pgcd)));
            string nom = cations.Count == 1 && anions.Count == 1 ? NomIonique(cations[0].Key.element, cations[0].Key.charge, anions[0].Key.element) : null;
            return (formule, nom, 0, null, true);
        }

        string ionsPresents = string.Join(" + ", cations.Concat(anions)
            .Select(g => (g.Count() > 1 ? g.Count() + " " : "") + g.Key.element.Symbole + ElementsChimiques.ExposantCharge(g.Key.charge)));
        string conseil = null;
        var elemCation = cations.Select(g => g.Key.element).Distinct().ToList();
        var elemAnion = anions.Select(g => g.Key.element).Distinct().ToList();
        if (elemCation.Count == 1 && elemAnion.Count == 1)
        {
            // Composé final avec les charges usuelles (la première de la fiche : Fe²⁺, Cu²⁺, O²⁻…)
            var cat = elemCation[0];
            var an = elemAnion[0];
            int qc = cat.Charges.FirstOrDefault(c => c > 0), qa = an.Charges.FirstOrDefault(c => c < 0);
            if (qc > 0 && qa < 0)
            {
                int p = Pgcd(qc, -qa);
                string neutre = cat.Symbole + Indice(-qa / p) + an.Symbole + Indice(qc / p);
                string nom = NomIonique(cat, qc, an);
                conseil = $"Composé final : {neutre}{(nom != null ? " (" + nom + ")" : "")}";
            }
        }
        return (ionsPresents, null, total, conseil, false);
    }

    static string NomIonique(ElementChimique cation, int charge, ElementChimique anion)
    {
        if (!NomsAnions.TryGetValue(anion.Symbole, out string nomAnion)) return null;
        // Plusieurs charges possibles (fer II / fer III) : on précise la charge en chiffres romains
        string romain = cation.Charges.Length > 1 ? $" ({Romain(charge)})" : "";
        return $"{nomAnion} {cation.DeNom()}{romain}";
    }

    static string Romain(int n) => n >= 1 && n <= 7 ? new[] { "I", "II", "III", "IV", "V", "VI", "VII" }[n - 1] : n.ToString();

    // ---------- Formules ----------

    static void Charger()
    {
        if (parHill != null) return;
        parHill = new Dictionary<string, (string, string)>();
        foreach (var (formule, nom) in Molecules)
        {
            var compte = new Dictionary<string, int>();
            foreach (Match m in Regex.Matches(formule, @"([A-Z][a-z]?)(\d*)"))
            {
                int n = m.Groups[2].Value.Length > 0 ? int.Parse(m.Groups[2].Value) : 1;
                compte[m.Groups[1].Value] = (compte.TryGetValue(m.Groups[1].Value, out int c) ? c : 0) + n;
            }
            parHill[Hill(compte)] = (formule, nom);
        }
    }

    static Dictionary<string, int> Compter(IEnumerable<string> symboles)
    {
        var compte = new Dictionary<string, int>();
        foreach (string s in symboles) compte[s] = (compte.TryGetValue(s, out int n) ? n : 0) + 1;
        return compte;
    }

    /// <summary>Notation de Hill : C, puis H, puis les autres par ordre alphabétique (tout alphabétique sans carbone).</summary>
    static string Hill(Dictionary<string, int> compte)
    {
        var sb = new StringBuilder();
        IEnumerable<string> ordre = compte.Keys.OrderBy(k => k, System.StringComparer.Ordinal);
        if (compte.ContainsKey("C"))
            ordre = new[] { "C", "H" }.Where(compte.ContainsKey).Concat(ordre.Where(k => k != "C" && k != "H"));
        foreach (string s in ordre) sb.Append(s).Append(compte[s] > 1 ? compte[s].ToString() : "");
        return sb.ToString();
    }

    /// <summary>Clé de comparaison d'une formule écrite (ex. "H2O" -> notation de Hill "H2O", "NH3" -> "H3N").</summary>
    public static string CleHill(string formule)
    {
        if (string.IsNullOrEmpty(formule)) return null;
        var compte = new Dictionary<string, int>();
        foreach (Match m in Regex.Matches(formule, @"([A-Z][a-z]?)(\d*)"))
        {
            int n = m.Groups[2].Value.Length > 0 ? int.Parse(m.Groups[2].Value) : 1;
            compte[m.Groups[1].Value] = (compte.TryGetValue(m.Groups[1].Value, out int c) ? c : 0) + n;
        }
        return Hill(compte);
    }

    /// <summary>Clé de comparaison d'un ensemble d'atomes ; <paramref name="reduire"/> divise par le PGCD (cristal Na₂Cl₂ = NaCl).</summary>
    public static string CleHill(IEnumerable<ElementChimique> atomes, bool reduire = false)
    {
        var compte = Compter(atomes.Where(e => e != null).Select(e => e.Symbole));
        if (compte.Count == 0) return null;
        if (reduire)
        {
            int p = compte.Values.Aggregate(Pgcd);
            compte = compte.ToDictionary(kv => kv.Key, kv => kv.Value / p);
        }
        return Hill(compte);
    }

    static string Indice(int n) => n > 1 ? $"<sub>{n}</sub>" : "";
    static string Indices(string formule) => Regex.Replace(formule, @"(\d+)", "<sub>$1</sub>");
    static int Pgcd(int a, int b) { while (b != 0) { int t = b; b = a % b; a = t; } return System.Math.Abs(a); }
}
