using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Étiquette flottante au-dessus d'une molécule ou d'un composé ionique : formule, nom, état.
/// Toujours tournée vers le joueur et posée juste au-dessus des atomes.
/// </summary>
public static class EtiquetteChimie
{
    const float Taille = 0.5f;      // ≈ 5 cm de hauteur de ligne : lisible à 2 m dans le casque
    const float Marge = 0.06f;      // m entre le haut des atomes et le bas du texte

    public static TextMeshPro Creer(string nom)
    {
        var go = new GameObject(nom);
        var t = go.AddComponent<TextMeshPro>();
        t.fontSize = Taille;
        t.alignment = TextAlignmentOptions.Bottom;
        t.enableWordWrapping = false;
        t.color = Color.white;
        t.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f);
        t.rectTransform.pivot = new Vector2(0.5f, 0f);
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        return t;
    }

    /// <summary>Place l'étiquette au-dessus du groupe d'atomes, face au joueur.</summary>
    public static void Placer(TextMeshPro t, IEnumerable<Transform> atomes)
    {
        Vector3 centre = Vector3.zero;
        float haut = float.MinValue;
        int n = 0;
        foreach (var a in atomes)
        {
            if (a == null) continue;
            centre += a.position;
            haut = Mathf.Max(haut, a.position.y + Rayon(a));
            n++;
        }
        if (n == 0) return;
        centre /= n;
        t.transform.position = new Vector3(centre.x, haut + Marge, centre.z);
        TournerVersJoueur(t.transform);
    }

    public static void TournerVersJoueur(Transform t)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 dir = t.position - cam.transform.position;
        if (dir.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(dir, Vector3.up);
    }

    static float Rayon(Transform atome)
    {
        var vr = atome.GetComponentInParent<AtomeVR>();
        return vr != null ? vr.RayonVisuel : 0.12f;
    }

    /// <summary>Texte d'une molécule covalente : formule, puis nom et état (complète ou non).</summary>
    public static string TexteMolecule(IEnumerable<ElementChimique> atomes, int liaisonsLibres)
    {
        var (formule, nom) = FormuleChimique.Molecule(atomes);
        string ligne2 = nom ?? (liaisonsLibres == 0 ? "molécule stable" : null);
        string etat = liaisonsLibres > 0
            ? $"<color=#FFC857>incomplète : encore {liaisonsLibres} liaison{(liaisonsLibres > 1 ? "s" : "")} possible{(liaisonsLibres > 1 ? "s" : "")}</color>"
            : "<color=#7CFC8A>complète</color>";
        return $"<b>{formule}</b>" + (ligne2 != null ? $"\n<size=70%>{ligne2}</size>" : "") + $"\n<size=55%>{etat}</size>";
    }

    /// <summary>Texte d'un groupe d'ions : composé fini et nommé, ou ions présents et ce qui manque.</summary>
    public static string TexteIonique(IEnumerable<(ElementChimique, int)> ions, bool cristal)
    {
        var (formule, nom, charge, conseil, complet) = FormuleChimique.Ionique(ions);
        if (complet)
            return $"<b>{formule}</b>" + (nom != null ? $"\n<size=70%>{nom}</size>" : "") +
                   $"\n<size=55%><color=#7CFC8A>{(cristal ? "cristal ionique" : "composé ionique neutre")}</color></size>";
        string etat = charge != 0 ? $"charge totale {(charge > 0 ? "+" + charge : charge.ToString())}" : "ions pas encore stables : il manque des électrons à échanger";
        return $"<b>{formule}</b>\n<size=55%><color=#FFC857>{etat}</color></size>" +
               (conseil != null ? $"\n<size=55%>{conseil}</size>" : "");
    }
}
