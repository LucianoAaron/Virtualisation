using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Rend attrapables les objets du labo (verrerie, microscopes, cahiers, chaises, tabourets, poubelles, squelette…).
/// Les groupes de pièces sont calculés dans l'éditeur (menu Virtual Chimie > Rendre les objets du labo attrapables) ;
/// au lancement, chaque groupe devient un objet physique : gravité, collisions, prise en main par les manettes.
/// Les murs, les bureaux, les armoires et le tableau restent fixes.
/// </summary>
public class ObjetsAttrapables : MonoBehaviour
{
    [System.Serializable]
    public class Groupe
    {
        public string nom;
        public Transform[] pieces;
        public float masse = 1f;
        public bool petit;   // petit objet : détection continue des collisions (ne traverse pas les tables)
    }

    public List<Groupe> groupes = new List<Groupe>();

    /// <summary>Objets créés au lancement (pour les tests).</summary>
    public static readonly List<Rigidbody> Objets = new List<Rigidbody>();

    /// <summary>MeshColliders qu'il a fallu passer en convexe au lancement (0 attendu : impossible sur le casque).</summary>
    public static int ConvexesAuLancement { get; private set; }

    void Start()
    {
        Objets.Clear();
        ConvexesAuLancement = 0;
        foreach (var g in groupes)
        {
            var pieces = g.pieces.Where(p => p != null).ToList();
            if (pieces.Count == 0) continue;
            var rendus = pieces.SelectMany(p => p.GetComponents<Renderer>()).ToList();
            Bounds b = rendus.Count > 0 ? rendus[0].bounds : new Bounds(pieces[0].position, Vector3.zero);
            foreach (var r in rendus) b.Encapsulate(r.bounds);

            var racine = new GameObject(g.nom).transform;
            racine.SetParent(transform, false);
            racine.position = b.center;
            foreach (var p in pieces)
            {
                p.SetParent(racine, true);
                // Obligatoire pour un objet mobile. Déjà réglé dans la scène (PreparerCollisionsAttrapables) : sur le casque,
                // les modèles ne sont pas lisibles et Unity ne pourrait pas recalculer la collision ici.
                foreach (var mc in p.GetComponents<MeshCollider>()) if (!mc.convex) { mc.convex = true; ConvexesAuLancement++; }
            }

            var corps = racine.gameObject.AddComponent<Rigidbody>();
            corps.mass = g.masse;
            corps.useGravity = true;
            corps.drag = 0.05f;
            corps.angularDrag = 0.2f;
            corps.interpolation = RigidbodyInterpolation.Interpolate;
            corps.collisionDetectionMode = g.petit ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;

            var prise = racine.gameObject.AddComponent<XRGrabInteractable>();
            prise.movementType = XRBaseInteractable.MovementType.VelocityTracking;   // reste bloqué par les tables et les murs
            prise.throwOnDetach = true;
            prise.useDynamicAttach = true;   // on l'attrape là où on le touche (chaise par le dossier…)

            corps.Sleep();   // immobile jusqu'à ce qu'on le touche
            Objets.Add(corps);
        }
        Debug.Log($"[ObjetsAttrapables] {Objets.Count} objets du labo attrapables.");
    }
}
