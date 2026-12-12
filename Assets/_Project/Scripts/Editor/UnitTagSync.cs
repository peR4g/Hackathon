using System;
using System.Collections.Generic;
using Hackathon.Combat;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // Создаёт в TagManager Unity-теги, которых не хватает конфигам юнитов (CombatUnitConfig.UnitTag).
    // Боёвка ставит тег типа на объект юнита, а Unity бросает исключение для несуществующего тега.
    public static class UnitTagSync
    {
        private const string MenuPath = "Hackathon/Combat/Sync Unit Tags";
        private const string LogPrefix = "[UnitTagSync] ";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";

        [MenuItem(MenuPath)]
        public static void SyncAllUnitTags()
        {
            List<string> tags = CollectUnitTags();
            int created = EnsureTagsExist(tags);

            Debug.Log(LogPrefix + "unit tags in configs: " + (tags.Count == 0 ? "none" : string.Join(", ", tags))
                + "; added to TagManager: " + created + ".");
        }

        // Теги всех конфигов юнитов проекта (без пустых), без повторов.
        public static List<string> CollectUnitTags()
        {
            List<string> tags = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:CombatUnitConfig"))
            {
                CombatUnitConfig config = AssetDatabase.LoadAssetAtPath<CombatUnitConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null && !string.IsNullOrWhiteSpace(config.UnitTag) && !tags.Contains(config.UnitTag))
                {
                    tags.Add(config.UnitTag);
                }
            }

            return tags;
        }

        // Добавляет в TagManager теги, которых там ещё нет. Возвращает число добавленных.
        public static int EnsureTagsExist(IEnumerable<string> tags)
        {
            UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath(TagManagerPath);
            if (tagManagerAssets.Length == 0)
            {
                throw new InvalidOperationException($"{TagManagerPath} is missing.");
            }

            SerializedObject tagManager = new SerializedObject(tagManagerAssets[0]);
            SerializedProperty tagList = tagManager.FindProperty("tags");
            if (tagList == null)
            {
                throw new InvalidOperationException($"{TagManagerPath} has no tags list.");
            }

            int created = 0;
            foreach (string tag in tags)
            {
                if (Contains(tagList, tag))
                {
                    continue;
                }

                tagList.arraySize++;
                tagList.GetArrayElementAtIndex(tagList.arraySize - 1).stringValue = tag;
                created++;
            }

            // на диск уходит только TagManager: обычное сохранение его не пишет, а SaveAssets записала бы
            // и другие изменённые ассеты проекта
            if (created > 0)
            {
                tagManager.ApplyModifiedProperties();
                SaveGuard.SaveAsset(tagManager.targetObject);
            }

            return created;
        }

        private static bool Contains(SerializedProperty tagList, string tag)
        {
            for (int i = 0; i < tagList.arraySize; i++)
            {
                if (tagList.GetArrayElementAtIndex(i).stringValue == tag)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
