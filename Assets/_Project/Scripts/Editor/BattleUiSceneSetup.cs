using System;
using System.Collections.Generic;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Grid;
using Hackathon.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Проводка боевого UI в демо-сцене Alexey2: канал запросов состояния, конфиг волн, HUD волн, пауза и
    // экран исхода. Повторный запуск безопасен: ассет создаётся один раз, корни префабов находятся по имени,
    // ссылки обновляются. YAML сцены руками не правим (AGENTS.md) — только через этот инструмент.
    public static class BattleUiSceneSetup
    {
        private const string MenuPath = "Hackathon/Scenes/Alexey 2 - Wire Battle UI";
        private const string LogPrefix = "[BattleUiSceneSetup] ";

        private const string ScenePath = "Assets/_Project/Scenes/TestScenes/Alexey2.unity";
        private const string StateRequestPath = "Assets/_Project/ScriptableObjects/Events/GameStateRequest.asset";
        private const string StateChangedPath = "Assets/_Project/ScriptableObjects/Events/GameStateChanged.asset";
        private const string WaveConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyWavesConfig.asset";

        private const string WaveHudPrefabPath = "Assets/_Project/UI/Prefabs/WaveHud.prefab";
        private const string PauseMenuPrefabPath = "Assets/_Project/UI/Prefabs/PauseMenu.prefab";
        private const string EndScreenPrefabPath = "Assets/_Project/UI/Prefabs/EndScreen.prefab";

        private const string WaveHudRootName = "WaveHud";
        private const string PauseMenuRootName = "PauseMenu";
        private const string EndScreenRootName = "EndScreen";

        [MenuItem(MenuPath)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameStateRequestEvent request = EnsureAsset<GameStateRequestEvent>(StateRequestPath);
            GameStateEvent changed = AssetDatabase.LoadAssetAtPath<GameStateEvent>(StateChangedPath);
            CombatWaveConfig waves = AssetDatabase.LoadAssetAtPath<CombatWaveConfig>(WaveConfigPath);
            if (request == null || changed == null || waves == null)
            {
                Debug.LogError(LogPrefix + "Missing GameStateRequest, GameStateChanged or EnemyWavesConfig asset.");
                return;
            }

            GameObject waveHudRoot = EnsurePrefabInstance(WaveHudPrefabPath, WaveHudRootName, scene);
            GameObject pauseMenuRoot = EnsurePrefabInstance(PauseMenuPrefabPath, PauseMenuRootName, scene);
            GameObject endScreenRoot = EnsurePrefabInstance(EndScreenPrefabPath, EndScreenRootName, scene);
            if (waveHudRoot == null || pauseMenuRoot == null || endScreenRoot == null)
            {
                return;
            }

            GameBootstrapper game = FindInScene<GameBootstrapper>(scene);
            CombatBootstrapper combat = FindInScene<CombatBootstrapper>(scene);
            GridBootstrapper grid = FindInScene<GridBootstrapper>(scene);
            if (game == null || combat == null || grid == null)
            {
                Debug.LogError(LogPrefix + "Alexey2 must contain GameBootstrapper, CombatBootstrapper and GridBootstrapper.");
                return;
            }

            int undoGroup = Undo.GetCurrentGroup();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Wire Battle UI");
            try
            {
                SetReference(game, "_gameStateRequestEvent", request);
                SetReference(game, "_endScreen", endScreenRoot.GetComponent<EndScreenView>());

                SetReference(combat, "_gameStateChangedEvent", changed);
                SetReference(combat, "_gameStateRequestEvent", request);
                SetReference(combat, "_waveConfig", waves);
                SetReference(combat, "_waveHud", waveHudRoot.GetComponent<WaveHudView>());
                SetReference(combat, "_pauseMenu", pauseMenuRoot.GetComponent<PauseMenuView>());

                SetReference(grid, "_gameStateChangedEvent", changed);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.LogError(LogPrefix + "Wiring failed, the scene is left unsaved: " + exception.Message);
                return;
            }

            Undo.CollapseUndoOperations(undoGroup);

            List<string> keptUnsaved = new List<string>();
            if (!SaveGuard.SaveScene(scene, keptUnsaved))
            {
                Debug.LogError(LogPrefix + "The scene was not saved.");
                return;
            }

            Debug.Log(LogPrefix + "Alexey2 wired: GameStateRequest, EnemyWavesConfig, WaveHud, PauseMenu, EndScreen."
                + (keptUnsaved.Count > 0 ? " Kept unsaved: " + string.Join(", ", keptUnsaved) : string.Empty));
        }

        private static T EnsureAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            SaveGuard.SaveAsset(asset);
            return asset;
        }

        private static GameObject EnsurePrefabInstance(string prefabPath, string rootName, Scene scene)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError(LogPrefix + "Missing prefab " + prefabPath + ". Run " + "Hackathon/UI - Rebuild Battle UI Prefabs first.");
                return null;
            }

            GameObject existing = FindRoot(scene, rootName);
            if (existing != null)
            {
                if (PrefabUtility.GetCorrespondingObjectFromSource(existing) == prefab)
                {
                    return existing;
                }

                UnityEngine.Object.DestroyImmediate(existing);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = rootName;
            Undo.RegisterCreatedObjectUndo(instance, "Add " + rootName);
            return instance;
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                {
                    return roots[i];
                }
            }

            return null;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static void SetReference(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException(
                    target.GetType().Name + " has no serialized field '" + field + "'.");
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
