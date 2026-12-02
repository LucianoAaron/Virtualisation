using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Forme réelle d'une molécule (méthode VSEPR) : autour de chaque atome, les liaisons et les doublets non liants
/// s'écartent le plus possible. Nombre de « directions » = atomes liés + doublets non liants :
///  2 -> linéaire 180° (CO₂) ; 3 -> plane 120° (BF₃), coudée ~120° avec 1 doublet ;
///  4 -> tétraèdre 109,5° (CH₄), pyramide 107° avec 1 doublet (NH₃), coudée 104,5° avec 2 doublets (H₂O).
/// Calcule les positions cibles des atomes ; CovalentBondSystem les y amène en douceur.
/// </summary>
public static class GeometrieMolecule
{
    public const float Longueur = 0.40f;   // m entre deux noyaux liés (une liaison se forme à 0,5 m)

    /// <summary>Doublets non liants d'un atome : (électrons de valence − électrons engagés dans les liaisons) / 2.</summary>
    public static int DoubletsNonLiants(ElementChimique e, int electronsEngages)
    {
        if (e == null || e.ElectronsValence < 0 || e.Z <= 2) return 0;
        return Mathf.Max(0, (e.ElectronsValence - electronsEngages) / 2);
    }

    /// <summary>Angle réel entre deux liaisons selon le nombre de directions autour de l'atome.</summary>
    public static float Angle(int liaisons, int doublets)
    {
        int directions = liaisons + doublets;
        if (liaisons == 2) return directions <= 2 ? 180f : directions == 3 ? 120f : 104.5f;
        if (liaisons == 3) return directions == 3 ? 120f : 107f;
        return 109.47f;
    }

    /// <summary>Nom de la forme autour de l'atome central (pour les explications).</summary>
    public static string NomForme(int liaisons, int doublets)
    {
        int directions = liaisons + doublets;
        if (liaisons <= 1) return "linéaire";
        if (liaisons == 2) return directions <= 2 ? "linéaire (180°)" : directions == 3 ? "coudée (environ 120°)" : "coudée (104,5°)";
        if (liaisons == 3) return directions == 3 ? "triangulaire plane (120°)" : "pyramidale (107°)";
        return "tétraédrique (109,5°)";
    }

    /// <summary>
    /// Directions idéales de n liaisons dans un repère local (X droite, Y haut, Z profondeur), la première vers le bas.
    /// </summary>
    static List<Vector3> Directions(int n, float angle)
    {
        var d = new List<Vector3>();
        switch (n)
        {
            case 1: d.Add(Vector3.right); break;
            case 2:
                float a = angle / 2f * Mathf.Deg2Rad;   // V ouvert vers le bas (comme on dessine l'eau)
                d.Add(new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f));
                d.Add(new Vector3(-Mathf.Sin(a), -Mathf.Cos(a), 0f));
                break;
            case 3:
                if (angle >= 119f)   // plane
                    foreach (float phi in new[] { -90f, 30f, 150f })
                        d.Add(new Vector3(Mathf.Cos(phi * Mathf.Deg2Rad), Mathf.Sin(phi * Mathf.Deg2Rad), 0f));
                else                 // pyramide : les trois liaisons sous l'atome, le doublet au-dessus
                {
                    float cosA = Mathf.Cos(angle * Mathf.Deg2Rad);
                    float t = Mathf.Acos(Mathf.Sqrt((2f * cosA + 1f) / 3f));   // angle avec l'axe vertical
                    foreach (float phi in new[] { -90f, 30f, 150f })
                    {
                        float p = phi * Mathf.Deg2Rad;
                        d.Add(new Vector3(Mathf.Sin(t) * Mathf.Cos(p), -Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(p)));
                    }
                }
                break;
            default:   // tétraèdre (et au-delà : on s'en contente)
                d.Add(new Vector3(0f, -1f, 0f));
                float tt = 109.47f * Mathf.Deg2Rad;
                foreach (float phi in new[] { 90f, 210f, 330f })
                {
                    float p = phi * Mathf.Deg2Rad;
                    d.Add(new Vector3(Mathf.Sin(tt) * Mathf.Cos(p), -Mathf.Cos(tt), Mathf.Sin(tt) * Mathf.Sin(p)));
                }
                for (int i = 4; i < n; i++) d.Add(Random.onUnitSphere);
                break;
        }
        return d;
    }

    /// <summary>
    /// Positions cibles de tous les atomes, dans le repère du monde.
    /// <paramref name="ordres"/> : liaisons formées (atome1, atome2, ordre). <paramref name="ancre"/> reste où il est
    /// (l'atome tenu en main s'il y en a un, sinon l'atome central). La molécule fait face à <paramref name="oeil"/>.
    /// </summary>
    public static Dictionary<Transform, Vector3> Cibles(List<Transform> atomes, Dictionary<Transform, ElementChimique> elements,
        List<(Transform a, Transform b, int ordre)> ordres, Transform ancre, Vector3 oeil)
    {
        var cibles = new Dictionary<Transform, Vector3>();
        if (atomes.Count < 2) return cibles;
        Transform centre = atomes[0];
        var voisins = atomes.ToDictionary(a => a, a => new List<Transform>());
        var engages = atomes.ToDictionary(a => a, a => 0);
        foreach (var (a, b, o) in ordres)
        {
            if (!voisins.ContainsKey(a) || !voisins.ContainsKey(b)) continue;
            voisins[a].Add(b); voisins[b].Add(a);
            engages[a] += o; engages[b] += o;
        }

        // Diatomique : on garde l'orientation actuelle, seule la longueur est ajustée
        if (atomes.Count == 2)
        {
            Vector3 dir = atomes[1].position - atomes[0].position;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.right;
            cibles[atomes[0]] = Vector3.zero;
            cibles[atomes[1]] = dir.normalized * Longueur;
        }
        else
        {
            // Repère tourné vers le joueur : X à sa droite, Y vers le haut, Z dans la direction du regard
            Transform racine = atomes.OrderByDescending(a => voisins[a].Count).ThenByDescending(a => elements[a]?.Z ?? 0).First();
            centre = racine;
            Vector3 avant = racine.position - oeil; avant.y = 0f;
            if (avant.sqrMagnitude < 1e-4f) avant = Vector3.forward;
            var repere = Quaternion.LookRotation(avant.normalized, Vector3.up);

            cibles[racine] = Vector3.zero;
            var file = new Queue<(Transform atome, Transform parent)>();
            file.Enqueue((racine, null));
            while (file.Count > 0)
            {
                var (u, p) = file.Dequeue();
                var enfants = voisins[u].Where(v => v != p && !cibles.ContainsKey(v)).ToList();
                if (enfants.Count == 0) continue;
                int n = voisins[u].Count;
                var dirs = Directions(n, Angle(n, DoubletsNonLiants(elements[u], engages[u])));
                if (p == null)
                    dirs = dirs.Select(d => repere * d).ToList();
                else
                {
                    // La première direction pointe vers le parent ; les suivantes vont aux enfants
                    Vector3 versParent = (cibles[p] - cibles[u]).normalized;
                    var rot = Quaternion.FromToRotation(dirs[0], versParent);
                    dirs = dirs.Select(d => rot * d).Skip(1).ToList();
                }
                for (int i = 0; i < enfants.Count && i < dirs.Count; i++)
                {
                    cibles[enfants[i]] = cibles[u] + dirs[i] * Longueur;
                    file.Enqueue((enfants[i], u));
                }
            }
        }

        // L'ancre ne bouge pas : on décale tout le dessin pour qu'elle reste à sa place
        if (ancre == null || !cibles.ContainsKey(ancre)) ancre = centre;
        Vector3 decalage = ancre.position - cibles[ancre];
        return cibles.ToDictionary(kv => kv.Key, kv => kv.Value + decalage);
    }
}
