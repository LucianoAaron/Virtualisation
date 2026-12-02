using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>Famille chimique d'un élément (couleur et libellé de la fiche).</summary>
public enum FamilleChimique
{
    MetalAlcalin, AlcalinoTerreux, MetalTransition, MetalPauvre, Metalloide,
    NonMetal, Halogene, GazNoble, Lanthanide, Actinide, Inconnue
}

/// <summary>Une fiche d'élément : tout ce que le jeu sait d'un élément, au même endroit.</summary>
public class ElementChimique
{
    public int Z;
    public string Symbole;
    public string Nom;                 // nom français affiché (avec accents)
    public string NomAnglais;
    public string Masse;               // u ; entre crochets : nombre de masse de l'isotope le plus stable
    public int Groupe;                 // 1 à 18 ; 0 pour les lanthanides et actinides (bloc f)
    public int Periode;
    public FamilleChimique Famille;
    public float Electronegativite;    // Pauling ; 0 = non définie (gaz nobles légers, superlourds)
    public string Configuration;       // notation abrégée, ex. "[He] 2s2 2p4"
    public string Etat;                // à 25 °C : solide, liquide, gaz, inconnu
    public int ValenceCovalente;       // nombre usuel de liaisons covalentes (0 = ne fait pas de liaison covalente dans le jeu)
    public int[] Charges;              // charges des ions courants, la plus fréquente d'abord (vide = pas d'ion courant)
    public float RayonAtomique;        // pm (utilisé seulement pour le rapport de taille à l'ionisation)
    public float RayonIonique;         // pm ; 0 = l'élément ne fait pas de liaison ionique dans le jeu

    /// <summary>Électrons de la couche externe pour les blocs s et p ; -1 pour les blocs d et f (notion moins simple).</summary>
    public int ElectronsValence =>
        Z == 2 ? 2 : Groupe == 1 || Groupe == 2 ? Groupe : Groupe >= 13 ? Groupe - 10 : -1;

    public bool Covalent => ValenceCovalente > 0;
    public bool Ionique => RayonIonique > 0f && Charges.Length > 0 && Electronegativite > 0f;
    /// <summary>Ion étudié au collège / lycée : seuls ceux-là sont proposés (clignotent) en mode liaison ionique.</summary>
    public bool IoniqueEnCours => Ionique && ElementsChimiques.IonsDuProgramme.Contains(Symbole);
    public bool Cation => Charges.Length > 0 && Charges[0] > 0;
    public bool Anion => Charges.Length > 0 && Charges[0] < 0;

    /// <summary>"de sodium" / "d'aluminium" (élision devant voyelle et h muet).</summary>
    public string DeNom()
    {
        string n = Nom.ToLowerInvariant();
        char c = ElementsChimiques.SansAccents(n)[0];
        return ("aeiouyh".IndexOf(c) >= 0 ? "d'" : "de ") + n;
    }

    public string LibelleFamille => ElementsChimiques.LibelleFamille(Famille);
    public string ConfigurationRiche => ElementsChimiques.Exposants(Configuration);
}

/// <summary>
/// Fiche unique des 118 éléments. Tous les scripts passent par ici pour retrouver un élément,
/// quel que soit le nom employé (case du tableau, prefab, ancien script en anglais…) :
///   ElementsChimiques.Trouver("Oxygen"), Trouver("Oxygène"), Trouver("O") -> même fiche.
/// </summary>
public static class ElementsChimiques
{
    // Z | symbole | nom | nom anglais | autres noms (;) | masse | χ | configuration | état | valence covalente | charges (;) | r atomique | r ionique
    // Rayons ioniques de Shannon (pm), renseignés pour les éléments qui forment des ions dans le jeu.
    const string Donnees = @"
1|H|Hydrogène|Hydrogen||1.008|2.20|1s2|g|1|||
2|He|Hélium|Helium||4.0026|0|1s2|g|0|||
3|Li|Lithium|Lithium||6.94|0.98|[He] 2s1|s|0|+1|152|76
4|Be|Béryllium|Beryllium|berillium|9.0122|1.57|[He] 2s2|s|0|+2|112|45
5|B|Bore|Boron||10.81|2.04|[He] 2s2 2p1|s|3|||
6|C|Carbone|Carbon||12.011|2.55|[He] 2s2 2p2|s|4|||
7|N|Azote|Nitrogen||14.007|3.04|[He] 2s2 2p3|g|3|-3|71|146
8|O|Oxygène|Oxygen||15.999|3.44|[He] 2s2 2p4|g|2|-2|66|140
9|F|Fluor|Fluorine|Fluore|18.998|3.98|[He] 2s2 2p5|g|1|-1|64|133
10|Ne|Néon|Neon||20.180|0|[He] 2s2 2p6|g|0|||
11|Na|Sodium|Sodium||22.990|0.93|[Ne] 3s1|s|0|+1|186|102
12|Mg|Magnésium|Magnesium||24.305|1.31|[Ne] 3s2|s|0|+2|160|72
13|Al|Aluminium|Aluminum||26.982|1.61|[Ne] 3s2 3p1|s|0|+3|143|54
14|Si|Silicium|Silicon||28.085|1.90|[Ne] 3s2 3p2|s|4|||
15|P|Phosphore|Phosphorus||30.974|2.19|[Ne] 3s2 3p3|s|3|||
16|S|Soufre|Sulfur|Sulphur|32.06|2.58|[Ne] 3s2 3p4|s|2|-2|104|184
17|Cl|Chlore|Chlorine||35.45|3.16|[Ne] 3s2 3p5|g|1|-1|99|181
18|Ar|Argon|Argon||39.948|0|[Ne] 3s2 3p6|g|0|||
19|K|Potassium|Potassium||39.098|0.82|[Ar] 4s1|s|0|+1|227|138
20|Ca|Calcium|Calcium||40.078|1.00|[Ar] 4s2|s|0|+2|197|100
21|Sc|Scandium|Scandium||44.956|1.36|[Ar] 3d1 4s2|s|0|+3|162|75
22|Ti|Titane|Titanium||47.867|1.54|[Ar] 3d2 4s2|s|0|+4|147|61
23|V|Vanadium|Vanadium||50.942|1.63|[Ar] 3d3 4s2|s|0|+3|134|64
24|Cr|Chrome|Chromium||51.996|1.66|[Ar] 3d5 4s1|s|0|+3|128|62
25|Mn|Manganèse|Manganese||54.938|1.55|[Ar] 3d5 4s2|s|0|+2|127|83
26|Fe|Fer|Iron||55.845|1.83|[Ar] 3d6 4s2|s|0|+2;+3|126|78
27|Co|Cobalt|Cobalt||58.933|1.88|[Ar] 3d7 4s2|s|0|+2|125|75
28|Ni|Nickel|Nickel||58.693|1.91|[Ar] 3d8 4s2|s|0|+2|124|69
29|Cu|Cuivre|Copper||63.546|1.90|[Ar] 3d10 4s1|s|0|+2;+1|128|73
30|Zn|Zinc|Zinc||65.38|1.65|[Ar] 3d10 4s2|s|0|+2|134|74
31|Ga|Gallium|Gallium||69.723|1.81|[Ar] 3d10 4s2 4p1|s|0|+3|135|62
32|Ge|Germanium|Germanium||72.630|2.01|[Ar] 3d10 4s2 4p2|s|4|||
33|As|Arsenic|Arsenic||74.922|2.18|[Ar] 3d10 4s2 4p3|s|3|||
34|Se|Sélénium|Selenium||78.971|2.55|[Ar] 3d10 4s2 4p4|s|2|-2|117|198
35|Br|Brome|Bromine||79.904|2.96|[Ar] 3d10 4s2 4p5|l|1|-1|114|196
36|Kr|Krypton|Krypton||83.798|3.00|[Ar] 3d10 4s2 4p6|g|0|||
37|Rb|Rubidium|Rubidium||85.468|0.82|[Kr] 5s1|s|0|+1|248|152
38|Sr|Strontium|Strontium|Strontinum|87.62|0.95|[Kr] 5s2|s|0|+2|215|118
39|Y|Yttrium|Yttrium||88.906|1.22|[Kr] 4d1 5s2|s|0|+3|180|90
40|Zr|Zirconium|Zirconium|Zicronium|91.224|1.33|[Kr] 4d2 5s2|s|0|+4|160|72
41|Nb|Niobium|Niobium||92.906|1.6|[Kr] 4d4 5s1|s|0|+5|146|64
42|Mo|Molybdène|Molybdenum|Molybden|95.95|2.16|[Kr] 4d5 5s1|s|0|+6|139|59
43|Tc|Technétium|Technetium||[98]|1.9|[Kr] 4d5 5s2|s|0|+7||
44|Ru|Ruthénium|Ruthenium||101.07|2.2|[Kr] 4d7 5s1|s|0|+3||
45|Rh|Rhodium|Rhodium||102.91|2.28|[Kr] 4d8 5s1|s|0|+3||
46|Pd|Palladium|Palladium||106.42|2.20|[Kr] 4d10|s|0|+2||
47|Ag|Argent|Silver||107.87|1.93|[Kr] 4d10 5s1|s|0|+1|144|115
48|Cd|Cadmium|Cadmium||112.41|1.69|[Kr] 4d10 5s2|s|0|+2|151|95
49|In|Indium|Indium||114.82|1.78|[Kr] 4d10 5s2 5p1|s|0|+3|167|80
50|Sn|Étain|Tin||118.71|1.96|[Kr] 4d10 5s2 5p2|s|0|+2;+4|140|118
51|Sb|Antimoine|Antimony||121.76|2.05|[Kr] 4d10 5s2 5p3|s|3|||
52|Te|Tellure|Tellurium||127.60|2.1|[Kr] 4d10 5s2 5p4|s|2|-2|137|221
53|I|Iode|Iodine||126.90|2.66|[Kr] 4d10 5s2 5p5|s|1|-1|133|220
54|Xe|Xénon|Xenon||131.29|2.6|[Kr] 4d10 5s2 5p6|g|2|||
55|Cs|Césium|Caesium|Cesium|132.91|0.79|[Xe] 6s1|s|0|+1|265|167
56|Ba|Baryum|Barium||137.33|0.89|[Xe] 6s2|s|0|+2|222|135
57|La|Lanthane|Lanthanum||138.91|1.10|[Xe] 5d1 6s2|s|0|+3|187|103
58|Ce|Cérium|Cerium||140.12|1.12|[Xe] 4f1 5d1 6s2|s|0|+3;+4|182|101
59|Pr|Praséodyme|Praseodymium|Praseodym|140.91|1.13|[Xe] 4f3 6s2|s|0|+3|182|99
60|Nd|Néodyme|Neodymium|Neodym|144.24|1.14|[Xe] 4f4 6s2|s|0|+3|181|98
61|Pm|Prométhium|Promethium||[145]|1.13|[Xe] 4f5 6s2|s|0|+3|183|97
62|Sm|Samarium|Samarium||150.36|1.17|[Xe] 4f6 6s2|s|0|+3|180|96
63|Eu|Europium|Europium||151.96|1.2|[Xe] 4f7 6s2|s|0|+3;+2|180|95
64|Gd|Gadolinium|Gadolinium||157.25|1.2|[Xe] 4f7 5d1 6s2|s|0|+3|180|94
65|Tb|Terbium|Terbium||158.93|1.2|[Xe] 4f9 6s2|s|0|+3|177|92
66|Dy|Dysprosium|Dysprosium||162.50|1.22|[Xe] 4f10 6s2|s|0|+3|178|91
67|Ho|Holmium|Holmium||164.93|1.23|[Xe] 4f11 6s2|s|0|+3|176|90
68|Er|Erbium|Erbium||167.26|1.24|[Xe] 4f12 6s2|s|0|+3|176|89
69|Tm|Thulium|Thulium||168.93|1.25|[Xe] 4f13 6s2|s|0|+3|176|88
70|Yb|Ytterbium|Ytterbium||173.05|1.1|[Xe] 4f14 6s2|s|0|+3;+2|176|87
71|Lu|Lutécium|Lutetium||174.97|1.27|[Xe] 4f14 5d1 6s2|s|0|+3|174|86
72|Hf|Hafnium|Hafnium||178.49|1.3|[Xe] 4f14 5d2 6s2|s|0|+4|159|71
73|Ta|Tantale|Tantalum||180.95|1.5|[Xe] 4f14 5d3 6s2|s|0|+5|146|64
74|W|Tungstène|Tungsten||183.84|2.36|[Xe] 4f14 5d4 6s2|s|0|+6|139|60
75|Re|Rhénium|Rhenium||186.21|1.9|[Xe] 4f14 5d5 6s2|s|0|+7||
76|Os|Osmium|Osmium||190.23|2.2|[Xe] 4f14 5d6 6s2|s|0|+4||
77|Ir|Iridium|Iridium||192.22|2.20|[Xe] 4f14 5d7 6s2|s|0|+3||
78|Pt|Platine|Platinum||195.08|2.28|[Xe] 4f14 5d9 6s1|s|0|+2||
79|Au|Or|Gold||196.97|2.54|[Xe] 4f14 5d10 6s1|s|0|+3;+1||
80|Hg|Mercure|Mercury||200.59|2.00|[Xe] 4f14 5d10 6s2|l|0|+2|151|102
81|Tl|Thallium|Thallium||204.38|1.62|[Xe] 4f14 5d10 6s2 6p1|s|0|+1|170|150
82|Pb|Plomb|Lead||207.2|2.33|[Xe] 4f14 5d10 6s2 6p2|s|0|+2|175|119
83|Bi|Bismuth|Bismuth||208.98|2.02|[Xe] 4f14 5d10 6s2 6p3|s|0|+3||
84|Po|Polonium|Polonium||[209]|2.0|[Xe] 4f14 5d10 6s2 6p4|s|0|||
85|At|Astate|Astatine||[210]|2.2|[Xe] 4f14 5d10 6s2 6p5|s|0|||
86|Rn|Radon|Radon||[222]|2.2|[Xe] 4f14 5d10 6s2 6p6|g|0|||
87|Fr|Francium|Francium||[223]|0.7|[Rn] 7s1|s|0|+1|270|180
88|Ra|Radium|Radium||[226]|0.9|[Rn] 7s2|s|0|+2|215|148
89|Ac|Actinium|Actinium||[227]|1.1|[Rn] 6d1 7s2|s|0|+3||
90|Th|Thorium|Thorium||232.04|1.3|[Rn] 6d2 7s2|s|0|+4||
91|Pa|Protactinium|Protactinium||231.04|1.5|[Rn] 5f2 6d1 7s2|s|0|+5||
92|U|Uranium|Uranium||238.03|1.38|[Rn] 5f3 6d1 7s2|s|0|+6;+4||
93|Np|Neptunium|Neptunium||[237]|1.36|[Rn] 5f4 6d1 7s2|s|0|+5||
94|Pu|Plutonium|Plutonium||[244]|1.28|[Rn] 5f6 7s2|s|0|+4||
95|Am|Américium|Americium||[243]|1.13|[Rn] 5f7 7s2|s|0|+3||
96|Cm|Curium|Curium||[247]|1.28|[Rn] 5f7 6d1 7s2|s|0|+3||
97|Bk|Berkélium|Berkelium||[247]|1.3|[Rn] 5f9 7s2|s|0|+3||
98|Cf|Californium|Californium||[251]|1.3|[Rn] 5f10 7s2|s|0|+3||
99|Es|Einsteinium|Einsteinium||[252]|1.3|[Rn] 5f11 7s2|s|0|+3||
100|Fm|Fermium|Fermium||[257]|1.3|[Rn] 5f12 7s2|?|0|||
101|Md|Mendélévium|Mendelevium||[258]|1.3|[Rn] 5f13 7s2|?|0|||
102|No|Nobélium|Nobelium||[259]|1.3|[Rn] 5f14 7s2|?|0|||
103|Lr|Lawrencium|Lawrencium||[266]|1.3|[Rn] 5f14 7s2 7p1|?|0|||
104|Rf|Rutherfordium|Rutherfordium||[267]|0|[Rn] 5f14 6d2 7s2|?|0|||
105|Db|Dubnium|Dubnium||[268]|0|[Rn] 5f14 6d3 7s2|?|0|||
106|Sg|Seaborgium|Seaborgium||[269]|0|[Rn] 5f14 6d4 7s2|?|0|||
107|Bh|Bohrium|Bohrium||[270]|0|[Rn] 5f14 6d5 7s2|?|0|||
108|Hs|Hassium|Hassium||[269]|0|[Rn] 5f14 6d6 7s2|?|0|||
109|Mt|Meitnérium|Meitnerium||[278]|0|[Rn] 5f14 6d7 7s2|?|0|||
110|Ds|Darmstadtium|Darmstadtium||[281]|0|[Rn] 5f14 6d8 7s2|?|0|||
111|Rg|Roentgenium|Roentgenium||[282]|0|[Rn] 5f14 6d9 7s2|?|0|||
112|Cn|Copernicium|Copernicium||[285]|0|[Rn] 5f14 6d10 7s2|?|0|||
113|Nh|Nihonium|Nihonium|Ununtrium|[286]|0|[Rn] 5f14 6d10 7s2 7p1|?|0|||
114|Fl|Flérovium|Flerovium||[289]|0|[Rn] 5f14 6d10 7s2 7p2|?|0|||
115|Mc|Moscovium|Moscovium|Ununpentium|[290]|0|[Rn] 5f14 6d10 7s2 7p3|?|0|||
116|Lv|Livermorium|Livermorium||[293]|0|[Rn] 5f14 6d10 7s2 7p4|?|0|||
117|Ts|Tennesse|Tennessine|Ununseptium|[294]|0|[Rn] 5f14 6d10 7s2 7p5|?|0|||
118|Og|Oganesson|Oganesson|Ununoctium|[294]|0|[Rn] 5f14 6d10 7s2 7p6|?|0|||
";

    /// <summary>
    /// Ions proposés en mode liaison ionique (programme de collège / lycée). Les autres éléments qui forment des ions
    /// (lanthanides, métaux de transition rares…) gardent leurs données, mais ne clignotent pas.
    /// </summary>
    public static readonly HashSet<string> IonsDuProgramme = new HashSet<string>
    {
        "Li", "Na", "K", "Mg", "Ca", "Ba", "Al", "Fe", "Cu", "Zn", "Ag",   // cations
        "F", "Cl", "Br", "I", "O", "S", "N",                               // anions
    };

    static readonly int[] DebutPeriode = { 1, 3, 11, 19, 37, 55, 87, 119 };
    static readonly HashSet<int> NonMetaux = new HashSet<int> { 1, 6, 7, 8, 15, 16, 34 };
    static readonly HashSet<int> Metalloides = new HashSet<int> { 5, 14, 32, 33, 51, 52 };
    static readonly HashSet<int> MetauxPauvres = new HashSet<int> { 13, 31, 49, 50, 81, 82, 83, 84 };

    static ElementChimique[] tous;
    static Dictionary<string, ElementChimique> parNom;
    static Dictionary<string, ElementChimique> parSymbole;

    /// <summary>Les 118 éléments, rangés par numéro atomique (Tous[0] = hydrogène).</summary>
    public static IReadOnlyList<ElementChimique> Tous { get { Charger(); return tous; } }

    public static ElementChimique ParZ(int z) { Charger(); return z >= 1 && z <= tous.Length ? tous[z - 1] : null; }

    /// <summary>Retrouve un élément par son nom (français, anglais, variantes du projet, accents et casse ignorés) ou son symbole.</summary>
    public static ElementChimique Trouver(string nomOuSymbole)
    {
        if (string.IsNullOrWhiteSpace(nomOuSymbole)) return null;
        Charger();
        string s = nomOuSymbole.Trim();
        if (parNom.TryGetValue(Cle(s), out var e)) return e;
        if (parSymbole.TryGetValue(s, out e)) return e;
        // Noms suffixés par le jeu ("Oxygen_2", "Hydrogen(Clone)")
        string racine = Regex.Replace(s, @"(\(Clone\)|_\d+)+$", "");
        return racine != s ? Trouver(racine) : null;
    }

    /// <summary>Vrai si les deux noms désignent le même élément.</summary>
    public static bool MemeElement(string a, string b)
    {
        var ea = Trouver(a);
        return ea != null && ea == Trouver(b);
    }

    static void Charger()
    {
        if (tous != null) return;
        var liste = new List<ElementChimique>();
        parNom = new Dictionary<string, ElementChimique>();
        parSymbole = new Dictionary<string, ElementChimique>();
        foreach (string ligne in Donnees.Split('\n'))
        {
            string l = ligne.Trim();
            if (l.Length == 0) continue;
            string[] c = l.Split('|');
            var e = new ElementChimique
            {
                Z = int.Parse(c[0]),
                Symbole = c[1],
                Nom = c[2],
                NomAnglais = c[3],
                Masse = c[5],
                Electronegativite = Flottant(c[6]),
                Configuration = c[7],
                Etat = c[8] == "g" ? "gaz" : c[8] == "l" ? "liquide" : c[8] == "s" ? "solide" : "inconnu",
                ValenceCovalente = int.Parse(c[9]),
                Charges = c[10].Length == 0 ? new int[0] : c[10].Split(';').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray(),
                RayonAtomique = Flottant(c[11]),
                RayonIonique = Flottant(c[12]),
            };
            e.Periode = System.Array.FindLastIndex(DebutPeriode, d => d <= e.Z) + 1;
            e.Groupe = Groupe(e.Z, e.Periode);
            e.Famille = Famille(e);
            liste.Add(e);

            foreach (string nom in new[] { e.Nom, e.NomAnglais }.Concat(c[4].Split(';')))
                if (nom.Length > 0) parNom[Cle(nom)] = e;
            parSymbole[e.Symbole] = e;
        }
        tous = liste.ToArray();
    }

    static float Flottant(string s) => s.Length == 0 ? 0f : float.Parse(s, CultureInfo.InvariantCulture);

    static int Groupe(int z, int periode)
    {
        int o = z - DebutPeriode[periode - 1];
        switch (periode)
        {
            case 1: return z == 1 ? 1 : 18;
            case 2: case 3: return o < 2 ? o + 1 : o + 11;
            case 4: case 5: return o + 1;
            default: return o < 2 ? o + 1 : o < 17 ? 0 : o - 13;
        }
    }

    static FamilleChimique Famille(ElementChimique e)
    {
        if (e.Z >= 109) return FamilleChimique.Inconnue;
        if (e.Groupe == 0) return e.Periode == 6 ? FamilleChimique.Lanthanide : FamilleChimique.Actinide;
        if (NonMetaux.Contains(e.Z)) return FamilleChimique.NonMetal;
        if (Metalloides.Contains(e.Z)) return FamilleChimique.Metalloide;
        if (MetauxPauvres.Contains(e.Z)) return FamilleChimique.MetalPauvre;
        if (e.Groupe == 1) return FamilleChimique.MetalAlcalin;
        if (e.Groupe == 2) return FamilleChimique.AlcalinoTerreux;
        if (e.Groupe == 17) return FamilleChimique.Halogene;
        if (e.Groupe == 18) return FamilleChimique.GazNoble;
        return FamilleChimique.MetalTransition;
    }

    public static string LibelleFamille(FamilleChimique f)
    {
        switch (f)
        {
            case FamilleChimique.MetalAlcalin: return "Métal alcalin";
            case FamilleChimique.AlcalinoTerreux: return "Métal alcalino-terreux";
            case FamilleChimique.MetalTransition: return "Métal de transition";
            case FamilleChimique.MetalPauvre: return "Métal pauvre";
            case FamilleChimique.Metalloide: return "Métalloïde";
            case FamilleChimique.NonMetal: return "Non-métal";
            case FamilleChimique.Halogene: return "Halogène";
            case FamilleChimique.GazNoble: return "Gaz noble";
            case FamilleChimique.Lanthanide: return "Lanthanide";
            case FamilleChimique.Actinide: return "Actinide";
            default: return "Propriétés chimiques inconnues";
        }
    }

    // ---------- Texte ----------

    /// <summary>Minuscules sans accents : "Oxygène" -> "oxygene".</summary>
    public static string SansAccents(string s)
    {
        var sb = new StringBuilder();
        foreach (char ch in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    static string Cle(string nom) => SansAccents(nom.Trim().ToLowerInvariant());

    /// <summary>"[He] 2s2 2p4" -> "[He] 2s<sup>2</sup> 2p<sup>4</sup>" (texte riche TextMeshPro).</summary>
    public static string Exposants(string configuration) =>
        Regex.Replace(configuration, @"(\d[spdf])(\d+)", "$1<sup>$2</sup>");

    /// <summary>Charge en exposant : +2 -> "²⁺" écrit "<sup>2+</sup>", -1 -> "<sup>-</sup>".</summary>
    public static string ExposantCharge(int charge)
    {
        if (charge == 0) return "";
        int n = System.Math.Abs(charge);
        return $"<sup>{(n > 1 ? n.ToString() : "")}{(charge > 0 ? "+" : "-")}</sup>";
    }

    /// <summary>Nombre à la française : 3.44 -> "3,44".</summary>
    public static string Nombre(float v, string format = "0.##") => v.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>"15.999" -> "15,999 u" ; "[98]" -> "[98] (isotope le plus stable)".</summary>
    public static string MasseAffichee(ElementChimique e) =>
        e.Masse.StartsWith("[") ? $"{e.Masse} u (isotope le plus stable)" : $"{e.Masse.Replace('.', ',')} u";
}
