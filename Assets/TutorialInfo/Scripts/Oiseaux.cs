using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quelques oiseaux qui tournent au-dessus de la cour, visibles par les fenêtres : ils battent des ailes puis planent.
/// Chaque oiseau = deux ailes (un petit mesh partagé), sans ombre ni collider.
/// </summary>
public class Oiseaux : MonoBehaviour
{
    public Material matiere;
    public int nombre = 5;
    [Tooltip("Centre des cercles de vol (monde)")] public Vector3 centre = new Vector3(0f, 0f, -2f);
    public float rayonMin = 10f, rayonMax = 14f;   // restent sous le dôme du panorama (20 m)
    public float hauteurMin = 5f, hauteurMax = 9f;
    public float envergure = 0.75f;

    class Oiseau
    {
        public Transform corps, aileG, aileD;
        public float rayon, hauteur, vitesse, angle, phase, sens, battement;
    }

    readonly List<Oiseau> vol = new List<Oiseau>();

    void Start()
    {
        if (matiere == null) return;
        var aile = MeshAile(envergure * 0.5f);
        var hasard = new System.Random(7);
        float R() => (float)hasard.NextDouble();
        for (int i = 0; i < nombre; i++)
        {
            var o = new Oiseau
            {
                rayon = Mathf.Lerp(rayonMin, rayonMax, R()),
                hauteur = Mathf.Lerp(hauteurMin, hauteurMax, R()),
                vitesse = Mathf.Lerp(5f, 7.5f, R()),
                angle = R() * Mathf.PI * 2f,
                phase = R() * 10f,
                sens = R() < 0.5f ? 1f : -1f,
                battement = Mathf.Lerp(9f, 12f, R()),
            };
            o.corps = new GameObject($"Oiseau {i + 1}").transform;
            o.corps.SetParent(transform, false);
            o.corps.gameObject.layer = gameObject.layer;
            o.aileG = Aile(o.corps, aile, -1f);
            o.aileD = Aile(o.corps, aile, 1f);
            vol.Add(o);
        }
    }

    Transform Aile(Transform corps, Mesh mesh, float cote)
    {
        var go = new GameObject(cote < 0f ? "Aile gauche" : "Aile droite");
        go.layer = gameObject.layer;
        go.transform.SetParent(corps, false);
        go.transform.localScale = new Vector3(cote, 1f, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = matiere;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return go.transform;
    }

    /// <summary>Aile vers +x, dessinée des deux côtés.</summary>
    static Mesh MeshAile(float l)
    {
        var v = new[] { new Vector3(0f, 0f, 0.07f), new Vector3(l * 0.55f, 0f, 0.05f), new Vector3(l, 0f, -0.04f), new Vector3(l * 0.45f, 0f, -0.09f), new Vector3(0f, 0f, -0.1f) };
        var m = new Mesh { name = "Aile d'oiseau", vertices = v, triangles = new[] { 0, 1, 3, 1, 2, 3, 0, 3, 4, 0, 3, 1, 1, 3, 2, 0, 4, 3 } };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void Update()
    {
        float t = Time.time, dt = Time.deltaTime;
        foreach (var o in vol)
        {
            o.angle += o.sens * o.vitesse / o.rayon * dt;
            float r = o.rayon + Mathf.Sin(t * 0.13f + o.phase) * 1.5f;
            var pos = centre + new Vector3(Mathf.Cos(o.angle) * r, o.hauteur + Mathf.Sin(t * 0.4f + o.phase) * 0.8f, Mathf.Sin(o.angle) * r);
            var cap = new Vector3(-Mathf.Sin(o.angle), 0f, Mathf.Cos(o.angle)) * o.sens;
            o.corps.SetPositionAndRotation(pos, Quaternion.LookRotation(cap) * Quaternion.Euler(0f, 0f, -o.sens * 14f));
            // Quelques battements puis un plané
            bool bat = Mathf.Repeat(t * 0.22f + o.phase, 1f) < 0.55f;
            float a = bat ? Mathf.Sin(t * o.battement + o.phase) * 38f : 6f + Mathf.Sin(t * 1.5f) * 2f;
            o.aileG.localRotation = Quaternion.Euler(0f, 0f, -a);
            o.aileD.localRotation = Quaternion.Euler(0f, 0f, a);
        }
    }
}
