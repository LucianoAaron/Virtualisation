using UnityEngine;

public class Atom : MonoBehaviour
{
    public string elementName;
    public string symbol;
    public int maxBonds;
    
    private int currentBonds = 0;
    public bool isBonded = false;

    // Vérifie si l'atome peut encore former une liaison
    public bool CanBond()
    {
        return currentBonds < maxBonds;
    }

    // Incrémente le compteur de liaisons
    public void AddBond()
    {
        if (CanBond())
        {
            currentBonds++;
        }
    }
}
