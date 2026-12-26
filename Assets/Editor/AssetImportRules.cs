using UnityEditor;
using UnityEngine;

/// <summary>Import settings for UI art and music, applied by folder.</summary>
public class AssetImportRules : AssetPostprocessor
{
    /// <summary>Raise this number after a change here, so that Unity imports the files again.</summary>
    public override uint GetVersion() => 2;

    void OnPreprocessTexture()
    {
        if (assetPath.StartsWith("Assets/Textures/World/") || assetPath.StartsWith("Assets/Models/Textures/")) { WorldTexture(); return; }
        if (!assetPath.StartsWith("Assets/Resources/UI/") && !assetPath.StartsWith("Assets/Icon/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = assetPath.Contains("icon_") || assetPath.Contains("round");
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }

    /// <summary>The file name says what a PBR map holds: _albedo, _normal, _mask or _glow.</summary>
    void WorldTexture()
    {
        var importer = (TextureImporter)assetImporter;
        if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
        if (assetPath.EndsWith("_mask.png")) importer.sRGBTexture = false;
        importer.wrapMode = assetPath.EndsWith("posters.png") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.mipMapsPreserveCoverage = assetPath.EndsWith("posters.png");
        importer.anisoLevel = 4;
        importer.maxTextureSize = 2048;
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
    }

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Models/")) return;
        var importer = (ModelImporter)assetImporter;
        // Without a rig type, Unity drops the bones.
        importer.animationType = assetPath.Contains("/Mascot") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = importer.importCameras = importer.importLights = false;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
    }

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Audio/Music/")) return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.55f;
        importer.defaultSampleSettings = settings;
    }
}
