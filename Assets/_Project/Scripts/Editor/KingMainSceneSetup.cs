using Hackathon.Grid;
using Hackathon.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Добавляет готового короля (арт Анастасии) на главную сцену: инстанс King.prefab
    // корневым объектом (у префаба свой Canvas) и ссылка _kingView на GridBootstrapper.
    // Повторный запуск не плодит дубликаты и чинит только отсутствующие ссылки.
    public static class KingMainSceneSetup
    {
        private const string MenuPath = "Hackathon/UI - Add King To Main Scene";
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        private const string KingPrefabPath = "Assets/_Project/UI/Prefabs/King.prefab";

        [MenuItem(MenuPath)]
        public static void Apply()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path != MainScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                active = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            GameObject kingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KingPrefabPath);
            if (kingPrefab == null)
            {
                Debug.LogError($"{nameof(KingMainSceneSetup)}: prefab not found at {KingPrefabPath}.");
                return;
            }

            KingView kingView = Object.FindAnyObjectByType<KingView>();
            if (kingView == null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(kingPrefab);
                instance.name = "King";
                Undo.RegisterCreatedObjectUndo(instance, "Add King To Main Scene");
                kingView = instance.GetComponent<KingView>();
            }

            GridBootstrapper bootstrapper = Object.FindAnyObjectByType<GridBootstrapper>();
            if (bootstrapper == null)
            {
                Debug.LogError($"{nameof(KingMainSceneSetup)}: GridBootstrapper not found in Main.");
                return;
            }

            SerializedObject serialized = new SerializedObject(bootstrapper);
            SerializedProperty property = serialized.FindProperty("_kingView");
            if (property == null)
            {
                Debug.LogError($"{nameof(KingMainSceneSetup)}: _kingView field not found on GridBootstrapper.");
                return;
            }

            if (property.objectReferenceValue != kingView)
            {
                property.objectReferenceValue = kingView;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log($"{nameof(KingMainSceneSetup)}: King wired into {MainScenePath}.");
        }
    }
}
