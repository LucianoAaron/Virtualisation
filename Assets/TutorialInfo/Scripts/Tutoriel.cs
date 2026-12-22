using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Tutoriel de prise en main : les gestes de base, un par un, chacun validé quand le joueur l'a vraiment fait.
///  0. bienvenue (premier appui sur un bouton) ; 1. marcher jusqu'au disque vert ; 2. pivoter au joystick droit ;
///  3. ouvrir le menu ; 4. choisir « Visualiser un atome » ; 5. faire apparaître H ; 6. attraper puis poser l'atome ; 7. fin.
/// Un panneau suit le regard (sous les yeux, sans masquer le tableau) ; une flèche montre ce qu'il faut viser.
/// Se lance tout seul au premier lancement (ou à chaque lancement, selon le réglage enseignant), et depuis le menu.
/// </summary>
public class Tutoriel : MonoBehaviour
{
    const string CleFait = "VirtualChimie.TutorielFait";
    public const int Derniere = 7;
    const float DelaiAideEtape = 25f;   // s : au-delà, le bouton « Étape suivante » apparaît
    const float DureeBravo = 0.9f;
    const float Largeur = 0.82f, Hauteur = 0.42f;

    static Tutoriel instance;

    MenuManager menu;
    int etape = -1;
    float debutEtape, finBravo = -1f;
    bool tenu;                    // étape 6 : l'atome a été attrapé
    float rotationCumulee;        // étape 2
    float lacetPrecedent;
    Vector3 departMarche;         // étape 1
    Vector3 cibleMarche;

    GameObject panneau, fleche, disque, boutonPrincipal, boutonSuivant;
    TextMeshPro texteEntete, texteTitre, texteCorps, texteBravo;

    // ---------- État (aussi pour les tests) ----------

    public static bool Actif => instance != null && instance.etape >= 0;
    public static int Etape => instance != null ? instance.etape : -1;
    public static string Titre => Actif ? instance.texteTitre.text : null;
    public static string Corps => Actif ? instance.texteCorps.text : null;
    public static Transform Panneau => Actif ? instance.panneau.transform : null;
    public static Vector3? CibleMarche => Actif && instance.etape == 1 ? instance.cibleMarche : (Vector3?)null;
    /// <summary>Ce que montre la flèche en ce moment (null : pas de flèche).</summary>
    public static Vector3? PointeFleche => Actif && instance.fleche.activeSelf ? instance.fleche.transform.position : (Vector3?)null;
    /// <summary>Pour les tests : fait comme si l'étape durait depuis ce nombre de secondes.</summary>
    public static void SimulerAttente(float secondes) { if (Actif) instance.debutEtape = Time.time - secondes; }
    public static bool BoutonSuivantVisible => Actif && instance.boutonSuivant != null && instance.boutonSuivant.activeSelf;

    /// <summary>L'élève qui a le casque l'a déjà terminé ou passé.</summary>
    public static bool Fait
    {
        get => PlayerPrefs.GetInt(Eleves.ClePour(CleFait, Eleves.Courant), 0) == 1;
        set { PlayerPrefs.SetInt(Eleves.ClePour(CleFait, Eleves.Courant), value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>Élève supprimé de la liste.</summary>
    public static void Oublier(int eleve) => PlayerPrefs.DeleteKey(Eleves.ClePour(CleFait, eleve));

    /// <summary>Faut-il le lancer au démarrage de l'application ? (réglage enseignant : première fois, toujours, jamais)</summary>
    public static bool ALancerAuDemarrage =>
        Enseignant.TutorielAuLancement == 1 || (Enseignant.TutorielAuLancement == 0 && !Fait);

    /// <summary>Zone du panneau, que les fiches d'explication évitent de couvrir.</summary>
    public static (Vector3 centre, float rayon, float poids)? Zone =>
        Actif ? (instance.panneau.transform.position, Largeur * 0.55f, 1f) : ((Vector3, float, float)?)null;

    // ---------- Lancement ----------

    /// <summary>Au démarrage de l'application : lance le tutoriel si besoin, une fois le suivi de la tête en place.</summary>
    public static void AuDemarrage(MenuManager m)
    {
        if (!ALancerAuDemarrage) return;
        Creer();
        instance.StartCoroutine(instance.DemarrerApres(m, 1.2f));
    }

    /// <summary>Quand un élève vient de choisir son prénom : lance son tutoriel s'il le faut (même réglage qu'au démarrage).</summary>
    public static bool LancerSiBesoin(MenuManager m)
    {
        if (!ALancerAuDemarrage) return false;
        Demarrer(m);
        return true;
    }

    System.Collections.IEnumerator DemarrerApres(MenuManager m, float delai)
    {
        yield return new WaitForSeconds(delai);
        if (!Actif && !Defis.Ouvert) Demarrer(m);
    }

    /// <summary>Lance (ou relance) le tutoriel : l'activité en cours est arrêtée, la scène vidée, le menu caché.</summary>
    public static void Demarrer(MenuManager m)
    {
        Creer();
        instance.menu = m;
        if (m != null) m.OnQuitterClicked();
        instance.Construire();
        instance.Aller(0);
        Debug.Log("[Tutoriel] Démarré.");
    }

    /// <summary>« Passer le tutoriel » : il ne se relancera plus tout seul, le menu réapparaît.</summary>
    public static void Passer()
    {
        if (!Actif) return;
        Fait = true;
        var m = instance.menu;
        Arreter();
        if (m != null && m.GetCurrentMode() == MenuManager.EAppMode.None && !MenuVisible(m)) m.ToggleMenuVisibility();
        Debug.Log("[Tutoriel] Passé.");
    }

    /// <summary>Ferme le tutoriel sans rien enregistrer (une autre activité a été choisie, par exemple).</summary>
    public static void Arreter()
    {
        if (instance == null || instance.etape < 0) return;
        instance.etape = -1;
        instance.panneau.SetActive(false);
        instance.fleche.SetActive(false);
        instance.disque.SetActive(false);
        BondCompatibilityManager.Instance?.StopAllHighlighting();
    }

    static void Creer()
    {
        if (instance == null) instance = new GameObject("Tutoriel").AddComponent<Tutoriel>();
    }

    static bool MenuVisible(MenuManager m) =>
        (m.menuRoot != null && m.menuRoot.activeSelf) || (m.liaisonSubMenu != null && m.liaisonSubMenu.activeSelf);

    // ---------- Étapes ----------

    void Aller(int e)
    {
        etape = e;
        debutEtape = Time.time;
        finBravo = -1f;
        tenu = false;
        texteBravo.text = "";
        boutonSuivant.SetActive(false);
        fleche.SetActive(false);
        disque.SetActive(false);
        BondCompatibilityManager.Instance?.StopAllHighlighting();

        string titre, corps;
        string bouton = null;
        switch (e)
        {
            case 0:
                titre = "Bienvenue au labo de chimie !";
                corps = "En deux minutes, tu vas apprendre les gestes de base.\n" +
                        "Pour appuyer sur un bouton : vise-le avec le <color=#FFC857>rayon</color> qui sort de ta manette, " +
                        "puis appuie sur la <color=#FFC857>gâchette</color> (sous ton index).\n" +
                        "<size=85%><color=#9FB0C8>Sans manette, avec les mains : vise avec la main et pince le pouce et l'index.</color></size>";
                bouton = "Commencer";
                break;
            case 1:
                titre = "Se déplacer";
                corps = "Pousse le <color=#FFC857>joystick gauche</color> pour marcher jusqu'au <color=#7CFC8A>disque vert</color> posé au sol.";
                PreparerMarche();
                break;
            case 2:
                titre = "Pivoter";
                corps = "Pousse le <color=#FFC857>joystick droit</color> vers la gauche ou vers la droite : tu pivotes d'un cran, " +
                        "sans avoir à te retourner.";
                rotationCumulee = 0f;
                lacetPrecedent = Lacet();
                break;
            case 3:
                titre = "Ouvrir le menu";
                corps = "Appuie sur le <color=#FFC857>bouton Menu</color> de la manette gauche (le petit bouton plat, près de X et Y).\n" +
                        "Avec les mains : tourne ta <color=#FFC857>paume gauche</color> vers toi, puis <color=#FFC857>pince</color> le pouce et l'index.\n" +
                        "<size=85%><color=#9FB0C8>Il ouvre le menu à tout moment ; une activité en cours se met en pause.</color></size>";
                break;
            case 4:
                titre = "Choisir une activité";
                corps = "Vise « <b>Visualiser un atome</b> » dans le menu et appuie sur la <color=#FFC857>gâchette</color>.";
                break;
            case 5:
                titre = "Faire apparaître un atome";
                corps = "Vise la case <b>H</b> (hydrogène), en haut à gauche du tableau périodique, et appuie sur la " +
                        "<color=#FFC857>gâchette</color>. L'atome apparaît, avec sa fiche.";
                BondCompatibilityManager.Instance?.HighlightElements(new[] { "H" });
                break;
            case 6:
                titre = "Attraper un atome";
                corps = "Approche ta main de l'atome (ou vise-le avec le rayon) et serre la <color=#FFC857>poignée</color> " +
                        "(le bouton sous ton majeur). Bouge-le, puis relâche la poignée pour le poser.";
                break;
            default:
                titre = "Bravo, tu es prêt !";
                corps = "Ouvre le menu avec le <color=#FFC857>bouton Menu</color> (ou paume gauche vers toi et pincer) et choisis une activité : " +
                        "<b>Réaliser liaison</b>, <b>Réactions</b> ou <b>Défis</b>.\n" +
                        "<size=85%><color=#9FB0C8>Le tutoriel reste disponible dans le menu.</color></size>";
                bouton = "Terminer";
                break;
        }
        texteEntete.text = e == 0 ? "Tutoriel" : $"Tutoriel · étape {e}/{Derniere}";
        texteTitre.text = $"<b>{titre}</b>";
        texteCorps.text = corps;

        if (boutonPrincipal != null) Destroy(boutonPrincipal);
        boutonPrincipal = null;
        if (bouton != null)
        {
            boutonPrincipal = EtiquetteChimie.Bouton(panneau.transform, "Tuto" + bouton, $"<b>{bouton}</b>",
                new Vector3(0f, -Hauteur / 2f + 0.065f, 0f), new Vector2(0.3f, 0.08f), 0.32f, e == 0 ? (System.Action)(() => Reussir()) : Terminer);
        }
        Recentrer(true);
    }

    void Terminer()
    {
        Fait = true;
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.DefiReussi, panneau.transform.position);
        Arreter();
        Debug.Log("[Tutoriel] Terminé.");
    }

    /// <summary>Étape réussie : « Bien joué ! » un instant, puis la suivante.</summary>
    void Reussir()
    {
        if (finBravo > 0f) return;
        finBravo = Time.time + DureeBravo;
        texteBravo.text = "<color=#7CFC8A><b>Bien joué !</b></color>";
        if (boutonPrincipal != null) boutonPrincipal.SetActive(false);
        fleche.SetActive(false);
        disque.SetActive(false);
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.LiaisonSimple, panneau.transform.position);
        Debug.Log($"[Tutoriel] Étape {etape} réussie.");
    }

    void Update()
    {
        if (etape < 0) return;
        if (finBravo > 0f)
        {
            if (Time.time >= finBravo) Aller(etape + 1);
            return;
        }
        // Une autre activité ouverte depuis le menu (défis, mode enseignant) : le tutoriel s'efface
        if (Defis.Ouvert) { Arreter(); Debug.Log("[Tutoriel] Interrompu par les défis."); return; }

        if (etape >= 1 && etape <= 6 && Time.time - debutEtape > DelaiAideEtape && !boutonSuivant.activeSelf)
            boutonSuivant.SetActive(true);

        switch (etape)
        {
            case 1:
            {
                Vector3 joueur = PositionJoueur();
                float versCible = Vector2.Distance(new Vector2(joueur.x, joueur.z), new Vector2(cibleMarche.x, cibleMarche.z));
                float parcouru = Vector2.Distance(new Vector2(joueur.x, joueur.z), new Vector2(departMarche.x, departMarche.z));
                if (versCible < 0.45f || parcouru > 2.2f) Reussir();
                float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 5f);
                disque.transform.localScale = new Vector3(0.7f * pulse, 0.004f, 0.7f * pulse);
                Montrer(cibleMarche + Vector3.up * 1.1f);
                break;
            }
            case 2:
            {
                float l = Lacet();
                rotationCumulee += Mathf.Abs(Mathf.DeltaAngle(lacetPrecedent, l));
                lacetPrecedent = l;
                if (rotationCumulee >= 25f) Reussir();
                break;
            }
            case 3:
                if (menu != null && menu.menuRoot != null && menu.menuRoot.activeSelf) Reussir();
                break;
            case 4:
            {
                if (menu != null && menu.GetCurrentMode() != MenuManager.EAppMode.None) { Reussir(); break; }
                var b = BoutonVisualiser();
                if (b != null && b.gameObject.activeInHierarchy) Montrer(b.GetComponent<Collider>() is Collider c ? c.bounds.center + Vector3.up * (c.bounds.extents.y + 0.03f) : b.position);
                else fleche.SetActive(false);
                break;
            }
            case 5:
            {
                var am = menu != null ? menu.atomManager : null;
                if (am != null && am.GetActiveAtomCount() > 0) { Reussir(); break; }
                if (caseH == null) caseH = FindObjectsOfType<AtomClickable>().FirstOrDefault(c => !c.isInScene && c.elementName == "Hydrogen");
                var r = caseH != null ? caseH.GetComponent<Renderer>() : null;
                if (r != null) Montrer(r.bounds.center + Vector3.up * (r.bounds.extents.y + 0.03f));
                break;
            }
            case 6:
            {
                var atome = menu != null && menu.atomManager != null ? menu.atomManager.GetActiveAtoms().LastOrDefault(a => a != null) : null;
                var vr = atome != null ? atome.GetComponent<AtomeVR>() : null;
                if (vr == null) { fleche.SetActive(false); break; }
                if (vr.EstTenu && !tenu)
                {
                    tenu = true;
                    texteCorps.text = "Tu le tiens ! Bouge-le, puis <color=#FFC857>relâche la poignée</color> pour le poser.";
                }
                else if (!vr.EstTenu && tenu) { Reussir(); break; }
                if (tenu) fleche.SetActive(false);
                else Montrer(atome.transform.position + Vector3.up * (vr.RayonVisuel + 0.04f));
                break;
            }
        }
    }

    void LateUpdate()
    {
        if (etape >= 0) Recentrer(false);
    }

    // ---------- Aides ----------

    AtomClickable caseH;
    static Transform origine;

    static Transform Origine()
    {
        if (origine != null) return origine;
        var o = FindObjectOfType<Unity.XR.CoreUtils.XROrigin>();
        if (o != null) return origine = o.transform;
        var cc = FindObjectOfType<CharacterController>();
        return origine = cc != null ? cc.transform : null;
    }

    static float Lacet()
    {
        var o = Origine();
        return o != null ? o.eulerAngles.y : 0f;
    }

    static Vector3 PositionJoueur()
    {
        var cam = Camera.main;
        if (cam != null) return cam.transform.position;
        var o = Origine();
        return o != null ? o.position : Vector3.zero;
    }

    float Sol()
    {
        if (SolJoueur.Instance != null) return SolJoueur.Instance.HauteurSol;
        var o = Origine();
        return o != null ? o.position.y : 0f;
    }

    /// <summary>Disque à 1,5 m devant le joueur, dans un endroit libre (pas dans une table) ; sinon à 1 m, ou ailleurs autour de lui.</summary>
    void PreparerMarche()
    {
        Vector3 joueur = PositionJoueur();
        float sol = Sol();
        departMarche = joueur;
        var cam = Camera.main;
        Vector3 devant = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
        if (devant.sqrMagnitude < 1e-4f) devant = Vector3.forward;
        devant.Normalize();
        cibleMarche = new Vector3(joueur.x, sol, joueur.z) + devant * 1.5f;
        bool trouve = false;
        foreach (float d in new[] { 1.5f, 1.1f })
        {
            foreach (float a in new[] { 0f, -30f, 30f, -60f, 60f, -90f, 90f, -135f, 135f, 180f })
            {
                Vector3 p = new Vector3(joueur.x, sol, joueur.z) + Quaternion.AngleAxis(a, Vector3.up) * devant * d;
                if (Libre(p, joueur, sol)) { cibleMarche = p; trouve = true; break; }
            }
            if (trouve) break;
        }
        disque.transform.position = cibleMarche + Vector3.up * 0.01f;
        disque.SetActive(true);
    }

    /// <summary>Une personne tient debout à cet endroit, et le chemin depuis le joueur n'est pas barré par un meuble.</summary>
    static bool Libre(Vector3 p, Vector3 joueur, float sol)
    {
        var cc = FindObjectOfType<CharacterController>();
        bool Gene(Collider c) => !c.isTrigger && c != cc && c.GetComponentInParent<XRBaseInteractable>() == null;
        var bas = p + Vector3.up * 0.4f; var haut = p + Vector3.up * 1.5f;
        if (Physics.OverlapCapsule(bas, haut, 0.3f, ~0, QueryTriggerInteraction.Ignore).Any(Gene)) return false;
        Vector3 depart = new Vector3(joueur.x, sol + 0.5f, joueur.z);
        Vector3 vers = (p + Vector3.up * 0.5f) - depart;
        return !Physics.SphereCastAll(depart, 0.25f, vers.normalized, vers.magnitude, ~0, QueryTriggerInteraction.Ignore).Any(h => Gene(h.collider));
    }

    Transform BoutonVisualiser()
    {
        if (menu == null || menu.menuRoot == null) return null;
        foreach (var b in menu.menuRoot.GetComponentsInChildren<XRSimpleInteractable>(true))
        {
            var ev = b.selectEntered;
            for (int i = 0; i < ev.GetPersistentEventCount(); i++)
                if (ev.GetPersistentMethodName(i) == nameof(MenuManager.OnVisualiserAtomeClicked)) return b.transform;
        }
        return null;
    }

    /// <summary>La flèche jaune flotte au-dessus de ce qu'il faut viser, pointe en bas.</summary>
    void Montrer(Vector3 point)
    {
        if (!fleche.activeSelf) fleche.SetActive(true);
        fleche.transform.position = point + Vector3.up * (0.03f + 0.025f * Mathf.Sin(Time.time * 4f));
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 vers = Vector3.ProjectOnPlane(fleche.transform.position - cam.transform.position, Vector3.up);
            if (vers.sqrMagnitude > 1e-4f) fleche.transform.rotation = Quaternion.LookRotation(vers, Vector3.up);
        }
    }

    /// <summary>
    /// Le panneau reste sous le regard, à 85 cm, 35 cm sous les yeux : on le lit en baissant les yeux, sans qu'il cache
    /// le tableau ni le menu. Il ne revient devant que si le joueur s'est détourné (ou éloigné).
    /// </summary>
    void Recentrer(bool immediat)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 devant = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (devant.sqrMagnitude < 1e-4f) devant = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
        devant.Normalize();
        Vector3 voulu = cam.transform.position + devant * 0.85f + Vector3.down * 0.35f;
        Vector3 actuel = panneau.transform.position;
        Vector3 versPanneau = Vector3.ProjectOnPlane(actuel - cam.transform.position, Vector3.up);
        float angle = Vector3.Angle(devant, versPanneau);
        float ecart = Vector3.Distance(actuel, voulu);
        if (immediat || angle > 35f || ecart > 0.5f) suivre = true;
        if (suivre)
        {
            panneau.transform.position = immediat ? voulu : Vector3.Lerp(actuel, voulu, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (Vector3.Distance(panneau.transform.position, voulu) < 0.02f) suivre = false;
        }
        Vector3 regard = panneau.transform.position - cam.transform.position;
        if (regard.sqrMagnitude > 1e-4f) panneau.transform.rotation = Quaternion.LookRotation(regard, Vector3.up);
    }
    bool suivre;

    // ---------- Construction ----------

    void Construire()
    {
        if (panneau != null) { panneau.SetActive(true); return; }

        panneau = new GameObject("PanneauTutoriel");
        panneau.transform.SetParent(transform, false);

        var materiau = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
        var couleur = new Color(0.05f, 0.07f, 0.10f);
        materiau.color = couleur;
        if (materiau.HasProperty("_BaseColor")) materiau.SetColor("_BaseColor", couleur);
        var fond = Quad("Fond", panneau.transform, materiau);
        fond.localScale = new Vector3(Largeur, Hauteur, 1f);
        fond.localPosition = new Vector3(0f, 0f, 0.005f);

        var jaune = new Color(1f, 0.78f, 0.34f);
        var materiauJaune = new Material(materiau) { color = jaune };
        if (materiauJaune.HasProperty("_BaseColor")) materiauJaune.SetColor("_BaseColor", jaune);
        var bande = Quad("Bandeau", panneau.transform, materiauJaune);
        bande.localScale = new Vector3(Largeur, 0.012f, 1f);
        bande.localPosition = new Vector3(0f, Hauteur / 2f - 0.006f, 0.004f);

        float gauche = -Largeur / 2f + 0.04f, largeurTexte = Largeur - 0.08f;
        texteEntete = Texte("Entete", new Vector3(gauche, Hauteur / 2f - 0.03f, 0f), new Vector2(largeurTexte, 0.05f), 0.22f, TextAlignmentOptions.TopLeft);
        texteEntete.color = new Color(0.62f, 0.69f, 0.78f);
        texteTitre = Texte("TitreTuto", new Vector3(gauche, Hauteur / 2f - 0.075f, 0f), new Vector2(largeurTexte, 0.07f), 0.4f, TextAlignmentOptions.TopLeft);
        texteCorps = Texte("CorpsTuto", new Vector3(gauche, Hauteur / 2f - 0.15f, 0f), new Vector2(largeurTexte, 0.17f), 0.28f, TextAlignmentOptions.TopLeft);
        texteCorps.enableWordWrapping = true;
        texteCorps.enableAutoSizing = true;
        texteCorps.fontSizeMin = 0.2f; texteCorps.fontSizeMax = 0.28f;
        texteBravo = Texte("BravoTuto", new Vector3(gauche, -Hauteur / 2f + 0.065f, 0f), new Vector2(0.4f, 0.06f), 0.34f, TextAlignmentOptions.Left);

        EtiquetteChimie.Bouton(panneau.transform, "TutoPasser", "<color=#9FB0C8>Passer le tutoriel</color>",
            new Vector3(Largeur / 2f - 0.14f, -Hauteur / 2f + 0.035f, 0f), new Vector2(0.24f, 0.05f), 0.2f, Passer);
        boutonSuivant = EtiquetteChimie.Bouton(panneau.transform, "TutoSuivant", "<color=#FFC857>Étape suivante »</color>",
            new Vector3(Largeur / 2f - 0.14f, -Hauteur / 2f + 0.095f, 0f), new Vector2(0.24f, 0.05f), 0.2f, () => { if (etape >= 1 && etape <= 6) Reussir(); });

        fleche = new GameObject("FlecheTutoriel");
        fleche.transform.SetParent(transform, false);
        var mf = fleche.AddComponent<MeshFilter>();
        mf.sharedMesh = MaillageFleche();
        var rf = fleche.AddComponent<MeshRenderer>();
        var materiauFleche = new Material(materiauJaune);
        if (materiauFleche.HasProperty("_Cull")) materiauFleche.SetFloat("_Cull", 0f);   // visible de tous les côtés
        rf.sharedMaterial = materiauFleche;
        rf.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fleche.SetActive(false);

        disque = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disque.name = "DisqueTutoriel";
        Destroy(disque.GetComponent<Collider>());
        disque.transform.SetParent(transform, false);
        var vert = new Color(0.30f, 0.95f, 0.45f);
        var materiauVert = new Material(materiau) { color = vert };
        if (materiauVert.HasProperty("_BaseColor")) materiauVert.SetColor("_BaseColor", vert);
        disque.GetComponent<Renderer>().sharedMaterial = materiauVert;
        disque.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        disque.SetActive(false);
    }

    static Transform Quad(string nom, Transform parent, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = nom;
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q.transform;
    }

    TextMeshPro Texte(string nom, Vector3 position, Vector2 cadre, float taille, TextAlignmentOptions alignement)
    {
        var t = EtiquetteChimie.Creer(nom);
        t.transform.SetParent(panneau.transform, false);
        t.rectTransform.pivot = new Vector2(0f, 1f);
        t.rectTransform.sizeDelta = cadre;
        t.alignment = alignement;
        t.fontSize = taille;
        t.outlineWidth = 0f;
        t.transform.localPosition = position;
        return t;
    }

    /// <summary>Flèche pointée vers le bas : un cône (pointe en bas) sur une tige, 14 cm de haut.</summary>
    static Mesh MaillageFleche()
    {
        const int n = 16;
        const float hCone = 0.06f, rCone = 0.035f, hTige = 0.08f, rTige = 0.012f;
        var v = new System.Collections.Generic.List<Vector3>();
        var t = new System.Collections.Generic.List<int>();
        // cône : pointe à l'origine, base en haut
        v.Add(Vector3.zero);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v.Add(new Vector3(Mathf.Cos(a) * rCone, hCone, Mathf.Sin(a) * rCone));
        }
        int centreBase = v.Count; v.Add(new Vector3(0f, hCone, 0f));
        for (int i = 0; i < n; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % n;
            t.AddRange(new[] { 0, b, a });
            t.AddRange(new[] { centreBase, a, b });
        }
        // tige
        int d = v.Count;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v.Add(new Vector3(Mathf.Cos(a) * rTige, hCone, Mathf.Sin(a) * rTige));
            v.Add(new Vector3(Mathf.Cos(a) * rTige, hCone + hTige, Mathf.Sin(a) * rTige));
        }
        for (int i = 0; i < n; i++)
        {
            int a0 = d + 2 * i, a1 = a0 + 1, b0 = d + 2 * ((i + 1) % n), b1 = b0 + 1;
            t.AddRange(new[] { a0, a1, b1, a0, b1, b0 });
        }
        int sommet = v.Count; v.Add(new Vector3(0f, hCone + hTige, 0f));
        for (int i = 0; i < n; i++) t.AddRange(new[] { sommet, d + 2 * ((i + 1) % n) + 1, d + 2 * i + 1 });
        var m = new Mesh { name = "FlecheTutoriel" };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
