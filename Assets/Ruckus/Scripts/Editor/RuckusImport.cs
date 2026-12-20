using UnityEditor;
using UnityEngine;

namespace Ruckus.EditorTools
{
    /// <summary>Import rules: Blender FBX (1 unit = 1 m, no materials/animation), crisp UI textures, FX textures clamped.</summary>
    public class RuckusImport : AssetPostprocessor
    {
        public override uint GetVersion() => 5;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Ruckus/Models")) return;
            var mi = (ModelImporter)assetImporter;
            ConfigureModel(mi, assetPath);
        }

        public static void ConfigureModel(ModelImporter mi, string path)
        {
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.preserveHierarchy = true;
            mi.sortHierarchyByName = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = path.Contains("/Arena/") || path.Contains("/Heroes/"); // hero meshes are recoloured at runtime (skins)
            mi.addCollider = false;
            mi.optimizeMeshPolygons = true;
            mi.optimizeMeshVertices = true;
            mi.bakeAxisConversion = true;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Ruckus")) return;
            ConfigureTexture((TextureImporter)assetImporter, assetPath);
        }

        public static void ConfigureTexture(TextureImporter ti, string path)
        {
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            bool ui = path.Contains("/Resources/UI/") || path.Contains("/Resources/Icons/") || path.Contains("/Resources/Glyphs/") || path.Contains("/Resources/Renders/");
            bool fx = path.Contains("/Resources/FX/");
            ti.wrapMode = path.Contains("tex_grunge") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.mipmapEnabled = !ui;
            ti.textureCompression = ui ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            ti.filterMode = FilterMode.Bilinear;
            ti.anisoLevel = fx ? 1 : 4;
            ti.maxTextureSize = 2048;
            ti.npotScale = ui ? TextureImporterNPOTScale.None : TextureImporterNPOTScale.ToNearest;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Ruckus")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            bool music = assetPath.Contains("music_");
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = 0.75f;
            ai.defaultSampleSettings = s;
            ai.forceToMono = false;
        }
    }
}
