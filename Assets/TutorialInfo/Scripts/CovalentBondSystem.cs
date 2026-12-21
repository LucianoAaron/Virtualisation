using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Text;
using TMPro;

public class Molecule
{
    public List<AtomController> atoms = new List<AtomController>();
    public List<CovalentBondSystem.LiaisonData> bonds = new List<CovalentBondSystem.LiaisonData>();
    public GameObject moleculeNameObject;

    public void AddAtom(AtomController atom)
    {
        if (!atoms.Contains(atom))
        {
            atoms.Add(atom);
        }
    }

    public void AddBond(CovalentBondSystem.LiaisonData bond)
    {
        if (!bonds.Contains(bond))
        {
            bonds.Add(bond);
        }
    }

    public void Merge(Molecule other)
    {
        foreach (var atom in other.atoms)
        {
            AddAtom(atom);
        }
        foreach (var bond in other.bonds)
        {
            AddBond(bond);
        }
        if (other.moleculeNameObject != null)
        {
            GameObject.Destroy(other.moleculeNameObject);
        }
    }

    public Vector3 GetCenterOfMass()
    {
        atoms.RemoveAll(item => item == null);
        if (atoms.Count == 0) return Vector3.zero;
        Vector3 center = Vector3.zero;
        foreach (var atom in atoms)
        {
            center += atom.GetNoyauPosition();
        }
        return center / atoms.Count;
    }
}

public class CovalentBondSystem : MonoBehaviour
{
    [Header("Configuration des Distances")]
    [SerializeField] private float distanceAttraction = 1f;
    [SerializeField] private float distanceLiaison = 0.5f;
    [SerializeField] private float forceAttraction = 5f;
    [SerializeField] private float vitesseMax = 1f;

    [Header("Prefab et Matériaux")]
    [SerializeField] private GameObject prefabLiaison;
    [SerializeField] private Material materiauLiaison;
    [SerializeField] private Color couleurLiaison = Color.white;
    [SerializeField] private float epaisseurLiaison = 0.002f;

    private enum CylinderAxis { Y, Z, X }
    [Header("Options robustesse")]
    [SerializeField] private CylinderAxis axeCylindre = CylinderAxis.Y;
    [SerializeField] private float offsetBordAtome = 0f;
    [SerializeField] private bool figerAtomesApresLiaison = true;

    [Header("UI Options")]
    [SerializeField] private string atomNameLabelObject = "NameText";
    [SerializeField] private float moleculeNameSize = 0.5f;
    [SerializeField] private float nameVerticalOffset = 0.1f;

    [Header("Gestion des Atomes")]
    [SerializeField] private GameObject prefabAtome;
    [SerializeField] private Transform pointSpawn1;
    [SerializeField] private Transform pointSpawn2;

    private List<AtomController> atomes = new List<AtomController>();
    private List<LiaisonData> liaisons = new List<LiaisonData>();

    /// <summary>Atomes déplacés par une réaction chimique : ni attraction ni liaison automatique pendant l'animation.</summary>
    public readonly HashSet<AtomController> AtomesSuspendus = new HashSet<AtomController>();
    /// <summary>Pas de son ni d'explication par liaison (la réaction a les siens).</summary>
    public bool Silencieux;
    private List<Molecule> molecules = new List<Molecule>();
    private bool nettoyageEnCours;

    [System.Serializable]
    public class LiaisonData
    {
        public AtomController atome1;
        public AtomController atome2;
        public List<GameObject> liaisonsVisuelles = new List<GameObject>();
        public int ordreLiaison = 0;
        public bool estFormee = false;
        public bool enAttraction = false;

        public LiaisonData(AtomController a1, AtomController a2)
        {
            atome1 = a1;
            atome2 = a2;
        }
    }

    void Update()
    {
        SuivreMoleculesTenues();
        TrouverAtomesScene();
        PurgerLiaisonsOrphelines();
        GererAttractionsEtLiaisons();
        GererInputs();

        foreach (var molecule in molecules)
        {
            if (molecule.moleculeNameObject != null)
            {
                molecule.atoms.RemoveAll(a => a == null);
                EtiquetteChimie.Placer(molecule.moleculeNameObject.GetComponent<TextMeshPro>(),
                    molecule.atoms.Select(a => a.GetNoyauTransform()));
            }
        }
    }

    void GererInputs()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                AtomController atome = hit.collider.GetComponent<AtomController>();
                if (atome != null)
                {
                    StartCoroutine(DetecterDoubleClick(atome));
                    return;
                }
                CreerAtomeAPosition(hit.point);
            }
        }
    }

    IEnumerator DetecterDoubleClick(AtomController atomeClique)
    {
        float tempsAttente = 0.3f;
        bool doubleClicDetecte = false;
        float tempsDebut = Time.time;

        while (Time.time - tempsDebut < tempsAttente)
        {
            if (Input.GetMouseButtonDown(0))
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    AtomController atomeSecondClic = hit.collider.GetComponent<AtomController>();
                    if (atomeSecondClic == atomeClique)
                    {
                        doubleClicDetecte = true;
                        break;
                    }
                }
            }
            yield return null;
        }

        if (doubleClicDetecte)
        {
            CreerPaireAtomes(atomeClique.transform.position);
            Debug.Log("Double-clic détecté - Création d'une paire d'atomes");
        }
    }

    void CreerAtomeAPosition(Vector3 position)
    {
        if (prefabAtome != null)
        {
            GameObject nouvelAtome = Instantiate(prefabAtome, position, Quaternion.identity);
            AtomController controller = nouvelAtome.GetComponent<AtomController>();
            if (controller == null) controller = nouvelAtome.AddComponent<AtomController>();
            atomes.Add(controller);
            Debug.Log($"Nouvel atome créé à {position}");
        }
    }

    void CreerPaireAtomes(Vector3 centrePosition)
    {
        Vector3 pos1 = centrePosition + Vector3.left * 2f;
        Vector3 pos2 = centrePosition + Vector3.right * 2f;
        CreerAtomeAPosition(pos1);
        CreerAtomeAPosition(pos2);
    }

    void TrouverAtomesScene()
    {
        foreach (var atome in AtomController.Tous)
            if (atome != null && atome.gameObject.activeInHierarchy && !atomes.Contains(atome)) atomes.Add(atome);
        atomes.RemoveAll(a => a == null);
    }

    // Supprime les liaisons dont un atome a été détruit (ex : AtomManager remplace le plus ancien)
    void PurgerLiaisonsOrphelines()
    {
        bool orpheline = false;   // cas rare : on ne copie la liste que s'il y a quelque chose à purger
        foreach (var l in liaisons) if (l.atome1 == null || l.atome2 == null) { orpheline = true; break; }
        if (!orpheline) return;
        HashSet<Molecule> moleculesTouchees = new HashSet<Molecule>();

        foreach (var liaison in liaisons.ToList())
        {
            if (liaison.atome1 != null && liaison.atome2 != null) continue;

            foreach (var vis in liaison.liaisonsVisuelles)
                if (vis != null) Destroy(vis);
            liaison.liaisonsVisuelles.Clear();

            AtomController survivant = liaison.atome1 != null ? liaison.atome1 : liaison.atome2;
            if (liaison.estFormee && survivant != null)
            {
                survivant.liaisonsActives = Mathf.Max(0, survivant.liaisonsActives - liaison.ordreLiaison);
                if (survivant.liaisonsActives == 0)
                {
                    if (figerAtomesApresLiaison) DefigerAtome(survivant);
                    survivant.ActiverModeLiaison(false);
                    AfficherNomAtome(survivant);
                }
            }

            liaisons.Remove(liaison);

            Molecule molecule = molecules.FirstOrDefault(m => m.bonds.Contains(liaison));
            if (molecule != null)
            {
                molecule.bonds.Remove(liaison);
                moleculesTouchees.Add(molecule);
            }
        }

        // Recalcul une fois toutes les liaisons orphelines retirées
        foreach (var molecule in moleculesTouchees)
        {
            molecule.atoms.RemoveAll(a => a == null);
            RecalculateMolecules(molecule);
        }
    }

    void GererAttractionsEtLiaisons()
    {
        for (int i = 0; i < atomes.Count; i++)
        {
            for (int j = i + 1; j < atomes.Count; j++)
            {
                AtomController a1 = atomes[i];
                AtomController a2 = atomes[j];
                if (a1 == null || a2 == null) continue;
                // Atomes en cours d'effacement (désactivés, détruits en fin d'image) : plus aucune liaison ni explication
                if (!a1.gameObject.activeInHierarchy || !a2.gameObject.activeInHierarchy) continue;
                if (AtomesSuspendus.Contains(a1) || AtomesSuspendus.Contains(a2)) continue;

                float distance = Vector3.Distance(a1.GetNoyauPosition(), a2.GetNoyauPosition());
                LiaisonData liaison = TrouverOuCreerLiaison(a1, a2);
                GererPaireAtomes(liaison, distance);
            }
        }
    }

    LiaisonData TrouverOuCreerLiaison(AtomController a1, AtomController a2)
    {
        foreach (var liaison in liaisons)
        {
            if ((liaison.atome1 == a1 && liaison.atome2 == a2) || (liaison.atome1 == a2 && liaison.atome2 == a1))
                return liaison;
        }
        LiaisonData nouvelleLiaison = new LiaisonData(a1, a2);
        liaisons.Add(nouvelleLiaison);
        return nouvelleLiaison;
    }

    void GererPaireAtomes(LiaisonData liaison, float distance)
    {
        AtomController a1 = liaison.atome1;
        AtomController a2 = liaison.atome2;

        if (liaison.estFormee)
        {
            MaintienLiaison(liaison, distance);
            return;
        }
        if (distance > distanceAttraction) refusSignales.Remove(liaison);
        if (distance > distanceLiaison) contactsRefus.Remove(liaison);   // éloignés : un prochain contact sera de nouveau expliqué

        if (distance <= distanceLiaison)
        {
            float forceNouvelle = a1.prioriteLiaison + a2.prioriteLiaison;
            // En mode Réactions, des molécules qui se touchent ne se réorganisent pas : seule l'étincelle déclenche la réaction
            bool reorganiser = !ReactionsChimiques.ModeActif;

            if (reorganiser && a1.valence - a1.liaisonsActives <= 0)
            {
                LiaisonData faible1 = TrouverLiaisonLaPlusFaible(a1);
                if (faible1 != null && (faible1.atome1.prioriteLiaison + faible1.atome2.prioriteLiaison) < forceNouvelle)
                {
                    NoterRearrangement(a1, faible1);
                    RompreLiaison(faible1);
                }
            }
            if (reorganiser && a2.valence - a2.liaisonsActives <= 0)
            {
                LiaisonData faible2 = TrouverLiaisonLaPlusFaible(a2);
                if (faible2 != null && liaisons.Contains(faible2) && (faible2.atome1.prioriteLiaison + faible2.atome2.prioriteLiaison) < forceNouvelle)
                {
                    NoterRearrangement(a2, faible2);
                    RompreLiaison(faible2);
                }
            }

            if (reorganiser) DeplacerHydrogenePourLiaisonTriple(a1, a2);

            int capacite1 = a1.valence - a1.liaisonsActives;
            int capacite2 = a2.valence - a2.liaisonsActives;
            int ordrePossible = Mathf.Min(capacite1, capacite2);

            if (ordrePossible > 0)
            {
                FormerLiaison(liaison, ordrePossible);
                return;
            }
            SignalerRefus(liaison);
        }

        int capActuelle1 = a1.valence - a1.liaisonsActives;
        int capActuelle2 = a2.valence - a2.liaisonsActives;
        if (distance <= distanceAttraction && !liaison.estFormee && Mathf.Min(capActuelle1, capActuelle2) > 0)
        {
            if (!liaison.enAttraction)
            {
                liaison.enAttraction = true;
                a1.ActiverModeAttraction(true);
                a2.ActiverModeAttraction(true);
            }
            AppliquerAttractionNoyaux(liaison, distance);
        }
        else if (liaison.enAttraction)
        {
            ArreterAttraction(liaison);
        }
    }

    // Paires déjà expliquées pendant ce contact (oubliées quand les atomes s'éloignent)
    readonly HashSet<LiaisonData> refusSignales = new HashSet<LiaisonData>();
    // Début du contact de chaque paire refusée, pas encore expliquée
    readonly Dictionary<LiaisonData, float> contactsRefus = new Dictionary<LiaisonData, float>();
    float dernierRefus = -10f;
    /// <summary>
    /// s de contact avant d'expliquer un refus : un atome qui frôle un voisin complet en allant se lier ailleurs
    /// (le 4e H de CH₄ touche un H déjà lié) rejoint sa molécule avant, et n'est donc pas signalé.
    /// </summary>
    public const float DelaiRefus = 0.6f;

    /// <summary>
    /// Deux atomes collés qui ne peuvent pas se lier (l'un n'a plus d'électron à partager) : on explique pourquoi,
    /// une fois par contact, avec un petit son de refus. Pas en modes Hydrogène et Réactions, où des molécules
    /// complètes se touchent normalement, ni entre deux atomes d'une même molécule.
    /// </summary>
    void SignalerRefus(LiaisonData liaison)
    {
        if (MoleculesRigides || Silencieux || refusSignales.Contains(liaison)) return;
        AtomController a = liaison.atome1, b = liaison.atome2;
        var ma = FindMoleculeForAtom(a);
        if (ma != null && ma == FindMoleculeForAtom(b)) { contactsRefus.Remove(liaison); return; }
        if (!contactsRefus.TryGetValue(liaison, out float debut)) { contactsRefus[liaison] = Time.time; return; }
        if (Time.time - debut < DelaiRefus) return;
        contactsRefus.Remove(liaison);
        refusSignales.Add(liaison);
        // Un atome approché d'une molécule en touche souvent plusieurs à la fois : un seul refus pour ce geste
        if (Time.time - dernierRefus < 1.5f) return;
        dernierRefus = Time.time;
        RefusSignales++;
        Debug.Log($"[CovalentBondSystem] Refus : {ElementDe(a).Symbole} – {ElementDe(b).Symbole}");
        var mb = FindMoleculeForAtom(b);
        string Complete(Molecule m) => m != null && EstComplete(m) ? FormuleDe(m).formule : null;
        Vector3 milieu = (a.GetNoyauPosition() + b.GetNoyauPosition()) * 0.5f;
        ExplicationLiaison.Afficher(ExplicationsChimie.CovalenteImpossible(
            ElementDe(a), a.valence, a.liaisonsActives, Complete(ma),
            ElementDe(b), b.valence, b.liaisonsActives, Complete(mb)), milieu);
        RetourSensoriel.Jouer(RetourSensoriel.Evenement.Refus, milieu, a.gameObject, b.gameObject);
    }

    /// <summary>Nombre de refus expliqués depuis le lancement (pour les tests).</summary>
    public int RefusSignales { get; private set; }

    void AppliquerAttractionNoyaux(LiaisonData liaison, float distance)
    {
        Transform noyau1 = liaison.atome1.GetNoyauTransform();
        Transform noyau2 = liaison.atome2.GetNoyauTransform();
        Vector3 dir1 = (noyau2.position - noyau1.position).normalized;
        Vector3 dir2 = -dir1;

        float facteurForce = Mathf.Lerp(forceAttraction, forceAttraction * 2f,
            1f - ((distance - distanceLiaison) / Mathf.Max(0.0001f, distanceAttraction - distanceLiaison)));

        Rigidbody rb1 = liaison.atome1.GetComponent<Rigidbody>();
        Rigidbody rb2 = liaison.atome2.GetComponent<Rigidbody>();

        if (rb1 != null && !rb1.isKinematic)
            rb1.velocity = Vector3.ClampMagnitude(rb1.velocity + dir1 * facteurForce * Time.deltaTime, vitesseMax);
        else if (rb1 == null)
            liaison.atome1.transform.position += dir1 * facteurForce * Time.deltaTime;

        if (rb2 != null && !rb2.isKinematic)
            rb2.velocity = Vector3.ClampMagnitude(rb2.velocity + dir2 * facteurForce * Time.deltaTime, vitesseMax);
        else if (rb2 == null)
            liaison.atome2.transform.position += dir2 * facteurForce * Time.deltaTime;
    }

    void FormerLiaison(LiaisonData liaison, int ordre)
    {
        liaison.estFormee = true;
        liaison.enAttraction = false;
        liaison.ordreLiaison = ordre;

        liaison.atome1.liaisonsActives += ordre;
        liaison.atome2.liaisonsActives += ordre;

        CreerLiaisonVisuelle(liaison);

        liaison.atome1.ActiverModeLiaison(true);
        liaison.atome2.ActiverModeLiaison(true);
        liaison.atome1.ActiverModeAttraction(false);
        liaison.atome2.ActiverModeAttraction(false);

        MasquerNomAtome(liaison.atome1);
        MasquerNomAtome(liaison.atome2);

        Molecule mol1 = FindMoleculeForAtom(liaison.atome1);
        Molecule mol2 = FindMoleculeForAtom(liaison.atome2);

        if (mol1 == null && mol2 == null)
        {
            Molecule newMolecule = new Molecule();
            newMolecule.AddAtom(liaison.atome1);
            newMolecule.AddAtom(liaison.atome2);
            newMolecule.AddBond(liaison);
            molecules.Add(newMolecule);
            UpdateMoleculeName(newMolecule);
        }
        else if (mol1 != null && mol2 == null)
        {
            mol1.AddAtom(liaison.atome2);
            mol1.AddBond(liaison);
            UpdateMoleculeName(mol1);
        }
        else if (mol1 == null && mol2 != null)
        {
            mol2.AddAtom(liaison.atome1);
            mol2.AddBond(liaison);
            UpdateMoleculeName(mol2);
        }
        else if (mol1 != mol2)
        {
            mol1.Merge(mol2);
            mol1.AddBond(liaison);
            molecules.Remove(mol2);
            UpdateMoleculeName(mol1);
        }
        else
        {
            mol1.AddBond(liaison);
            UpdateMoleculeName(mol1);
        }

        if (figerAtomesApresLiaison)
        {
            FigerAtome(liaison.atome1);
            FigerAtome(liaison.atome2);
        }

        // Son et vibration : plus marqués quand la molécule devient complète (toutes les liaisons possibles formées)
        Molecule molecule = FindMoleculeForAtom(liaison.atome1);
        if (molecule != null) miseEnForme[molecule] = Time.time;   // la molécule prend sa forme réelle
        if (Silencieux) { rearrangements.Clear(); return; }
        bool complete = molecule != null && LiaisonsLibres(molecule) == 0;
        Vector3 milieu = (liaison.atome1.GetNoyauPosition() + liaison.atome2.GetNoyauPosition()) * 0.5f;
        RetourSensoriel.Jouer(complete ? RetourSensoriel.Evenement.MoleculeComplete : RetourSensoriel.PourOrdre(ordre),
            milieu, liaison.atome1.gameObject, liaison.atome2.gameObject);

        // Explication : celle de la molécule entière quand elle est complète, sinon celle de cette liaison ;
        // précédée de la liaison rompue s'il y a eu réarrangement (ex. H₂ + O : H quitte H pour O)
        var e1 = ElementDe(liaison.atome1);
        var e2 = ElementDe(liaison.atome2);
        string rearrangement = null;
        foreach (var (quitte, ancien, ordreAncien) in rearrangements)
        {
            if (quitte == null || ancien == null) continue;
            var nouveau = quitte == liaison.atome1 ? liaison.atome2 : quitte == liaison.atome2 ? liaison.atome1 : null;
            if (nouveau == null) continue;
            rearrangement += ExplicationsChimie.Rearrangement(ElementDe(quitte), ElementDe(ancien), ordreAncien, ElementDe(nouveau), ordre);
        }
        rearrangements.Clear();
        // Garder le réarrangement quelques secondes : le H libéré rejoint souvent O juste après (H₂ + O -> H₂O)
        if (rearrangement != null) { dernierRearrangement = rearrangement; tempsRearrangement = Time.time; }
        else if (Time.time - tempsRearrangement < 8f) rearrangement = dernierRearrangement;
        if (e1 != null && e2 != null && molecule != null)
        {
            var atomesMolecule = molecule.atoms.Where(a => a != null).ToList();
            var (formule, nom) = FormuleChimique.Molecule(atomesMolecule.Select(ElementDe));
            var explication = complete
                ? ExplicationsChimie.MoleculeComplete(
                    atomesMolecule.Select(a => (ElementDe(a), a.liaisonsActives)).ToList(),
                    molecule.bonds.Where(b => b.estFormee && b.atome1 != null && b.atome2 != null)
                        .Select(b => new ExplicationsChimie.LiaisonMolecule { a = ElementDe(b.atome1), b = ElementDe(b.atome2), ordre = b.ordreLiaison }).ToList(),
                    formule, nom, rearrangement)
                : ExplicationsChimie.Covalente(e1, e2, ordre, LiaisonsLibres(molecule), formule, nom, rearrangement);
            string forme = complete ? FormeDe(molecule) : null;
            if (forme != null) explication.corps += "\n" + forme;
            if (complete && LiaisonsHydrogene.ModeActif)
            {
                int completes = molecules.Count(m => m.atoms.Count > 1 && LiaisonsLibres(m) == 0);
                bool polarise = HydrogenesPolarises().Any(x => molecule.atoms.Contains(x.h));
                explication.corps += ExplicationsChimie.SuiteHydrogene(completes, polarise);
            }
            ExplicationLiaison.Afficher(explication, milieu);
        }
    }

    // Liaisons rompues au profit d'une liaison plus solide, en attente d'être expliquées (atome qui part, ancien partenaire, ordre)
    private string dernierRearrangement;
    private float tempsRearrangement = -100f;
    private readonly List<(AtomController quitte, AtomController ancien, int ordre)> rearrangements = new List<(AtomController, AtomController, int)>();

    /// <summary>
    /// Piège de HCN : si H est déjà lié à N, un carbone qui arrive ne pourrait faire qu'une double liaison avec N
    /// (H–N=C, et le carbone reste avec 2 liaisons libres, bloqué). Comme dans la vraie molécule, le H passe sur le
    /// carbone et C et N se lient par une liaison triple (H–C≡N). Uniquement quand cela permet une liaison triple.
    /// </summary>
    void DeplacerHydrogenePourLiaisonTriple(AtomController a1, AtomController a2)
    {
        for (int k = 0; k < 2; k++)
        {
            var libre = k == 0 ? a1 : a2;     // l'atome qui arrive avec de la place
            var porteur = k == 0 ? a2 : a1;   // l'atome qui porte un H
            int capL = libre.valence - libre.liaisonsActives, capP = porteur.valence - porteur.liaisonsActives;
            int avant = Mathf.Min(capL, capP);
            if (avant <= 0 || avant >= 3 || Mathf.Min(capL - 1, capP + 1) < 3) continue;
            var lh = liaisons.FirstOrDefault(l => l.estFormee && l.ordreLiaison == 1 && l.atome1 != null && l.atome2 != null &&
                                                  (l.atome1 == porteur || l.atome2 == porteur) &&
                                                  ElementDe(l.atome1 == porteur ? l.atome2 : l.atome1).Symbole == "H");
            if (lh == null) continue;
            var h = lh.atome1 == porteur ? lh.atome2 : lh.atome1;
            if (h.GetComponent<AtomeVR>() is AtomeVR vr && vr.EstTenu) continue;   // l'élève le tient : on n'y touche pas
            Debug.Log($"[CovalentBondSystem] Réorganisation : H passe de {ElementDe(porteur).Symbole} à {ElementDe(libre).Symbole} pour une liaison triple.");
            NoterRearrangement(h, lh);
            RompreLiaison(lh);
            // De l'autre côté de l'atome qui arrive : H–C≡N est une molécule linéaire
            Vector3 dir = libre.transform.position - porteur.transform.position;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.up;
            h.transform.position = libre.transform.position + dir.normalized * GeometrieMolecule.Longueur;
            Lier(libre, h, 1);
            return;
        }
    }

    void NoterRearrangement(AtomController quitte, LiaisonData ancienne)
    {
        var ancien = ancienne.atome1 == quitte ? ancienne.atome2 : ancienne.atome1;
        rearrangements.Add((quitte, ancien, ancienne.ordreLiaison));
    }

    /// <summary>Molécules formées (au moins deux atomes liés).</summary>
    public IEnumerable<Molecule> Molecules => molecules;

    /// <summary>Vrai si la molécule a au moins deux atomes et plus aucune liaison possible.</summary>
    public static bool EstComplete(Molecule m) => m.atoms.Count(a => a != null) > 1 && LiaisonsLibres(m) == 0;

    static int LiaisonsLibres(Molecule molecule) =>
        molecule.atoms.Where(a => a != null).Sum(a => Mathf.Max(0, a.valence - a.liaisonsActives));

    void CreerLiaisonVisuelle(LiaisonData liaison)
    {
        foreach (var vis in liaison.liaisonsVisuelles) Destroy(vis);
        liaison.liaisonsVisuelles.Clear();

        // Modèle « boules et bâtons » : un bâton fin gris clair par doublet partagé (1 simple, 2 double, 3 triple).
        // (Le prefab d'origine, une forme ovale rouge-jaune, rendait les liaisons multiples illisibles.)
        for (int i = 0; i < liaison.ordreLiaison; i++)
        {
            GameObject liaisonVisuelle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liaisonVisuelle.name = $"Liaison_{liaison.atome1.name}_{liaison.atome2.name}_{i + 1}";
            Destroy(liaisonVisuelle.GetComponent<Collider>());
            var rendu = liaisonVisuelle.GetComponent<Renderer>();
            rendu.sharedMaterial = MateriauBaton;
            rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            liaison.liaisonsVisuelles.Add(liaisonVisuelle);
        }
        MettreAJourLiaisonsVisuelles(liaison);
    }

    void MaintienLiaison(LiaisonData liaison, float distance)
    {
        if (liaison.liaisonsVisuelles.Count > 0) MettreAJourLiaisonsVisuelles(liaison);
        if (distance > distanceAttraction * 1.5f)
        {
            RompreLiaison(liaison);
        }
    }

    const float DiametreBaton = 0.016f;   // m
    static Material materiauBaton;
    static Material MateriauBaton
    {
        get
        {
            if (materiauBaton != null) return materiauBaton;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");   // "Standard" n'existe pas en URP
            materiauBaton = new Material(shader) { name = "BatonLiaison" };
            var gris = new Color(0.86f, 0.86f, 0.88f);
            materiauBaton.color = gris;
            if (materiauBaton.HasProperty("_BaseColor")) materiauBaton.SetColor("_BaseColor", gris);
            if (materiauBaton.HasProperty("_Smoothness")) materiauBaton.SetFloat("_Smoothness", 0.5f);
            return materiauBaton;
        }
    }

    void MettreAJourLiaisonsVisuelles(LiaisonData liaison)
    {
        if (liaison.liaisonsVisuelles.Count == 0) return;

        Vector3 pos1 = liaison.atome1.GetNoyauPosition();
        Vector3 pos2 = liaison.atome2.GetNoyauPosition();

        Vector3 dir = (pos2 - pos1);
        float dist = dir.magnitude;
        if (dist < 1e-6f) return;
        Vector3 u = dir / dist;

        // Bâtons d'une liaison multiple écartés face au joueur (côte à côte, pas l'un derrière l'autre)
        var cam = Camera.main;
        Vector3 versJoueur = cam != null ? cam.transform.position - (pos1 + pos2) * 0.5f : Vector3.back;
        Vector3 decalageDir = Vector3.Cross(u, versJoueur).normalized;
        if (decalageDir.sqrMagnitude < 0.1f) decalageDir = Vector3.Cross(u, Vector3.up).normalized;
        if (decalageDir.sqrMagnitude < 0.1f) decalageDir = Vector3.Cross(u, Vector3.right).normalized;

        float espacement = DiametreBaton * 3.2f;   // 5 cm entre deux bâtons : bien distincts à 2 m
        float decalageInitial = -espacement * (liaison.ordreLiaison - 1) / 2f;

        for (int i = 0; i < liaison.liaisonsVisuelles.Count; i++)
        {
            Transform t = liaison.liaisonsVisuelles[i].transform;
            Vector3 decalage = decalageDir * (decalageInitial + i * espacement);

            Vector3 p1 = pos1 + u * offsetBordAtome;
            Vector3 p2 = pos2 - u * offsetBordAtome;
            Vector3 centre = (p1 + p2) * 0.5f + decalage;
            float longueur = Vector3.Distance(p1, p2);

            t.position = centre;

            switch (CylinderAxis.Y)   // cylindre primitif : axe Y
            {
                case CylinderAxis.Y:
                    t.rotation = Quaternion.FromToRotation(Vector3.up, u);
                    t.localScale = new Vector3(DiametreBaton, longueur * 0.5f, DiametreBaton);
                    break;
                case CylinderAxis.Z:
                    t.rotation = Quaternion.LookRotation(u, Vector3.up);
                    t.localScale = new Vector3(epaisseurLiaison, epaisseurLiaison, longueur * 0.5f);
                    break;
                case CylinderAxis.X:
                    t.rotation = Quaternion.FromToRotation(Vector3.right, u);
                    t.localScale = new Vector3(longueur * 0.5f, epaisseurLiaison, epaisseurLiaison);
                    break;
            }
        }
    }

    void ArreterAttraction(LiaisonData liaison)
    {
        liaison.enAttraction = false;
        liaison.atome1.ActiverModeAttraction(false);
        liaison.atome2.ActiverModeAttraction(false);
    }

    LiaisonData TrouverLiaisonLaPlusFaible(AtomController atome)
    {
        LiaisonData liaisonPlusFaible = null;
        float forceMin = float.MaxValue;

        foreach (var liaison in liaisons)
        {
            if (!liaison.estFormee) continue;
            if (liaison.atome1 == atome || liaison.atome2 == atome)
            {
                float force = liaison.atome1.prioriteLiaison + liaison.atome2.prioriteLiaison;
                if (force < forceMin)
                {
                    forceMin = force;
                    liaisonPlusFaible = liaison;
                }
            }
        }
        return liaisonPlusFaible;
    }

    void RompreLiaison(LiaisonData liaison)
    {
        if (!liaisons.Contains(liaison)) return;

        Molecule parentMolecule = FindMoleculeForAtom(liaison.atome1);

        if (liaison.estFormee && !nettoyageEnCours && !Silencieux)
            RetourSensoriel.Jouer(RetourSensoriel.Evenement.Rupture,
                (liaison.atome1.GetNoyauPosition() + liaison.atome2.GetNoyauPosition()) * 0.5f,
                liaison.atome1.gameObject, liaison.atome2.gameObject);

        liaison.estFormee = false;
        liaison.enAttraction = false;
        liaison.atome1.liaisonsActives -= liaison.ordreLiaison;
        liaison.atome2.liaisonsActives -= liaison.ordreLiaison;
        liaison.ordreLiaison = 0;

        foreach (var vis in liaison.liaisonsVisuelles)
        {
            if (vis != null) Destroy(vis);
        }
        liaison.liaisonsVisuelles.Clear();

        if (figerAtomesApresLiaison)
        {
            DefigerAtome(liaison.atome1);
            DefigerAtome(liaison.atome2);
        }

        liaison.atome1.ActiverModeLiaison(false);
        liaison.atome2.ActiverModeLiaison(false);

        liaisons.Remove(liaison);

        if (parentMolecule != null)
        {
            parentMolecule.bonds.Remove(liaison);
            RecalculateMolecules(parentMolecule);
        }
    }

    void RecalculateMolecules(Molecule oldMolecule)
    {
        molecules.Remove(oldMolecule);
        if (oldMolecule.moleculeNameObject != null)
        {
            Destroy(oldMolecule.moleculeNameObject);
        }

        HashSet<AtomController> visitedAtoms = new HashSet<AtomController>();

        foreach (var atom in oldMolecule.atoms)
        {
            if (!visitedAtoms.Contains(atom))
            {
                Molecule newMolecule = new Molecule();
                Queue<AtomController> toVisit = new Queue<AtomController>();

                toVisit.Enqueue(atom);
                visitedAtoms.Add(atom);

                while (toVisit.Count > 0)
                {
                    AtomController currentAtom = toVisit.Dequeue();
                    newMolecule.AddAtom(currentAtom);

                    foreach (var bond in oldMolecule.bonds)
                    {
                        if (bond.atome1 == currentAtom && !visitedAtoms.Contains(bond.atome2))
                        {
                            visitedAtoms.Add(bond.atome2);
                            toVisit.Enqueue(bond.atome2);
                        }
                        else if (bond.atome2 == currentAtom && !visitedAtoms.Contains(bond.atome1))
                        {
                            visitedAtoms.Add(bond.atome1);
                            toVisit.Enqueue(bond.atome1);
                        }
                    }
                }

                newMolecule.bonds = oldMolecule.bonds.Where(b => newMolecule.atoms.Contains(b.atome1) && newMolecule.atoms.Contains(b.atome2)).ToList();

                if (newMolecule.atoms.Count > 1)
                {
                    molecules.Add(newMolecule);
                    miseEnForme[newMolecule] = Time.time;
                    UpdateMoleculeName(newMolecule);
                }
                else if (newMolecule.atoms.Count == 1)
                {
                    AfficherNomAtome(newMolecule.atoms[0]);
                }
            }
        }
    }

    private void FigerAtome(AtomController atome)
    {
        Rigidbody rb = atome.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.constraints = RigidbodyConstraints.FreezeAll;
        }
    }

    private void DefigerAtome(AtomController atome)
    {
        Rigidbody rb = atome.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.constraints = RigidbodyConstraints.None;
        }
    }

    public void CreerNouveauAtome(Vector3 position) => CreerAtomeAPosition(position);
    public void CreerPaireAtomes() => CreerPaireAtomes(Vector3.zero);
    public int NombreAtomes() => atomes.Count;
    public int NombreLiaisons() => liaisons.Count;

    // 🔧 REMPLACER TA FONCTION ClearAllBonds() PAR CETTE VERSION AMÉLIORÉE :

    public void ClearAllBonds()
    {
        Debug.Log("🧹 Suppression complète de toutes les liaisons covalentes...");
        
        // 1. Créer une copie pour éviter les modifications pendant l'itération
        List<LiaisonData> liaisonsACopier = new List<LiaisonData>(liaisons);
        
        dernierRearrangement = null;
        rearrangements.Clear();

        // 2. Supprimer chaque liaison individuellement (sans le son de rupture)
        nettoyageEnCours = true;
        foreach (var liaison in liaisonsACopier)
        {
            RompreLiaison(liaison);
        }
        nettoyageEnCours = false;
        
        // 3. NOUVEAU : Nettoyage final pour s'assurer que tout est propre
        NettoyageFinalAtomes();
        
        // 4. NOUVEAU : Destruction immédiate forcée des objets restants
        DestructionImmediateObjetsLiaison();
        
        Debug.Log("✅ Nettoyage complet terminé !");
    }

    // 🆕 AJOUTER CES FONCTIONS HELPER :

    private void NettoyageFinalAtomes()
    {
        foreach (var atome in atomes)
        {
            if (atome != null)
            {
                // S'assurer que tout est remis à zéro
                atome.liaisonsActives = 0;
                atome.estLie = false; // ← MANQUAIT dans l'original
                
                // Réactiver les interactions
                atome.ActiverInteractionSouris(true); // ← MANQUAIT dans l'original
                
                // Remettre les modes visuels
                atome.ActiverModeAttraction(false);
                atome.ActiverModeLiaison(false);
                
                // Réafficher le nom de l'atome
                AfficherNomAtome(atome); // ← MANQUAIT dans l'original
            }
        }
    }

    private void DestructionImmediateObjetsLiaison()
    {
        // Trouver et détruire tous les objets de liaison qui pourraient rester
        GameObject[] objetsLiaison = GameObject.FindObjectsOfType<GameObject>()
            .Where(obj => obj.name.Contains("Liaison_") || obj.name.Contains("MoleculeName"))
            .ToArray();
        
        foreach (var obj in objetsLiaison)
        {
            DestroyImmediate(obj); // ← Destruction IMMÉDIATE au lieu de Destroy()
        }
        
        Debug.Log($"🗑️ {objetsLiaison.Length} objets de liaison détruits immédiatement");
    }

    private void MasquerNomAtome(AtomController atome)
    {
        if (atome == null) return;
        Transform labelTransform = FindDeepChild(atome.transform, atomNameLabelObject);
        if (labelTransform != null)
        {
            labelTransform.gameObject.SetActive(false);
        }
    }

    private void AfficherNomAtome(AtomController atome)
    {
        if (atome == null) return;
        Transform labelTransform = FindDeepChild(atome.transform, atomNameLabelObject);
        if (labelTransform != null)
        {
            labelTransform.gameObject.SetActive(true);
        }
    }

    private Transform FindDeepChild(Transform aParent, string aName)
    {
        foreach (Transform child in aParent)
        {
            if (child.name == aName)
                return child;
            Transform result = FindDeepChild(child, aName);
            if (result != null)
                return result;
        }
        return null;
    }

    // ---------- Déplacer une molécule d'un bloc (mode liaison hydrogène) ----------
    // Quand le joueur tient un atome d'une molécule, les autres atomes le suivent sans se déformer
    // (sinon on étire les liaisons et on ne peut pas approcher une molécule d'une autre).

    private readonly Dictionary<Molecule, (AtomController tenu, Quaternion main, List<(AtomController a, Vector3 pos, Quaternion rot)> rel)> deplacements =
        new Dictionary<Molecule, (AtomController, Quaternion, List<(AtomController, Vector3, Quaternion)>)>();

    /// <summary>Molécules déplacées d'un bloc quand on en tient un atome (modes liaison hydrogène et réactions).</summary>
    public static bool MoleculesRigides => LiaisonsHydrogene.ModeActif || ReactionsChimiques.ModeActif;

    // ---------- API pour les réactions chimiques ----------

    /// <summary>Casse toutes les liaisons formées entre ces atomes.</summary>
    public void RompreLiaisonsEntre(ICollection<AtomController> groupe)
    {
        foreach (var l in liaisons.ToList())
            if (l.estFormee && groupe.Contains(l.atome1) && groupe.Contains(l.atome2)) RompreLiaison(l);
    }

    /// <summary>Forme directement une liaison d'ordre donné entre deux atomes (produits d'une réaction).</summary>
    public void Lier(AtomController a, AtomController b, int ordre)
    {
        if (a == null || b == null || a == b) return;
        if (!atomes.Contains(a)) atomes.Add(a);
        if (!atomes.Contains(b)) atomes.Add(b);
        var l = TrouverOuCreerLiaison(a, b);
        if (!l.estFormee) FormerLiaison(l, ordre);
    }

    // Aussi au début de Update : si la main a beaucoup bougé, les atomes suivent avant le contrôle des distances
    // (sinon la liaison semble étirée et se rompt)
    void LateUpdate()
    {
        AnimerFormes();
        SuivreMoleculesTenues();
    }

    // ---------- Forme réelle des molécules (VSEPR) ----------

    const float DureeForme = 0.8f;   // s pour que la molécule se replie
    private readonly Dictionary<Molecule, float> miseEnForme = new Dictionary<Molecule, float>();

    void AnimerFormes()
    {
        if (miseEnForme.Count == 0) return;
        foreach (var kv in miseEnForme.ToList())
        {
            var m = kv.Key;
            bool fini = Time.time - kv.Value > DureeForme;
            if (molecules.Contains(m))
                AppliquerForme(m, fini ? 1f : 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (fini || !molecules.Contains(m)) miseEnForme.Remove(m);
        }
    }

    void AppliquerForme(Molecule m, float avance)
    {
        var atomesM = m.atoms.Where(a => a != null).ToList();
        if (atomesM.Count < 2) return;
        var tenu = atomesM.FirstOrDefault(a => a.GetComponent<AtomeVR>() is AtomeVR vr && vr.EstTenu);
        var ordres = m.bonds.Where(b => b.estFormee && b.atome1 != null && b.atome2 != null)
                            .Select(b => (b.atome1.transform, b.atome2.transform, b.ordreLiaison)).ToList();
        var cam = Camera.main;
        var cibles = GeometrieMolecule.Cibles(atomesM.Select(a => a.transform).ToList(),
            atomesM.ToDictionary(a => a.transform, ElementDe), ordres, tenu != null ? tenu.transform : null,
            cam != null ? cam.transform.position : atomesM[0].transform.position - Vector3.forward * 2f);
        foreach (var kv in cibles)
            if (tenu == null || kv.Key != tenu.transform)
                kv.Key.position = Vector3.Lerp(kv.Key.position, kv.Value, avance);
        foreach (var l in m.bonds) MettreAJourLiaisonsVisuelles(l);
    }

    /// <summary>Forme de la molécule autour de son atome central (texte pour les explications), null pour 2 atomes.</summary>
    string FormeDe(Molecule m)
    {
        var atomesM = m.atoms.Where(a => a != null).ToList();
        if (atomesM.Count < 3) return null;
        var centre = atomesM.OrderByDescending(a => m.bonds.Count(b => b.estFormee && (b.atome1 == a || b.atome2 == a))).First();
        int n = m.bonds.Count(b => b.estFormee && (b.atome1 == centre || b.atome2 == centre));
        var e = ElementDe(centre);
        int doublets = GeometrieMolecule.DoubletsNonLiants(e, centre.liaisonsActives);
        if (n < 2 || e == null) return null;
        return $"Forme : {GeometrieMolecule.NomForme(n, doublets)} autour de {e.Symbole}. Ses {n} liaisons" +
               (doublets > 0 ? $" et ses {doublets} doublet{(doublets > 1 ? "s" : "")} non liant{(doublets > 1 ? "s" : "")}" : "") +
               " se repoussent et s'écartent le plus possible.";
    }

    void SuivreMoleculesTenues()
    {
        if (!MoleculesRigides) { deplacements.Clear(); return; }
        foreach (var m in molecules)
        {
            m.atoms.RemoveAll(a => a == null);
            var tenu = m.atoms.FirstOrDefault(a => a.GetComponent<AtomeVR>() is AtomeVR vr && vr.EstTenu);
            if (tenu == null || miseEnForme.ContainsKey(m)) { deplacements.Remove(m); continue; }
            var main = tenu.GetComponent<AtomeVR>().RotationMain;
            if (!deplacements.TryGetValue(m, out var d) || d.tenu != tenu)
            {
                var inv = Quaternion.Inverse(main);
                d = (tenu, main, m.atoms.Where(a => a != tenu)
                    .Select(a => (a, inv * (a.transform.position - tenu.transform.position), inv * a.transform.rotation)).ToList());
                deplacements[m] = d;
            }
            foreach (var (a, pos, rot) in d.rel)
                if (a != null) a.transform.SetPositionAndRotation(tenu.transform.position + main * pos, main * rot);
            foreach (var l in m.bonds) MettreAJourLiaisonsVisuelles(l);
        }
    }

    // ---------- API pour la liaison hydrogène ----------

    public Molecule MoleculeDe(AtomController atome) => FindMoleculeForAtom(atome);

    static bool TresElectronegatif(ElementChimique e) => e != null && (e.Symbole == "N" || e.Symbole == "O" || e.Symbole == "F");

    /// <summary>Les H liés (covalence) à un N, O ou F : ils portent une charge partielle δ+.</summary>
    public List<(AtomController h, AtomController porteur)> HydrogenesPolarises()
    {
        var r = new List<(AtomController, AtomController)>();
        foreach (var l in liaisons)
        {
            if (!l.estFormee || l.atome1 == null || l.atome2 == null) continue;
            var e1 = ElementDe(l.atome1);
            var e2 = ElementDe(l.atome2);
            if (e1?.Symbole == "H" && TresElectronegatif(e2)) r.Add((l.atome1, l.atome2));
            else if (e2?.Symbole == "H" && TresElectronegatif(e1)) r.Add((l.atome2, l.atome1));
        }
        return r;
    }

    /// <summary>Les N, O, F engagés dans une molécule : leurs doublets non liants peuvent attirer un H δ+.</summary>
    public List<AtomController> AtomesAccepteurs() =>
        atomes.Where(a => a != null && TresElectronegatif(ElementDe(a)) && FindMoleculeForAtom(a) != null).ToList();

    public static ElementChimique ElementDeAtome(AtomController a) => ElementDe(a);

    /// <summary>Formule usuelle de la molécule (texte riche) et son nom s'il est connu.</summary>
    public static (string formule, string nom) FormuleDe(Molecule m) =>
        FormuleChimique.Molecule(m.atoms.Where(a => a != null).Select(ElementDe));

    private Molecule FindMoleculeForAtom(AtomController atom)
    {
        foreach (var molecule in molecules)
        {
            if (molecule.atoms.Contains(atom))
            {
                return molecule;
            }
        }
        return null;
    }

    // Étiquette au-dessus de la molécule : formule usuelle, nom s'il est connu, complète ou non
    void UpdateMoleculeName(Molecule molecule)
    {
        molecule.atoms.RemoveAll(a => a == null);
        if (molecule.moleculeNameObject == null)
            molecule.moleculeNameObject = EtiquetteChimie.CreerAvecFond("MoleculeName", 1).gameObject;   // nom cherché par le nettoyage

        var texte = molecule.moleculeNameObject.GetComponent<TextMeshPro>();
        texte.text = EtiquetteChimie.TexteMolecule(molecule.atoms.Select(ElementDe), LiaisonsLibres(molecule));
        EtiquetteChimie.Placer(texte, molecule.atoms.Select(a => a.GetNoyauTransform()));
    }

    static ElementChimique ElementDe(AtomController atome)
    {
        var clic = atome.GetComponent<AtomClickable>();
        return ElementsChimiques.Trouver(clic != null ? clic.elementName : atome.name);
    }

    /// <summary>Texte de l'étiquette de la molécule qui contient cet atome (null s'il n'est pas lié) — pour les tests.</summary>
    public string TexteMoleculeDe(AtomController atome)
    {
        var m = FindMoleculeForAtom(atome);
        return m != null && m.moleculeNameObject != null ? m.moleculeNameObject.GetComponent<TextMeshPro>().text : null;
    }

    // // 🆕 AJOUTER ICI LES NOUVELLES FONCTIONS DE NETTOYAGE 🆕

    // /// <summary>
    // /// Nettoie complètement toutes les liaisons, molécules et remet la scène à l'état initial
    // /// À appeler avant de retourner au menu ou changer de scène
    // /// </summary>
    // public void NettoyageCompletScene()
    // {
    //     Debug.Log("🧹 Nettoyage complet de la scène en cours...");

    //     // 1. Détruire tous les objets visuels de liaisons
    //     foreach (var liaison in liaisons)
    //     {
    //         if (liaison != null && liaison.liaisonsVisuelles != null)
    //         {
    //             foreach (var objetVisuel in liaison.liaisonsVisuelles)
    //             {
    //                 if (objetVisuel != null)
    //                 {
    //                     Destroy(objetVisuel);
    //                 }
    //             }
    //             liaison.liaisonsVisuelles.Clear();
    //         }
    //     }

    //     // 2. Détruire tous les noms de molécules
    //     foreach (var molecule in molecules)
    //     {
    //         if (molecule != null && molecule.moleculeNameObject != null)
    //         {
    //             Destroy(molecule.moleculeNameObject);
    //         }
    //     }

    //     // 3. Remettre tous les atomes à l'état initial
    //     foreach (var atome in atomes)
    //     {
    //         if (atome != null)
    //         {
    //             // Réinitialiser les propriétés de liaison
    //             atome.liaisonsActives = 0;
    //             atome.estLie = false;

    //             // Remettre les modes visuels à normal
    //             atome.ActiverModeAttraction(false);
    //             atome.ActiverModeLiaison(false);

    //             // Réactiver l'interaction souris
    //             atome.ActiverInteractionSouris(true);

    //             // Défiger l'atome s'il était figé
    //             DefigerAtome(atome);

    //             // Rendre le nom de l'atome visible
    //             AfficherNomAtome(atome);
    //         }
    //     }

    //     // 4. Vider toutes les collections
    //     liaisons.Clear();
    //     molecules.Clear();

    //     Debug.Log($"✅ Nettoyage terminé ! {atomes.Count} atomes remis à l'état initial.");
    // }

    // /// <summary>
    // /// Version automatique qui se déclenche lors de la destruction du GameObject
    // /// </summary>
    // void OnDestroy()
    // {
    //     NettoyageCompletScene();
    // }

    // /// <summary>
    // /// Version qui peut être appelée lors du changement de scène
    // /// </summary>
    // void OnApplicationFocus(bool hasFocus)
    // {
    //     // Optionnel : nettoyer quand l'application perd le focus (retour menu manette)
    //     if (!hasFocus)
    //     {
    //         Debug.Log("🎮 Application a perdu le focus - nettoyage préventif");
    //         NettoyageCompletScene();
    //     }
    // }

    // /// <summary>
    // /// Fonction publique pour déclencher le nettoyage manuellement
    // /// Peut être appelée par d'autres scripts ou boutons UI
    // /// </summary>
    // public void ResetSceneComplete()
    // {
    //     NettoyageCompletScene();
    // }



}
