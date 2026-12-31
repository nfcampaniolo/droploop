using UnityEditor;
using UnityEngine;

namespace Catena4.EditorTools
{
    /// <summary>I ritratti dei Maestri si importano come Sprite, piccoli e senza mipmap: basta rigenerarli.</summary>
    sealed class MasterImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/Masters/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.mipmapEnabled = false;
            t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 512;
        }
    }
}
