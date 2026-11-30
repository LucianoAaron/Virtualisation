using UnityEditor;
using UnityEngine;

/// <summary>
/// Réglages d'import du laboratoire exporté depuis Blender (Assets/Models/NouveauLabo).
/// Appliqués une seule fois par asset (marqueur dans userData) pour ne pas écraser
/// les réglages faits ensuite à la main dans l'inspecteur.
/// </summary>
public class NouveauLaboImport : AssetPostprocessor
{
    public const string Dossier = "Assets/Models/NouveauLabo";
    const string Marqueur = "VirtualChimie.NouveauLabo";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Dossier)) return;
        var importer = (ModelImporter)assetImporter;
        if (importer.userData == Marqueur) return;

        importer.useFileScale = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.addCollider = false;            // colliders ajoutés au cas par cas par l'installateur
        importer.isReadable = false;             // économise la mémoire sur Quest
        importer.meshCompression = ModelImporterMeshCompression.Low;
        importer.generateSecondaryUV = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.userData = Marqueur;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Dossier)) return;
        var importer = (TextureImporter)assetImporter;
        if (importer.userData == Marqueur) return;

        importer.maxTextureSize = 2048;          // PC / éditeur
        importer.mipmapEnabled = true;
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android",                    // Quest
            overridden = true,
            maxTextureSize = 1024,
            format = TextureImporterFormat.ASTC_6x6,
        });
        importer.userData = Marqueur;
    }
}
