using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mémoire de l'allègement de la scène pour le Quest (menu Virtual Chimie > Alléger la scène) : les pièces d'origine,
/// dont le rendu est coupé (leurs colliders servent toujours), et les meshes fusionnés qui les remplacent à l'écran.
/// Permet de tout rétablir ou de refaire l'opération après une réexportation du labo.
/// </summary>
public class DecorAllege : MonoBehaviour
{
    /// <summary>Calque du décor fusionné (nom « DecorFixe ») : les petites lumières des atomes ne l'éclairent pas.</summary>
    public const int Calque = 12;
    /// <summary>Calques éclairés par la lueur d'un atome : tout sauf le décor.</summary>
    public const int MasqueLueur = ~(1 << Calque);

    public List<Renderer> originaux = new List<Renderer>();
    public List<GameObject> fusions = new List<GameObject>();
}
