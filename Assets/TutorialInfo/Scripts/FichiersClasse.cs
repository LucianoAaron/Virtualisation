using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using UnityEngine;

/// <summary>
/// Échanges de fichiers entre l'enseignant et le casque, par câble USB (dossier de l'application sur le casque,
/// Android/data/…/files) :
///  - import de la liste de classe : « eleves.txt » ou « eleves.csv », un élève par ligne. Accepte un export de tableur
///    (colonnes Nom / Prénom séparées par ; , ou tabulation, avec ou sans ligne de titres), en UTF-8, UTF-16 ou
///    Windows-1252 (le « CSV » d'Excel en français) ;
///  - export des résultats en vrai classeur Excel (.xlsx) : une ligne par élève, totaux par niveau, étoiles défi par défi.
/// Un fichier LISEZ-MOI.txt explique la marche à suivre dans ce même dossier.
/// </summary>
public static class FichiersClasse
{
    public const int LongueurNomMax = 24;
    const string LisezMoi = "LISEZ-MOI.txt";

    static string dossierTest;

    /// <summary>Dossier d'échange (sur le casque : /storage/emulated/0/Android/data/&lt;application&gt;/files).</summary>
    public static string Dossier => dossierTest ?? Application.persistentDataPath;

    /// <summary>Dossier tel que l'enseignant le voit depuis son ordinateur.</summary>
    public static string DossierAffiche
    {
        get
        {
            string d = Dossier.Replace('\\', '/');
            int i = d.IndexOf("Android/data/", StringComparison.Ordinal);
            return i >= 0 ? d.Substring(i) : d;
        }
    }

    /// <summary>Pour les tests : dossier séparé, vidé.</summary>
    public static void PourTests(string dossier)
    {
        dossierTest = dossier;
        if (dossier == null) return;
        if (Directory.Exists(dossier)) Directory.Delete(dossier, true);
        Directory.CreateDirectory(dossier);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AuLancement()
    {
        try { PreparerDossier(); }
        catch (Exception e) { Debug.LogWarning("[FichiersClasse] " + e.Message); }
    }

    /// <summary>Crée le dossier et son mode d'emploi, pour que l'enseignant le trouve en branchant le casque.</summary>
    public static void PreparerDossier()
    {
        Directory.CreateDirectory(Dossier);
        string chemin = Path.Combine(Dossier, LisezMoi);
        if (File.Exists(chemin)) return;
        File.WriteAllText(chemin, string.Join("\r\n", new[]
        {
            "Virtual Chimie : échanges avec l'enseignant",
            "",
            "Branchez le casque à l'ordinateur avec un câble USB, puis dans le casque acceptez l'accès aux fichiers.",
            "Ce dossier se trouve dans : " + DossierAffiche,
            "",
            "LISTE DE CLASSE",
            "Déposez ici un fichier « eleves.txt » ou « eleves.csv » : un élève par ligne (prénom, ou nom et prénom).",
            "Un export de tableur convient : les colonnes « Nom » et « Prénom » sont reconnues, les numéros ignorés.",
            "Dans le casque : Défis > Enseignant > Élèves > « Importer une liste ». Les élèves déjà présents ne sont pas ajoutés deux fois.",
            "",
            "RÉSULTATS",
            "Dans le casque : Défis > Enseignant > Élèves > « Exporter (Excel) ».",
            "Le fichier « resultats_date_heure.xlsx » apparaît ici : copiez-le sur l'ordinateur et ouvrez-le avec Excel, LibreOffice ou Google Sheets.",
            "Si le fichier n'apparaît pas tout de suite, débranchez puis rebranchez le câble.",
        }) + "\r\n", new UTF8Encoding(true));
        SignalerAuPC(chemin);
    }

    // ---------- Import de la liste ----------

    /// <summary>Fichier de liste le plus récent (eleves, élèves, classe ou liste, en .txt ou .csv), ou null.</summary>
    public static string TrouverListe()
    {
        if (!Directory.Exists(Dossier)) return null;
        return Directory.GetFiles(Dossier)
            .Where(f =>
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                string nom = SansAccents(Path.GetFileNameWithoutExtension(f).ToLowerInvariant());
                return (ext == ".txt" || ext == ".csv") && (nom.StartsWith("eleve") || nom.StartsWith("classe") || nom.StartsWith("liste"));
            })
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    /// <summary>Ajoute à la liste les élèves du fichier ; renvoie le message pour l'enseignant.</summary>
    public static string Importer()
    {
        string fichier = TrouverListe();
        if (fichier == null)
        {
            try { PreparerDossier(); } catch (Exception) { }
            return "Aucune liste trouvée : dépose « eleves.txt » ou « eleves.csv » (un élève par ligne) dans le dossier ci-dessous.";
        }
        List<string> noms;
        try { noms = LireNoms(File.ReadAllBytes(fichier)); }
        catch (Exception e) { return $"Impossible de lire « {Path.GetFileName(fichier)} » : {e.Message}"; }
        if (noms.Count == 0) return $"« {Path.GetFileName(fichier)} » ne contient aucun nom.";
        int ajoutes = 0, deja = 0;
        foreach (string n in noms)
            if (Eleves.Ajouter(n, out _) != null) ajoutes++;
            else deja++;
        Debug.Log($"[FichiersClasse] Import de {fichier} : {ajoutes} ajoutés, {deja} déjà présents.");
        return $"« {Path.GetFileName(fichier)} » : {Pluriel(ajoutes, "élève ajouté", "élèves ajoutés")}" +
               (deja > 0 ? $", {deja} déjà dans la liste" : "") + ".";
    }

    /// <summary>Noms d'élèves lus dans le contenu d'un fichier texte ou CSV.</summary>
    public static List<string> LireNoms(byte[] octets)
    {
        var noms = new List<string>();
        var vus = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
        int colPrenom = -1, colNom = -1;
        bool premiere = true;
        foreach (string brute in Decoder(octets).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
        {
            if (brute.Trim().Length == 0) continue;
            char sep = brute.Contains(';') ? ';' : brute.Contains('\t') ? '\t' : brute.Contains(',') ? ',' : '\0';
            var cellules = (sep == '\0' ? new[] { brute } : brute.Split(sep)).Select(c => c.Trim().Trim('"').Trim()).ToArray();

            // Ligne de titres : repère les colonnes Prénom et Nom, puis passe à la suivante
            if (premiere)
            {
                premiere = false;
                var titres = cellules.Select(c => SansAccents(c.ToLowerInvariant())).ToArray();
                if (titres.Any(EstTitre))
                {
                    colPrenom = Array.FindIndex(titres, t => t.StartsWith("prenom") || t == "first name" || t == "firstname");
                    colNom = Array.FindIndex(titres, t => t == "nom" || t == "nom de famille" || t == "last name" || t == "lastname" || t == "name");
                    continue;
                }
            }

            string nom;
            if (colPrenom >= 0 || colNom >= 0)
                nom = string.Join(" ", new[] { colPrenom, colNom }.Where(i => i >= 0 && i < cellules.Length).Select(i => Nettoyer(cellules[i])).Where(c => c.Length > 0));
            else
                nom = string.Join(" ", cellules.Select(Nettoyer).Where(c => c.Count(char.IsLetter) >= 2).Take(2));
            nom = Nettoyer(nom);
            if (nom.Split(' ').Length > 4) continue;   // une phrase (titre du document), pas un nom
            if (nom.Length > LongueurNomMax) nom = nom.Substring(0, LongueurNomMax).TrimEnd(' ', '-', '\'');
            if (nom.Length > 0 && vus.Add(nom)) noms.Add(nom);
        }
        return noms;
    }

    static bool EstTitre(string t) =>
        t == "nom" || t.StartsWith("nom ") || t.Contains("prenom") || t == "eleve" || t == "eleves" || t == "name" || t == "first name" || t == "last name" || t == "nom de famille" || t == "classe";

    /// <summary>Garde lettres, espaces, traits d'union, apostrophes et points ; pas de chiffres ni de symboles.</summary>
    static string Nettoyer(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormC))
        {
            char x = c == '’' || c == '`' ? '\'' : c;
            if (char.IsLetter(x) || x == '-' || x == '\'' || x == '.') sb.Append(x);
            else if (char.IsWhiteSpace(x) && sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
        }
        return sb.ToString().Trim(' ', '-', '\'', '.');
    }

    static string SansAccents(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    /// <summary>UTF-8 (avec ou sans BOM), UTF-16 (« Texte Unicode » d'Excel), sinon Windows-1252 (CSV d'Excel en français).</summary>
    public static string Decoder(byte[] o)
    {
        if (o.Length >= 3 && o[0] == 0xEF && o[1] == 0xBB && o[2] == 0xBF) return Encoding.UTF8.GetString(o, 3, o.Length - 3);
        if (o.Length >= 2 && o[0] == 0xFF && o[1] == 0xFE) return Encoding.Unicode.GetString(o, 2, o.Length - 2);
        if (o.Length >= 2 && o[0] == 0xFE && o[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(o, 2, o.Length - 2);
        try { return new UTF8Encoding(false, true).GetString(o); }
        catch (DecoderFallbackException) { }
        // Windows-1252 : comme Latin-1, sauf 0x80-0x9F (le casque n'a pas forcément les tables d'encodage de .NET)
        const string de80a9F = "€\u0081‚ƒ„…†‡ˆ‰Š‹Œ\u008DŽ\u008F\u0090‘’“”•–—˜™š›œ\u009DžŸ";
        var sb = new StringBuilder(o.Length);
        foreach (byte b in o) sb.Append(b >= 0x80 && b <= 0x9F ? de80a9F[b - 0x80] : (char)b);
        return sb.ToString();
    }

    // ---------- Export des résultats ----------

    /// <summary>Écrit le classeur des résultats ; renvoie le message pour l'enseignant (chemin du fichier dans <paramref name="chemin"/>).</summary>
    public static string Exporter(out string chemin)
    {
        chemin = null;
        var lignes = new List<object[]>();
        var titres = new List<object> { "Élève", "Défis réussis", "Étoiles" };
        for (int n = 0; n < Defis.Niveaux.Length; n++)
        {
            titres.Add($"{Defis.Niveaux[n].nom} : défis réussis (sur {Defis.DefisDe(n).Length})");
            titres.Add($"{Defis.Niveaux[n].nom} : étoiles (sur {Defis.EtoilesMax(n)})");
        }
        var defis = Enumerable.Range(0, Defis.Niveaux.Length).SelectMany(n => Defis.DefisDe(n).Select(d => (n, d))).ToList();
        foreach (var (n, d) in defis) titres.Add($"{Defis.Niveaux[n].nom} · {d.nom}");
        lignes.Add(titres.ToArray());

        var eleves = Eleves.Liste.Select(e => (e.id, e.nom)).ToList();
        bool inviteAJoue = defis.Any(x => Defis.Etoiles(x.d.id, Eleves.Invite) > 0);
        if (inviteAJoue || eleves.Count == 0) eleves.Add((Eleves.Invite, "Invité (sans profil)"));
        foreach (var (id, nom) in eleves)
        {
            var l = new List<object> { nom };
            int niveaux = Defis.Niveaux.Length;
            l.Add(Enumerable.Range(0, niveaux).Sum(n => Defis.ReussisNiveau(n, id)));
            l.Add(Enumerable.Range(0, niveaux).Sum(n => Defis.EtoilesNiveau(n, id)));
            for (int n = 0; n < niveaux; n++) { l.Add(Defis.ReussisNiveau(n, id)); l.Add(Defis.EtoilesNiveau(n, id)); }
            foreach (var (_, d) in defis) l.Add(Defis.Etoiles(d.id, id));
            lignes.Add(l.ToArray());
        }

        try
        {
            Directory.CreateDirectory(Dossier);
            chemin = Path.Combine(Dossier, $"resultats_{DateTime.Now:yyyy-MM-dd_HH'h'mm}.xlsx");
            EcrireClasseur(chemin, "Résultats", lignes);
            SignalerAuPC(chemin);
        }
        catch (Exception e)
        {
            Debug.LogError("[FichiersClasse] Export impossible : " + e);
            return "Export impossible : " + e.Message;
        }
        Debug.Log($"[FichiersClasse] Résultats exportés : {chemin}");
        return $"Résultats enregistrés dans « {Path.GetFileName(chemin)} » ({Pluriel(lignes.Count - 1, "ligne", "lignes")}).";
    }

    static string Pluriel(int n, string un, string plusieurs) => $"{n} {(n > 1 ? plusieurs : un)}";

    /// <summary>Classeur .xlsx minimal (Office Open XML) : titres en gras sur fond bleu clair, première ligne et première colonne figées.</summary>
    public static void EcrireClasseur(string chemin, string feuille, List<object[]> lignes)
    {
        const string xml = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n";
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        int colonnes = lignes.Max(l => l.Length);

        var feuilleXml = new StringBuilder(xml);
        feuilleXml.Append($"<worksheet xmlns=\"{ns}\"><sheetViews><sheetView workbookViewId=\"0\">")
                  .Append("<pane xSplit=\"1\" ySplit=\"1\" topLeftCell=\"B2\" activePane=\"bottomRight\" state=\"frozen\"/></sheetView></sheetViews><cols>")
                  .Append($"<col min=\"1\" max=\"1\" width=\"26\" customWidth=\"1\"/>");
        if (colonnes > 1) feuilleXml.Append($"<col min=\"2\" max=\"{colonnes}\" width=\"14\" customWidth=\"1\"/>");
        feuilleXml.Append("</cols><sheetData>");
        for (int r = 0; r < lignes.Count; r++)
        {
            feuilleXml.Append(r == 0 ? $"<row r=\"1\" ht=\"48\" customHeight=\"1\">" : $"<row r=\"{r + 1}\">");
            for (int c = 0; c < lignes[r].Length; c++)
            {
                string reference = Colonne(c) + (r + 1);
                string style = r == 0 ? " s=\"1\"" : c == 0 ? " s=\"2\"" : "";
                object v = lignes[r][c];
                if (v is int || v is float || v is double)
                    feuilleXml.Append($"<c r=\"{reference}\"{style}><v>{Convert.ToString(v, CultureInfo.InvariantCulture)}</v></c>");
                else
                    feuilleXml.Append($"<c r=\"{reference}\"{style} t=\"inlineStr\"><is><t>{SecurityElement.Escape(v?.ToString() ?? "")}</t></is></c>");
            }
            feuilleXml.Append("</row>");
        }
        feuilleXml.Append("</sheetData></worksheet>");

        var parties = new (string nom, string contenu)[]
        {
            ("[Content_Types].xml", xml + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>"),
            ("_rels/.rels", xml + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                $"<Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"),
            ("xl/workbook.xml", xml + $"<workbook xmlns=\"{ns}\" xmlns:r=\"{rel}\"><sheets>" +
                $"<sheet name=\"{SecurityElement.Escape(feuille)}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"),
            ("xl/_rels/workbook.xml.rels", xml + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                $"<Relationship Id=\"rId1\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                $"<Relationship Id=\"rId2\" Type=\"{rel}/styles\" Target=\"styles.xml\"/></Relationships>"),
            ("xl/styles.xml", xml + $"<styleSheet xmlns=\"{ns}\">" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDCE6F1\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"3\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/></cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>"),
            ("xl/worksheets/sheet1.xml", feuilleXml.ToString()),
        };

        string temporaire = chemin + ".part";
        using (var flux = File.Create(temporaire))
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Create))
            foreach (var (nom, contenu) in parties)
                using (var w = new StreamWriter(zip.CreateEntry(nom, System.IO.Compression.CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                    w.Write(contenu);
        if (File.Exists(chemin)) File.Delete(chemin);
        File.Move(temporaire, chemin);
    }

    static string Colonne(int i)
    {
        string s = "";
        for (i++; i > 0; i = (i - 1) / 26) s = (char)('A' + (i - 1) % 26) + s;
        return s;
    }

    /// <summary>Sur Android, un fichier écrit par l'application n'apparaît sur l'ordinateur (câble USB) qu'une fois indexé.</summary>
    static void SignalerAuPC(string chemin)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var joueur = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activite = joueur.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                IntPtr classe = AndroidJNI.FindClass("android/media/MediaScannerConnection");
                IntPtr methode = AndroidJNI.GetStaticMethodID(classe, "scanFile",
                    "(Landroid/content/Context;[Ljava/lang/String;[Ljava/lang/String;Landroid/media/MediaScannerConnection$OnScanCompletedListener;)V");
                IntPtr chemins = AndroidJNIHelper.ConvertToJNIArray(new[] { chemin });
                var args = new jvalue[4];
                args[0].l = activite.GetRawObject();
                args[1].l = chemins;
                AndroidJNI.CallStaticVoidMethod(classe, methode, args);
                AndroidJNI.DeleteLocalRef(chemins);
                AndroidJNI.DeleteLocalRef(classe);
            }
        }
        catch (Exception e) { Debug.LogWarning("[FichiersClasse] Indexation du fichier impossible : " + e.Message); }
#endif
    }
}
