using UnityEngine;

public class MenuButton : MonoBehaviour
{
    public enum ButtonType { VisualiserAtom, RealiserLiaison, LiaisonIonique, LiaisonHydrogene, LiaisonCovalente, Quitter }
    public ButtonType buttonType;

    private Transform menuParent;
    private bool menuDeplace = false;
    private Vector3 menuOffset = new Vector3(2f, 0, 0);

    void Start()
    {
        menuParent = transform.root; 
    }

    void OnMouseDown()
    {
        switch (buttonType)
        {
            case ButtonType.VisualiserAtom:
                DeplacerMenu();
                Debug.Log("▶ Visualiser un atome");
                break;

            case ButtonType.RealiserLiaison:
                ToggleSousMenu();
                Debug.Log("▶ Afficher/Masquer sous-menu des liaisons");
                break;

            case ButtonType.LiaisonIonique:
                DeplacerMenu();
                Debug.Log("▶ Liaison Ionique sélectionnée");
                break;

            case ButtonType.LiaisonHydrogene:
                DeplacerMenu();
                Debug.Log("▶ Liaison Hydrogène sélectionnée");
                break;

            case ButtonType.LiaisonCovalente:
                DeplacerMenu();
                Debug.Log("▶ Liaison Covalente sélectionnée");
                break;

            case ButtonType.Quitter:
                Debug.Log("▶ Quitter le programme");
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
                break;
        }
    }

    void DeplacerMenu()
    {
        if (!menuDeplace)
        {
            menuParent.position += menuOffset;
            menuDeplace = true;
        }
    }

    void ToggleSousMenu()
    {
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(!child.gameObject.activeSelf);
        }
    }
}