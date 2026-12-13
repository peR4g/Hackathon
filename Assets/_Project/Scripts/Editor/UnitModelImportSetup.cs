using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // Приводит импорт моделей юнитов из Art/Models/Units к одному виду: Generic-риг с аватаром
    // (без аватара Unity не создаёт Animator), четыре клипа Idle/Walk/Attack/Death, Idle и Walk зациклены,
    // камеры и источники света из FBX не импортируются. Стрела — статичная модель, её не трогаем.
    // Меню: Hackathon/Combat/Units - Apply Import Settings. Повторный запуск безопасен.
    public static class UnitModelImportSetup
    {
        private const string ModelsFolder = "Assets/_Project/Art/Models/Units";
        private const string MenuPath = "Hackathon/Combat/Units - Apply Import Settings";
        private const string ArrowFileName = "Arrow.fbx";

        [MenuItem(MenuPath)]
        public static void Apply()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder });
            int configured = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".fbx") || path.EndsWith(ArrowFileName))
                {
                    continue; // стрела — статичный меш без анимаций
                }

                if (Configure(path))
                {
                    configured++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[UnitModelImportSetup] Configured {configured} unit model(s) in {ModelsFolder}.");
        }

        private static bool Configure(string path)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[UnitModelImportSetup] {path} is not a ModelImporter asset and was skipped.");
                return false;
            }

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                Debug.LogWarning($"[UnitModelImportSetup] {path} imports no animation takes; the model stays static.");
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                return false;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                RenameClip(clips[i]);
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            return true;
        }

        // Имена клипов из FBX — «Armature|Idle» и т. п. В контроллере и оверрайдах нужны короткие
        // и одинаковые у всех моделей: Idle, Walk, Attack, Death. Ходьба и покой зациклены,
        // атака и смерть — одноразовые.
        private static void RenameClip(ModelImporterClipAnimation clip)
        {
            string take = clip.takeName;
            if (take.EndsWith("Idle"))
            {
                clip.name = "Idle";
                SetLoop(clip, true);
            }
            else if (take.EndsWith("Walk"))
            {
                clip.name = "Walk";
                SetLoop(clip, true);
            }
            else if (take.EndsWith("Attack1"))
            {
                clip.name = "Attack";
                SetLoop(clip, false);
            }
            else if (take.EndsWith("Death"))
            {
                clip.name = "Death";
                SetLoop(clip, false);
            }
        }

        private static void SetLoop(ModelImporterClipAnimation clip, bool loop)
        {
            clip.loopTime = loop;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Default;
        }
    }
}
