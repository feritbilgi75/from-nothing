using UnityEditor;
using UnityEngine;

namespace FromNothing.EditorTools
{
    /// <summary>
    /// Import rules for downloaded PBR textures (Assets/ThirdParty/PolyHaven, see Tools/AssetPipeline):
    /// *_nor_gl_* → normal map (OpenGL / Y+ convention, which Unity expects), *_arm_* and packed *_ms → linear data,
    /// albedo → sRGB. Terrain layers get stronger anisotropic filtering because they are seen at grazing angles.
    /// </summary>
    public sealed class PbrTextureImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            bool polyHaven = p.Contains("/ThirdParty/PolyHaven/");
            bool packed = p.Contains("/Art/Textures/Packed/");
            if (!polyHaven && !packed) return;
            var ti = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(p);
            if (file.Contains("_industrial"))
            {
                // Re-graded colour atlases: no mips / clamp so neighbouring palette cells never bleed.
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.sRGBTexture = !file.EndsWith("_ms");
                return;
            }
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = MaterialLibrary.IsTerrainTexture(file) ? 8 : 4;
            ti.maxTextureSize = file.EndsWith("_2k") ? 2048 : 1024;
            ti.textureCompression = TextureImporterCompression.Compressed;
            if (file.Contains("_nor_gl_") || file.EndsWith("_nor_gl"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (file.Contains("_arm_") || file.EndsWith("_ms") || file.EndsWith("_ao") || file.EndsWith("_rough") || file.Contains("_disp_"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.isReadable = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
            }
        }
    }
}
