using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

/// <summary>
/// Retire du manifeste final les permissions inutiles en classe, ajoutées par des bibliothèques lors de la fusion Gradle :
///  - INTERNET : l'application ne se connecte à rien ;
///  - EYE_TRACKING : sur un Quest Pro, le casque demanderait aux élèves l'accès au suivi de leurs yeux.
/// Les marques tools:node="remove" du manifeste « launcher » (le plus prioritaire) s'appliquent à toutes les bibliothèques.
/// </summary>
public class ManifesteQuest : IPostGenerateGradleAndroidProject
{
    public static readonly string[] PermissionsRetirees = { "android.permission.INTERNET", "com.oculus.permission.EYE_TRACKING" };
    const string Android = "http://schemas.android.com/apk/res/android";
    const string Outils = "http://schemas.android.com/tools";

    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string fichier = Path.Combine(path, "..", "launcher", "src", "main", "AndroidManifest.xml");
        if (!File.Exists(fichier)) { Debug.LogWarning("[ManifesteQuest] Manifeste introuvable : " + fichier); return; }
        var doc = new XmlDocument();
        doc.Load(fichier);
        var racine = doc.DocumentElement;
        racine.SetAttribute("xmlns:tools", Outils);
        foreach (string permission in PermissionsRetirees)
        {
            foreach (var deja in racine.ChildNodes.OfType<XmlElement>()
                         .Where(e => e.Name == "uses-permission" && e.GetAttribute("name", Android) == permission).ToList())
                racine.RemoveChild(deja);
            var retrait = doc.CreateElement("uses-permission");
            retrait.SetAttribute("name", Android, permission);
            retrait.SetAttribute("node", Outils, "remove");
            racine.AppendChild(retrait);
        }
        doc.Save(fichier);
        Debug.Log("[ManifesteQuest] Permissions retirées : " + string.Join(", ", PermissionsRetirees));
    }
}
