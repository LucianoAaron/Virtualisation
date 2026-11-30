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
    private List<Molecule> molecules = new List<Molecule>();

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
        TrouverAtomesScene();
        PurgerLiaisonsOrphelines();
        GererAttractionsEtLiaisons();
        GererInputs();

        foreach (var molecule in molecules)
        {
            if (molecule.moleculeNameObject != null)
            {
                Vector3 center = molecule.GetCenterOfMass();
                Vector3 verticalOffset = Vector3.up * nameVerticalOffset;
                molecule.moleculeNameObject.transform.position = center + verticalOffset;
                molecule.moleculeNameObject.transform.LookAt(Camera.main.transform);
                molecule.moleculeNameObject.transform.Rotate(0, 180, 0);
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
        AtomController[] atomesTrouves = FindObjectsOfType<AtomController>();
        foreach (var atome in atomesTrouves)
        {
            if (!atomes.Contains(atome)) atomes.Add(atome);
        }
        atomes.RemoveAll(a => a == null);
    }

    // Supprime les liaisons dont un atome a été détruit (ex : AtomManager remplace le plus ancien)
    void PurgerLiaisonsOrphelines()
    {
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

        if (distance <= distanceLiaison)
        {
            float forceNouvelle = a1.prioriteLiaison + a2.prioriteLiaison;

            if (a1.valence - a1.liaisonsActives <= 0)
            {
                LiaisonData faible1 = TrouverLiaisonLaPlusFaible(a1);
                if (faible1 != null && (faible1.atome1.prioriteLiaison + faible1.atome2.prioriteLiaison) < forceNouvelle)
                {
                    RompreLiaison(faible1);
                }
            }
            if (a2.valence - a2.liaisonsActives <= 0)
            {
                LiaisonData faible2 = TrouverLiaisonLaPlusFaible(a2);
                if (faible2 != null && liaisons.Contains(faible2) && (faible2.atome1.prioriteLiaison + faible2.atome2.prioriteLiaison) < forceNouvelle)
                {
                    RompreLiaison(faible2);
                }
            }

            int capacite1 = a1.valence - a1.liaisonsActives;
            int capacite2 = a2.valence - a2.liaisonsActives;
            int ordrePossible = Mathf.Min(capacite1, capacite2);

            if (ordrePossible > 0)
            {
                FormerLiaison(liaison, ordrePossible);
                return;
            }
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
    }

    void CreerLiaisonVisuelle(LiaisonData liaison)
    {
        foreach (var vis in liaison.liaisonsVisuelles) Destroy(vis);
        liaison.liaisonsVisuelles.Clear();

        for (int i = 0; i < liaison.ordreLiaison; i++)
        {
            GameObject liaisonVisuelle;
            if (prefabLiaison != null)
                liaisonVisuelle = Instantiate(prefabLiaison, Vector3.zero, Quaternion.identity);
            else
                liaisonVisuelle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);

            liaisonVisuelle.name = $"Liaison_{liaison.atome1.name}_{liaison.atome2.name}_{i + 1}";

            foreach (Collider c in liaisonVisuelle.GetComponentsInChildren<Collider>(true))
                c.enabled = false;

            Renderer renderer = liaisonVisuelle.GetComponent<Renderer>() ?? liaisonVisuelle.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                if (materiauLiaison != null) renderer.material = materiauLiaison;
                else
                {
                    // "Standard" n'existe pas en URP
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    Material mat = new Material(shader);
                    mat.color = couleurLiaison;
                    renderer.material = mat;
                }
            }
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

    void MettreAJourLiaisonsVisuelles(LiaisonData liaison)
    {
        if (liaison.liaisonsVisuelles.Count == 0) return;

        Vector3 pos1 = liaison.atome1.GetNoyauPosition();
        Vector3 pos2 = liaison.atome2.GetNoyauPosition();

        Vector3 dir = (pos2 - pos1);
        float dist = dir.magnitude;
        if (dist < 1e-6f) return;
        Vector3 u = dir / dist;

        Vector3 decalageDir = Vector3.Cross(u, Vector3.up).normalized;
        if (decalageDir.sqrMagnitude < 0.1f) decalageDir = Vector3.Cross(u, Vector3.right).normalized;

        float espacement = epaisseurLiaison * 2.5f;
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

            switch (axeCylindre)
            {
                case CylinderAxis.Y:
                    t.rotation = Quaternion.FromToRotation(Vector3.up, u);
                    t.localScale = new Vector3(epaisseurLiaison, longueur * 0.5f, epaisseurLiaison);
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
        
        // 2. Supprimer chaque liaison individuellement
        foreach (var liaison in liaisonsACopier)
        {
            RompreLiaison(liaison);
        }
        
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

    void UpdateMoleculeName(Molecule molecule)
    {
        string name = GenerateMoleculeName(molecule);

        if (molecule.moleculeNameObject == null)
        {
            molecule.moleculeNameObject = new GameObject("MoleculeName");
            TextMeshPro textMesh = molecule.moleculeNameObject.AddComponent<TextMeshPro>();
            textMesh.alignment = TextAlignmentOptions.Center;
            textMesh.fontSize = moleculeNameSize;
            textMesh.color = Color.white;
        }

        Vector3 center = molecule.GetCenterOfMass();
        Vector3 verticalOffset = Vector3.up * nameVerticalOffset;
        molecule.moleculeNameObject.transform.position = center + verticalOffset;
        molecule.moleculeNameObject.GetComponent<TextMeshPro>().text = name;
    }

    private string GenerateMoleculeName(Molecule molecule)
    {
        Dictionary<string, int> elementCounts = new Dictionary<string, int>();
        foreach (var atom in molecule.atoms)
        {
            AtomClickable clickable = atom.GetComponent<AtomClickable>();
            if (clickable != null)
            {
                string symbol = GetElementSymbol(clickable.elementName);
                if (elementCounts.ContainsKey(symbol))
                {
                    elementCounts[symbol]++;
                }
                else
                {
                    elementCounts[symbol] = 1;
                }
            }
        }

        StringBuilder formula = new StringBuilder();
        var sortedSymbols = elementCounts.Keys.ToList();
        sortedSymbols.Sort();

        foreach (var symbol in sortedSymbols)
        {
            formula.Append(symbol);
            if (elementCounts[symbol] > 1)
            {
                formula.Append($"<sub>{elementCounts[symbol]}</sub>");
            }
        }

        return formula.ToString();
    }

    private string GetElementSymbol(string elementName)
    {
        switch (elementName)
        {
            case "Hydrogène": return "H";
            case "Oxygène": return "O";
            case "Carbone": return "C";
            case "Azote": return "N";
            default:
                if (elementName.Length > 0) return elementName.Substring(0, 1);
                return "?";
        }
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
