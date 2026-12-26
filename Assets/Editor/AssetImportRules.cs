using UnityEditor;
using UnityEngine;

/// <summary>Import settings for UI art and music, applied by folder.</summary>
public class AssetImportRules : AssetPostprocessor
{
    /// <summary>Raise this number after a change here, so that Unity imports the files again.</summary>
    public override uint GetVersion() => 6;

    void OnPreprocessTexture()
    {
        if (assetPath.StartsWith(PbrFolder)) { LargeTexture(); return; }
        if (assetPath.StartsWith("Assets/Textures/World/") || assetPath.StartsWith("Assets/Models/Textures/")) { WorldTexture(); return; }
        if (!assetPath.StartsWith("Assets/Resources/UI/") && !assetPath.StartsWith("Assets/Icon/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = assetPath.Contains("icon_") || assetPath.Contains("round");
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }

    public const string PbrFolder = "Assets/Textures/PBR_4K/";

    /// <summary>Every colour map keeps 4096 pixels on PC. So do the normal maps of concrete and floor, the others have 2048.
    /// Roughness changes slowly over a surface, so 1024 are enough.
    /// BC1 and BC5 keep the whole game near 550 MB. Phones get 2048 in ASTC.</summary>
    static readonly string[] Close = { "Concrete", "Floor" };

    void LargeTexture()
    {
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool bump = file.EndsWith("_Normal");
        int size = file.EndsWith("_Roughness") ? 1024 : bump && System.Array.IndexOf(Close, file.Replace("_Normal", "")) < 0 ? 2048 : 4096;
        var importer = (TextureImporter)assetImporter;
        if (assetPath.EndsWith("_Normal.jpg")) importer.textureType = TextureImporterType.NormalMap;
        bool rough = assetPath.EndsWith("_Roughness.jpg");
        if (rough)
        {
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromGrayScale; // gives the texture an alpha channel
        }
        importer.anisoLevel = 16;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = size, format = bump ? TextureImporterFormat.BC5 : rough ? TextureImporterFormat.DXT5 : TextureImporterFormat.DXT1 });
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
    }

    /// <summary>URP Lit wants metallic in red and smoothness in alpha. The downloaded files hold roughness.</summary>
    void OnPostprocessTexture(Texture2D texture)
    {
        if (!assetPath.StartsWith(PbrFolder) || !assetPath.EndsWith("_Roughness.jpg")) return;
        string label = System.IO.Path.GetFileName(assetPath);
        byte metal = (byte)(label.StartsWith("Plate") || label.StartsWith("BluePlate") || label.StartsWith("Grate") ? 90 : label.StartsWith("Rust") || label.StartsWith("Corrugated") ? 45 : 0);
        for (int level = 0; level < texture.mipmapCount; level++)
        {
            var pixels = texture.GetPixels32(level);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(metal, 0, 0, (byte)(255 - pixels[i].g));
            texture.SetPixels32(pixels, level);
        }
    }

    /// <summary>The file name says what a PBR map holds: _albedo, _normal, _mask or _glow.</summary>
    void WorldTexture()
    {
        var importer = (TextureImporter)assetImporter;
        if (assetPath.EndsWith("_normal.png")) importer.textureType = TextureImporterType.NormalMap;
        if (assetPath.EndsWith("_mask.png")) importer.sRGBTexture = false;
        importer.wrapMode = assetPath.EndsWith("posters.png") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.mipMapsPreserveCoverage = assetPath.EndsWith("posters.png");
        // The five story monsters fill the screen during a capture.
        bool story = StoryMascot(assetPath), wide = story && !assetPath.EndsWith("_mask.png") && !assetPath.EndsWith("_glow.png");
        importer.anisoLevel = 16;
        importer.maxTextureSize = wide ? 4096 : 2048;
        if (story) importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = wide ? 2048 : 1024, format = TextureImporterFormat.ASTC_6x6 });
        if (story) importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = wide ? 4096 : 2048, format = assetPath.EndsWith("_normal.png") ? TextureImporterFormat.BC5 : assetPath.EndsWith("_mask.png") ? TextureImporterFormat.DXT5 : TextureImporterFormat.DXT1 });
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
    }

    public static bool StoryMascot(string path)
    {
        string file = System.IO.Path.GetFileName(path);
        return file.StartsWith("MascotEnemy") || file.StartsWith("MimicMascot") || file.StartsWith("MascotCrawler") || file.StartsWith("MascotWarden") || file.StartsWith("MascotPrototype");
    }

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Models/")) return;
        var importer = (ModelImporter)assetImporter;
        // Without a rig type, Unity drops the bones.
        importer.animationType = assetPath.Contains("/Mascot") || assetPath.Contains("/Mimic") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = importer.importCameras = importer.importLights = false;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        if (assetPath.EndsWith("_FullMap.fbx")) importer.isReadable = true; // for the mesh colliders
    }

    void OnPreprocessAudio()
    {
        bool voice = assetPath.StartsWith("Assets/Audio/Voice/");
        if (!voice && !assetPath.StartsWith("Assets/Audio/Music/")) return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = voice ? 0.7f : 0.55f;
        importer.defaultSampleSettings = settings;
    }
}
