using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Survivors.EditorTools
{
    /// <summary>
    /// Однакові налаштування для всіх спрайтів: 16 пікселів = 1 метр, без згладжування і стиснення.
    /// Спрацьовує само, щойно новий PNG потрапляє в Resources/Sprites.
    /// </summary>
    public sealed class SpriteImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Sprites/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            // shape_* — коло, кільце і квадрат для тіней та ефектів: рівно 1 метр, далі їх масштабують.
            importer.spritePixelsPerUnit = assetPath.Contains("/shape_") ? 64 : 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            // Персонажі «стоять» на ногах, решта обертається навколо центра.
            bool character = assetPath.Contains("_anim_f") && !assetPath.Contains("coin");
            settings.spriteAlignment = (int)(character ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
            importer.SetTextureSettings(settings);
        }
    }

    public static class ProjectTools
    {
        [MenuItem("Survivors/Build for Windows")]
        public static void BuildWindows()
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                locationPathName = "Builds/Windows/NetworkedSurvivors.exe",
                target = BuildTarget.StandaloneWindows64,
            });
            Debug.Log("Build " + report.summary.result + ": " + report.summary.outputPath);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed");
        }
    }
}
