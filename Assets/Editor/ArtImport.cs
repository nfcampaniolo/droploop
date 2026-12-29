using UnityEditor;

namespace Catena4.EditorTools
{
    /// <summary>Logo e icone: misure originali, senza compressione. Il logo in Resources e' uno Sprite.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        public override uint GetVersion() { return 1; }

        void OnPreprocessTexture()
        {
            bool logo = assetPath.StartsWith("Assets/Resources/Logo/");
            if (!logo && !assetPath.StartsWith("Assets/Art/")) return;
            var imp = (TextureImporter)assetImporter;
            if (logo) { imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; }
            imp.npotScale = TextureImporterNPOTScale.None; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
