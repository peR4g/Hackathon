using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Пишет на диск только то, что вызвали сохранить, не трогая чужие несохранённые правки. SaveScene и SaveAssets
    // записывают все изменённые ассеты проекта сразу (как Ctrl+S), поэтому у остальных изменённых ассетов
    // признак «изменён» на время сохранения снимается и возвращается после: их правки остаются в редакторе
    // несохранёнными, как и были.
    public static class SaveGuard
    {
        // Сохраняет только сцену. keptUnsaved (может быть null) получает пути изменённых ассетов из Assets,
        // которые правят руками (конфиги, префабы), — для отчёта инструмента.
        public static bool SaveScene(Scene scene, List<string> keptUnsaved)
        {
            bool saved = false;
            WhileOthersAreNotDirty(
                null,
                keptUnsaved,
                delegate { saved = EditorSceneManager.SaveScene(scene); });
            return saved;
        }

        // Записывает на диск один ассет проекта (Assets или ProjectSettings), даже если обычное сохранение
        // его не пишет — так работает TagManager с тегами юнитов.
        public static void SaveAsset(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }

            WhileOthersAreNotDirty(asset, null, AssetDatabase.SaveAssets);
        }

        // saving — что сохранить; keepDirty — ассет, который saving должна записать (null, когда сохраняется сцена).
        private static void WhileOthersAreNotDirty(UnityEngine.Object keepDirty, List<string> keptUnsaved, Action saving)
        {
            List<UnityEngine.Object> unsavedAssets = new List<UnityEngine.Object>();
            foreach (UnityEngine.Object asset in Resources.FindObjectsOfTypeAll<UnityEngine.Object>())
            {
                if (asset == keepDirty || !EditorUtility.IsDirty(asset))
                {
                    continue;
                }

                string path = AssetDatabase.GetAssetPath(asset);
                bool projectAsset = path.StartsWith("Assets/", StringComparison.Ordinal)
                    || path.StartsWith("ProjectSettings/", StringComparison.Ordinal);
                if (!projectAsset)
                {
                    continue; // сцены и ресурсы редактора сохранение ассетов не записывает
                }

                unsavedAssets.Add(asset);

                // в отчёт — только то, что правят руками: импортированные объекты вроде Shader графов
                // редактор держит «изменёнными» постоянно, и они были бы шумом
                if (keptUnsaved != null && IsHandMade(asset) && path.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    keptUnsaved.Add(path);
                }

                EditorUtility.ClearDirty(asset);
            }

            try
            {
                saving();
            }
            finally
            {
                // даже если сохранение не удалось, чужие правки должны остаться «изменёнными»
                for (int i = 0; i < unsavedAssets.Count; i++)
                {
                    EditorUtility.SetDirty(unsavedAssets[i]);
                }
            }
        }

        private static bool IsHandMade(UnityEngine.Object asset)
        {
            return asset is ScriptableObject || asset is GameObject;
        }
    }
}
