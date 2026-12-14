using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Hackathon.Editor
{
    // Собирает префабы юнитов и стрелы из моделей Art/Models/Units, общий AnimatorController
    // и оверрайды клипов под каждую модель. Каждый префаб юнита — пустой корень с масштабом 1,
    // внутри модель, отмасштабированная до высоты 1 и посаженная ступнями на пол (y = 0).
    // Стрела — по центру, длиной 0.45 и остриём вперёд (+Z).
    // Части моделей конвертируются в MeshFilter + MeshRenderer с одним материалом на сторону:
    // материал врагов — отдельный ассет EnemyMaterial, материал союзников берётся из FBX.
    // Меню: Hackathon/Combat/Units - Build Unit Prefabs. Повторный запуск пересобирает ассеты.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class UnitPrefabBuilder
    {
        private const string MenuPath = "Hackathon/Combat/Units - Build Unit Prefabs";
        private const string ModelsFolder = "Assets/_Project/Art/Models/Units";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Combat/Units";
        private const string AnimationsFolder = "Assets/_Project/Animations/Units";
        private const string ControllerPath = AnimationsFolder + "/UnitAnimator.controller";
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";
        private const string EnemyMaterialPath = MaterialsFolder + "/EnemyMaterial.mat";
        private const string ArrowMaterialPath = MaterialsFolder + "/PlayerArcherMat.mat";
        private const string GeneratedMeshesFolder = ModelsFolder + "/GeneratedMeshes";
        private const string FallbackIdleFbxPath = ModelsFolder + "/EnemySwordman.fbx";
        private const float UnitHeight = 1f;
        private const float ArrowLength = 0.45f;

        // Параметры Animator'а: одинаковые у всех моделей.
        private const string SpeedParameter = "Speed";
        private const string AttackParameter = "Attack";
        private const string DeadParameter = "Dead";

        private sealed class UnitModel
        {
            public string Name;
            public string FbxPath;
            public string MaterialPath;
            public bool IsEnemy;
        }

        // Модели юнитов и их общие внешние материалы: один материал на модель,
        // чтобы включённый GPU instancing батчил одинаковые меши между юнитами.
        private static readonly UnitModel[] Models =
        {
            new UnitModel { Name = "PlayersSwordman", FbxPath = ModelsFolder + "/PlayersSwordman.fbx", MaterialPath = MaterialsFolder + "/PlayerSwordmanMat.mat" },
            new UnitModel { Name = "PlayersSpearman", FbxPath = ModelsFolder + "/PlayersSpearman.fbx", MaterialPath = MaterialsFolder + "/PlayerSpearmanMat.mat" },
            new UnitModel { Name = "PlayersArcher", FbxPath = ModelsFolder + "/PlayersArcher.fbx", MaterialPath = MaterialsFolder + "/PlayerArcherMat.mat" },
            new UnitModel { Name = "PlayersCrossbow", FbxPath = ModelsFolder + "/PlayersCrossbow.fbx", MaterialPath = MaterialsFolder + "/PlayerCrossbowMat.mat" },
            new UnitModel { Name = "EnemySwordman", FbxPath = ModelsFolder + "/EnemySwordman.fbx", MaterialPath = EnemyMaterialPath, IsEnemy = true },
            new UnitModel { Name = "EnemyArcher", FbxPath = ModelsFolder + "/EnemyArcher.fbx", MaterialPath = EnemyMaterialPath, IsEnemy = true }
        };

        [MenuItem(MenuPath)]
        public static void Build()
        {
            EnsureFolderPath(PrefabsFolder);
            EnsureFolderPath(AnimationsFolder);

            AnimatorController controller = BuildBaseController();
            if (controller == null)
            {
                Debug.LogError("[UnitPrefabBuilder] Base controller was not built; prefabs are skipped.");
                return;
            }

            int built = 0;
            for (int i = 0; i < Models.Length; i++)
            {
                Material material = ResolveMaterial(Models[i]);
                if (material != null && BuildUnitPrefab(Models[i], controller, material))
                {
                    built++;
                }
            }

            Material arrowMaterial = ResolveArrowMaterial();
            if (arrowMaterial != null && BuildArrowPrefab(arrowMaterial))
            {
                built++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[UnitPrefabBuilder] Built {built} prefab(s) in {PrefabsFolder}.");
        }

        // ---------- Контроллер ----------

        // Общий контроллер: Idle и Walk переключаются параметром Speed, Attack — триггером,
        // Death — булевым Dead (из любого состояния, без выхода). Один и тот же контроллер
        // лежит в основе всех оверрайдов, поэтому клипы моделей подставляются без копирования логики.
        private static AnimatorController BuildBaseController()
        {
            AnimationClip idle = FindClip(Models[4].FbxPath, "Idle");
            AnimationClip walk = FindClip(Models[4].FbxPath, "Walk");
            AnimationClip attack = FindClip(Models[4].FbxPath, "Attack");
            AnimationClip death = FindClip(Models[4].FbxPath, "Death");
            if (idle == null || walk == null || attack == null || death == null)
            {
                Debug.LogError("[UnitPrefabBuilder] EnemySwordman is missing one of Idle/Walk/Attack/Death clips.");
                return null;
            }

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(SpeedParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(AttackParameter, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(DeadParameter, AnimatorControllerParameterType.Bool);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idleState = machine.AddState("Idle");
            idleState.motion = idle;
            AnimatorState walkState = machine.AddState("Walk");
            walkState.motion = walk;
            AnimatorState attackState = machine.AddState("Attack");
            attackState.motion = attack;
            AnimatorState deathState = machine.AddState("Death");
            deathState.motion = death;
            machine.defaultState = idleState;

            AddSpeedTransition(idleState, walkState, AnimatorConditionMode.Greater);
            AddSpeedTransition(walkState, idleState, AnimatorConditionMode.Less);
            AddAttackTransition(idleState, attackState);
            AddAttackTransition(walkState, attackState);

            AnimatorStateTransition attackToIdle = attackState.AddTransition(idleState);
            attackToIdle.hasExitTime = true;
            attackToIdle.exitTime = 1f;
            attackToIdle.hasFixedDuration = true;
            attackToIdle.duration = 0.1f;

            AnimatorStateTransition deathTransition = machine.AddAnyStateTransition(deathState);
            deathTransition.hasExitTime = false;
            deathTransition.hasFixedDuration = true;
            deathTransition.duration = 0.05f;
            deathTransition.canTransitionToSelf = false;
            deathTransition.AddCondition(AnimatorConditionMode.If, 0f, DeadParameter);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void AddSpeedTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.1f;
            transition.AddCondition(mode, 0.1f, SpeedParameter);
        }

        private static void AddAttackTransition(AnimatorState from, AnimatorState attack)
        {
            AnimatorStateTransition transition = from.AddTransition(attack);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0.05f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, AttackParameter);
        }

        // ---------- Оверрайды клипов ----------

        private static AnimatorOverrideController BuildOverrideController(AnimatorController baseController, UnitModel model)
        {
            AnimationClip idle = FindClip(model.FbxPath, "Idle");
            if (idle == null)
            {
                // У PlayersSwordman нет своего Idle. Иначе он вечно проигрывает Walk и выглядит
                // бегущим на месте; берём Idle с такой же Generic-скелеткой.
                idle = FindClip(FallbackIdleFbxPath, "Idle");
            }

            if (idle == null)
            {
                idle = FindClip(model.FbxPath, "Walk");
            }

            AnimationClip walk = FindClip(model.FbxPath, "Walk");
            AnimationClip attack = FindClip(model.FbxPath, "Attack");
            AnimationClip death = FindClip(model.FbxPath, "Death");
            if (idle == null || walk == null || attack == null || death == null)
            {
                Debug.LogError($"[UnitPrefabBuilder] {model.Name} is missing one of Idle/Walk/Attack/Death clips.");
                return null;
            }

            string path = AnimationsFolder + "/" + model.Name + ".overrideController";
            if (AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            AnimatorOverrideController overrides = new AnimatorOverrideController(baseController);
            overrides["Idle"] = idle;
            overrides["Walk"] = walk;
            overrides["Attack"] = attack;
            overrides["Death"] = death;
            AssetDatabase.CreateAsset(overrides, path);
            return overrides;
        }

        // Клип по короткому имени (Idle/Walk/Attack/Death): после UnitModelImportSetup они переименованы,
        // но поиск по суффиксу take оставляет сборщик рабочим и на нетронутом импорте.
        private static AnimationClip FindClip(string fbxPath, string clipName)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            AnimationClip fallback = null;
            for (int i = 0; i < assets.Length; i++)
            {
                AnimationClip clip = assets[i] as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__"))
                {
                    continue;
                }

                if (clip.name == clipName)
                {
                    return clip;
                }

                if (fallback == null && clip.name.EndsWith("|" + clipName))
                {
                    fallback = clip;
                }
            }

            return fallback;
        }

        // ---------- Префабы ----------

        private static bool BuildUnitPrefab(UnitModel model, AnimatorController baseController, Material material)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(model.FbxPath);
            if (asset == null)
            {
                Debug.LogError($"[UnitPrefabBuilder] Model '{model.FbxPath}' was not found.");
                return false;
            }

            AnimatorOverrideController overrides = BuildOverrideController(baseController, model);
            if (overrides == null)
            {
                return false;
            }

            // Трансформ модели не трогаем: в FBX бывают неоднородные масштабы и повороты корня
            // (у стрелы, например, масштаб 0.0004/0.0161/0.0138), и сброс их ломает форму.
            GameObject instance = (GameObject)Object.Instantiate(asset);
            instance.name = model.Name + "Model";

            // Сначала убираем скиннинг: MeshRenderer меряет точный меш, без запаса AABB скиннинга,
            // поэтому рост 1 получается без погрешности.
            UnitPartConverter.Convert(instance, material, GeneratedMeshesFolder + "/" + model.Name);

            if (!TryGetBounds(instance, out Bounds bounds) || bounds.size.y <= 0.0001f)
            {
                Debug.LogError($"[UnitPrefabBuilder] '{model.Name}' has no measurable renderer bounds.");
                Object.DestroyImmediate(instance);
                return false;
            }

            // Корень префаба остаётся с масштабом 1: калибровка живёт в дочернем узле Calibration,
            // чтобы UnitView мог навесить префаб на юнита без пересчёта размеров.
            GameObject root = new GameObject(model.Name);
            GameObject calibrator = new GameObject("Calibration");
            calibrator.transform.SetParent(root.transform, false);
            instance.transform.SetParent(calibrator.transform, false);
            float scale = UnitHeight / bounds.size.y;
            // Модели авторингованы лицом в −X: доворачиваем на +90°, чтобы перед стал +Z,
            // иначе UnitView разворачивал бы их боком к направлению движения.
            Quaternion rotation = Quaternion.Euler(0f, 90f, 0f);
            Vector3 rotatedCenter = rotation * (bounds.center * scale);
            calibrator.transform.localRotation = rotation;
            calibrator.transform.localScale = Vector3.one * scale;
            calibrator.transform.localPosition = new Vector3(
                -rotatedCenter.x,
                -bounds.min.y * scale,
                -rotatedCenter.z);

            RemoveForbiddenComponents(root);

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = instance.GetComponentInChildren<Animator>(true);
            }

            if (animator == null)
            {
                Debug.LogError($"[UnitPrefabBuilder] '{model.Name}' has no Animator after import; run the import setup first.");
                Object.DestroyImmediate(root);
                return false;
            }

            animator.runtimeAnimatorController = overrides;
            animator.applyRootMotion = false;

            string prefabPath = PrefabsFolder + "/" + model.Name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
            Object.DestroyImmediate(root);
            if (!success)
            {
                Debug.LogError($"[UnitPrefabBuilder] Failed to save '{prefabPath}'.");
                return false;
            }

            return true;
        }

        private static bool BuildArrowPrefab(Material material)
        {
            string fbxPath = ModelsFolder + "/Arrow.fbx";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null)
            {
                Debug.LogError($"[UnitPrefabBuilder] Model '{fbxPath}' was not found.");
                return false;
            }

            GameObject instance = (GameObject)Object.Instantiate(asset);
            instance.name = "ArrowModel";

            if (!TryGetBounds(instance, out Bounds bounds) || bounds.size.z <= 0.0001f)
            {
                Debug.LogError("[UnitPrefabBuilder] Arrow has no measurable renderer bounds.");
                Object.DestroyImmediate(instance);
                return false;
            }

            GameObject root = new GameObject("Arrow");
            GameObject calibrator = new GameObject("Calibration");
            calibrator.transform.SetParent(root.transform, false);
            instance.transform.SetParent(calibrator.transform, false);
            float scale = ArrowLength / bounds.size.z;
            // у модели острие смотрит в −Z, а снаряд летит по +Z — разворачиваем вокруг Y
            Quaternion rotation = Quaternion.Euler(0f, 180f, 0f);
            calibrator.transform.localRotation = rotation;
            calibrator.transform.localScale = Vector3.one * scale;
            calibrator.transform.localPosition = -(rotation * (bounds.center * scale));

            RemoveForbiddenComponents(root);

            Renderer[] arrowRenderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < arrowRenderers.Length; i++)
            {
                arrowRenderers[i].sharedMaterial = material;
            }

            string prefabPath = PrefabsFolder + "/Arrow.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
            Object.DestroyImmediate(root);
            if (!success)
            {
                Debug.LogError($"[UnitPrefabBuilder] Failed to save '{prefabPath}'.");
                return false;
            }

            return true;
        }

        // ---------- Вспомогательное ----------

        private static bool TryGetBounds(GameObject instance, out Bounds bounds)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return true;
        }

        // Модели импортируются без камер и света, но FBX бывают разные: в префаб они попасть не должны.
        private static void RemoveForbiddenComponents(GameObject root)
        {
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Object.DestroyImmediate(colliders[i]);
            }

            Camera[] cameras = root.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                Object.DestroyImmediate(cameras[i]);
            }

            Light[] lights = root.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Object.DestroyImmediate(lights[i]);
            }
        }

        // Материал модели — внешний ассет из Art/Materials. GPU instancing включается всегда:
        // одинаковые меши одного юнита батчатся между экземплярами, а не рисуются по одному.
        private static Material ResolveMaterial(UnitModel model)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(model.MaterialPath);
            if (material == null && model.IsEnemy)
            {
                material = CreateEnemyMaterial();
            }

            if (material == null)
            {
                Debug.LogError($"[UnitPrefabBuilder] Material '{model.MaterialPath}' was not found.");
                return null;
            }

            EnableInstancing(material);
            return material;
        }

        private static Material ResolveArrowMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(ArrowMaterialPath);
            if (material == null)
            {
                Debug.LogError($"[UnitPrefabBuilder] Arrow material '{ArrowMaterialPath}' was not found.");
                return null;
            }

            EnableInstancing(material);
            return material;
        }

        private static void EnableInstancing(Material material)
        {
            if (material.enableInstancing)
            {
                return;
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        // Страховка для свежего клона без EnemyMaterial: материал врагов из warrior-палитры.
        private static Material CreateEnemyMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[UnitPrefabBuilder] URP Lit shader was not found; EnemyMaterial is unavailable.");
                return null;
            }

            Material material = new Material(shader);
            material.name = "EnemyMaterial";
            Texture2D palette = AssetDatabase.LoadAssetAtPath<Texture2D>(ModelsFolder + "/warrior_uv_palette.png");
            if (palette != null)
            {
                material.SetTexture("_BaseMap", palette);
            }

            AssetDatabase.CreateAsset(material, EnemyMaterialPath);
            return material;
        }

        private static void EnsureFolderPath(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
