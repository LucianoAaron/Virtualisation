using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Ce que le joueur entend et sent quand une liaison se forme ou se rompt : un son spatialisé à l'endroit
/// de la liaison et une vibration dans la ou les manettes qui tiennent les atomes.
/// Les sons sont synthétisés au premier usage (aucun fichier audio à importer).
/// </summary>
public static class RetourSensoriel
{
    public enum Evenement { LiaisonSimple, LiaisonDouble, LiaisonTriple, LiaisonIonique, MoleculeComplete, Rupture, LiaisonHydrogene, DefiReussi, Etincelle, Reaction, Refus }

    const int Frequence = 44100;
    static readonly Dictionary<Evenement, AudioClip> sons = new Dictionary<Evenement, AudioClip>();

    /// <summary>Dernier événement joué (utilisé par les tests automatiques).</summary>
    public static Evenement? Dernier { get; private set; }
    public static int Compteur { get; private set; }

    public static void Jouer(Evenement e, Vector3 position, params GameObject[] atomes)
    {
        Dernier = e;
        Compteur++;
        S_assurerEcoute();
        AudioSource.PlayClipAtPoint(Son(e), position, e == Evenement.Rupture ? 0.6f : 0.9f);

        float amplitude, duree;
        switch (e)
        {
            case Evenement.MoleculeComplete: amplitude = 0.9f; duree = 0.35f; break;
            case Evenement.LiaisonIonique: amplitude = 0.7f; duree = 0.25f; break;
            case Evenement.Rupture: amplitude = 0.3f; duree = 0.1f; break;
            case Evenement.LiaisonHydrogene: amplitude = 0.25f; duree = 0.12f; break;   // liaison faible : vibration légère
            case Evenement.DefiReussi: amplitude = 1f; duree = 0.5f; break;
            case Evenement.Etincelle: amplitude = 0.6f; duree = 0.12f; break;
            case Evenement.Reaction: amplitude = 1f; duree = 0.6f; break;
            case Evenement.Refus: amplitude = 0.5f; duree = 0.07f; break;   // petit « non » bref dans la main
            default: amplitude = 0.4f + 0.15f * (e - Evenement.LiaisonSimple); duree = 0.15f; break;
        }
        Vibrer(amplitude, duree, atomes);
    }

    public static Evenement PourOrdre(int ordre) =>
        ordre >= 3 ? Evenement.LiaisonTriple : ordre == 2 ? Evenement.LiaisonDouble : Evenement.LiaisonSimple;

    // ---------- Vibration ----------

    /// <summary>Fait vibrer les manettes qui tiennent ces atomes ; si aucune ne les tient, les deux manettes.</summary>
    static void Vibrer(float amplitude, float duree, GameObject[] atomes)
    {
        var manettes = new HashSet<XRBaseControllerInteractor>();
        foreach (var atome in atomes)
        {
            if (atome == null) continue;
            var prise = atome.GetComponent<XRGrabInteractable>();
            if (prise == null) continue;
            foreach (var i in prise.interactorsSelecting)
                if (i is XRBaseControllerInteractor c) manettes.Add(c);
        }
        if (manettes.Count == 0)
            foreach (var c in Object.FindObjectsOfType<XRBaseControllerInteractor>())
                manettes.Add(c);
        foreach (var c in manettes)
            c.SendHapticImpulse(amplitude, duree);
    }

    // ---------- Son ----------

    static void S_assurerEcoute()
    {
        if (Object.FindObjectOfType<AudioListener>() != null) return;
        var cam = Camera.main;
        if (cam != null) cam.gameObject.AddComponent<AudioListener>();
    }

    static AudioClip Son(Evenement e)
    {
        if (sons.TryGetValue(e, out var clip) && clip != null) return clip;
        // (fréquence Hz, début s, durée s) : petites clochettes montantes pour une liaison, descendantes pour une rupture
        (float f, float t, float d)[] notes;
        float bruit = 0f, dureeBruit = 0f, filtre = 1f;   // souffle : amplitude, durée (s), lissage (1 = crépitement, petit = grondement)
        switch (e)
        {
            case Evenement.Etincelle: notes = new[] { (2637f, 0f, 0.06f), (3136f, 0.04f, 0.06f) }; bruit = 0.5f; dureeBruit = 0.22f; break;
            case Evenement.Reaction: notes = new[] { (262f, 0f, 0.7f), (392f, 0.05f, 0.7f), (523f, 0.15f, 0.8f), (784f, 0.3f, 0.9f) };
                                     bruit = 0.45f; dureeBruit = 0.6f; filtre = 0.08f; break;
            case Evenement.Refus: notes = new[] { (330f, 0f, 0.12f), (277f, 0.13f, 0.2f) }; break;                  // deux notes graves : « non »
            case Evenement.LiaisonSimple: notes = new[] { (784f, 0f, 0.35f) }; break;                               // sol
            case Evenement.LiaisonDouble: notes = new[] { (659f, 0f, 0.3f), (784f, 0.08f, 0.35f) }; break;           // mi sol
            case Evenement.LiaisonTriple: notes = new[] { (523f, 0f, 0.3f), (659f, 0.07f, 0.3f), (784f, 0.14f, 0.35f) }; break;
            case Evenement.LiaisonIonique: notes = new[] { (1175f, 0f, 0.12f), (880f, 0.05f, 0.18f), (587f, 0.12f, 0.4f) }; break;
            case Evenement.DefiReussi: notes = new[] { (523f, 0f, 0.25f), (659f, 0.12f, 0.25f), (784f, 0.24f, 0.25f), (1047f, 0.36f, 0.5f), (784f, 0.55f, 0.2f), (1047f, 0.65f, 0.8f) }; break;
            case Evenement.LiaisonHydrogene: notes = new[] { (1319f, 0f, 0.25f), (1568f, 0.06f, 0.3f) }; break;  // aigu et léger
            case Evenement.MoleculeComplete: notes = new[] { (523f, 0f, 0.4f), (659f, 0.1f, 0.4f), (784f, 0.2f, 0.4f), (1047f, 0.3f, 0.6f) }; break;
            default: notes = new[] { (392f, 0f, 0.25f), (294f, 0.1f, 0.3f) }; break;                               // rupture
        }
        float total = Mathf.Max(notes.Max(n => n.t + n.d), dureeBruit);
        var echantillons = new float[Mathf.CeilToInt(total * Frequence)];
        if (bruit > 0f)
        {
            var hasard = new System.Random(7);
            float lisse = 0f;
            int n = (int)(dureeBruit * Frequence);
            for (int i = 0; i < n && i < echantillons.Length; i++)
            {
                float s = i / (float)Frequence;
                lisse += filtre * ((float)hasard.NextDouble() * 2f - 1f - lisse);
                echantillons[i] += bruit * lisse * Mathf.Min(1f, s / 0.003f) * Mathf.Exp(-s * 6f / dureeBruit) * (filtre < 1f ? 3f : 1f);
            }
        }
        foreach (var (f, t, d) in notes)
        {
            int debut = (int)(t * Frequence), n = (int)(d * Frequence);
            for (int i = 0; i < n && debut + i < echantillons.Length; i++)
            {
                float s = i / (float)Frequence;
                float enveloppe = Mathf.Min(1f, s / 0.005f) * Mathf.Exp(-s * 7f / d);   // attaque courte, décroissance de cloche
                float onde = Mathf.Sin(2f * Mathf.PI * f * s) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * s);
                echantillons[debut + i] += 0.3f * enveloppe * onde;
            }
        }
        clip = AudioClip.Create("Son_" + e, echantillons.Length, 1, Frequence, false);
        clip.SetData(echantillons, 0);
        sons[e] = clip;
        return clip;
    }
}
