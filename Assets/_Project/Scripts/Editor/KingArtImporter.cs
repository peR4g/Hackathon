using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

namespace Hackathon.Editor
{
    // Переводит картинки короля в папке Art/Anastasia в режим Sprite и собирает из них заглушечные спрайты.
    // Вызывается один раз (и повторно — безопасно): сами PNG и их .meta не правятся руками.
    public static class KingArtImporter
    {
        public const string Folder = "Assets/_Project/Art/Anastasia";

        // Пока файлов нет, состояния берут заглушки: покой — Anastasia, реакции — Anastasia2, чтобы
        // смена позы была видна. Отдельный файл состояния (по соглашению King<State>.png) перекрывает заглушку.
        public const string IdleFallback = "Anastasia.png";
        public const string ReactionFallback = "Anastasia2.png";

        [MenuItem("Hackathon/Art - Reimport King Sprites")]
        public static void Reimport()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Folder });
            int changed = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null || importer.textureType == TextureImporterType.Sprite)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.spritePixelsPerUnit = 100f;
                importer.SaveAndReimport();
                changed++;
            }

            Debug.Log($"[KingArtImporter] Sprites ready in {Folder}: reimported {changed}.");
        }

        // Спрайт состояния по имени файла; null — файла нет, тогда берётся fallback состояния.
        public static Sprite Load(string fileName, string fallbackFileName)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{fileName}");
            if (sprite != null)
            {
                return sprite;
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{fallbackFileName}");
        }

        // Покой: отдельный файл или заглушка покоя.
        public static Sprite LoadIdle()
        {
            return Load("KingIdle.png", IdleFallback);
        }

        // Реакция: отдельный файл или заглушка реакции.
        public static Sprite LoadReaction(string fileName)
        {
            return Load(fileName, ReactionFallback);
        }
    }
}
