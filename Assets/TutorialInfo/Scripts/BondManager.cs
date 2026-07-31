using System;
using UnityEngine;


public class BondManager : MonoBehaviour
{
    public static BondManager Instance;

    private void Awake()
    {
        Instance = this;
    }

    public void CreateBond(AtomClickable atomA, AtomClickable atomB)
    {
        if (atomA == null || atomB == null) return;

        var bondType = atomA.GetBondType();

        Debug.Log($"Création d'une liaison {bondType} entre {atomA.elementName} et {atomB.elementName}");

        Vector3 start = atomA.transform.position;
        Vector3 end = atomB.transform.position;
        Vector3 mid = (start + end) / 2;
        Vector3 dir = end - start;

        // 1. Créer un GameObject parent pour la molécule
        GameObject moleculeParent = new GameObject($"Molecule_{atomA.elementName}_{atomB.elementName}");
        moleculeParent.transform.position = mid;

        // 2. Créer une ligne ou cylindre entre les deux positions
        GameObject bond = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bond.transform.position = mid;
        bond.transform.up = dir.normalized;
        bond.transform.localScale = new Vector3(0.05f, dir.magnitude / 2, 0.05f);

        // 3. Changer couleur selon bondType
        Renderer rend = bond.GetComponent<Renderer>();
        rend.material.color = BondSelectionUI.Instance.GetBondColor(bondType);

        // 4. Parenter les atomes et la liaison au nouvel objet parent
        atomA.transform.SetParent(moleculeParent.transform);
        atomB.transform.SetParent(moleculeParent.transform);
        bond.transform.SetParent(moleculeParent.transform);

        // 5. Mettre à jour l'état des atomes
        Atom atomAScript = atomA.GetComponent<Atom>();
        Atom atomBScript = atomB.GetComponent<Atom>();

        if (atomAScript != null)
        {
            atomAScript.isBonded = true;
            atomAScript.AddBond(); // Assurez-vous que cette méthode existe et incrémente currentBonds
        }
        if (atomBScript != null)
        {
            atomBScript.isBonded = true;
            atomBScript.AddBond(); // Assurez-vous que cette méthode existe et incrémente currentBonds
        }
    }

    public void PrepareForInteractiveBond(AtomClickable atomA, AtomClickable atomB)
    {
        Debug.Log($"PRÉPARATION de la liaison interactive pour {atomA.elementName} et {atomB.elementName}");

        // Ajouter le script de liaison interactive à chaque atome
        InteractiveBond bondScriptA = atomA.gameObject.AddComponent<InteractiveBond>();
        InteractiveBond bondScriptB = atomB.gameObject.AddComponent<InteractiveBond>();

        // Leur dire avec qui ils doivent se lier
        bondScriptA.otherAtom = atomB;
        bondScriptB.otherAtom = atomA;

        Debug.Log("Les deux atomes sont maintenant prêts à être liés physiquement.");
    }

    
}
