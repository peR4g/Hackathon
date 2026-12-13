using Hackathon.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Префабы юнитов и стрелы: калибровка (рост 1, ступни на полу), аниматор с оверрайдом клипов
    // и отсутствие лишних компонентов. Конфиги юнитов должны ссылаться на эти префабы.
    public sealed class UnitModelPrefabTests
    {
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Combat/Units";
        private const string ConfigsFolder = "Assets/_Project/ScriptableObjects/Configs/Combat";

        [TestCase("PlayersSwordman")]
        [TestCase("PlayersSpearman")]
        [TestCase("PlayersArcher")]
        [TestCase("PlayersCrossbow")]
        [TestCase("EnemySwordman")]
        [TestCase("EnemyArcher")]
        public void UnitPrefab_IsOneUnitTall_WithFeetOnTheFloor(string modelName)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/" + modelName + ".prefab");
            Assert.That(prefab, Is.Not.Null, $"{modelName}.prefab is missing; run Hackathon/Combat/Units - Build Unit Prefabs.");

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                Assert.That(instance.transform.localScale, Is.EqualTo(Vector3.one),
                    "The prefab root stays at scale 1; calibration lives in the child.");

                Bounds bounds = Measure(instance);
                Assert.That(bounds.size.y, Is.EqualTo(1f).Within(0.01f), "The model is exactly one world unit tall.");
                Assert.That(bounds.min.y, Is.EqualTo(0f).Within(0.01f), "The pivot is at the feet: the model stands on the floor.");
                Assert.That(bounds.center.x, Is.EqualTo(0f).Within(0.01f), "The model is centred on the root.");
                Assert.That(bounds.center.z, Is.EqualTo(0f).Within(0.01f), "The model is centred on the root.");

                Assert.That(instance.GetComponentsInChildren<Collider>(true), Is.Empty,
                    "The unit body is a trigger on the view root; the model brings no colliders.");
                Assert.That(instance.GetComponentsInChildren<Camera>(true), Is.Empty);
                Assert.That(instance.GetComponentsInChildren<Light>(true), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [TestCase("PlayersSwordman")]
        [TestCase("PlayersSpearman")]
        [TestCase("PlayersArcher")]
        [TestCase("PlayersCrossbow")]
        [TestCase("EnemySwordman")]
        [TestCase("EnemyArcher")]
        public void UnitPrefab_HasAnAnimatorWithTheSharedController(string modelName)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/" + modelName + ".prefab");
            Assert.That(prefab, Is.Not.Null);

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                Animator animator = instance.GetComponentInChildren<Animator>(true);
                Assert.That(animator, Is.Not.Null, "Without an Animator the unit cannot play Idle/Walk/Attack/Death.");
                Assert.That(animator.applyRootMotion, Is.False, "The logic owns the position: root motion must stay off.");

                AnimatorOverrideController overrides = animator.runtimeAnimatorController as AnimatorOverrideController;
                Assert.That(overrides, Is.Not.Null, "Each model uses its own override controller.");

                AnimatorController baseController = overrides.runtimeAnimatorController as AnimatorController;
                Assert.That(baseController, Is.Not.Null);
                Assert.That(baseController.name, Is.EqualTo("UnitAnimator"));
                Assert.That(baseController.parameters.Length, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void PlayersSwordman_UsesWalkForIdle_BecauseItHasNoIdleClip()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/PlayersSwordman.prefab");
            GameObject instance = Object.Instantiate(prefab);
            try
            {
                Animator animator = instance.GetComponentInChildren<Animator>(true);
                AnimatorOverrideController overrides = (AnimatorOverrideController)animator.runtimeAnimatorController;

                AnimationClip idle = overrides["Idle"];
                AnimationClip walk = overrides["Walk"];
                Assert.That(idle, Is.Not.Null);
                Assert.That(idle.name, Is.EqualTo(walk.name),
                    "PlayersSwordman imports no Idle take, so the Idle state plays its Walk clip.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void ArrowPrefab_IsCentered_AndAboutFortyFiveCentimetresLong()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/Arrow.prefab");
            Assert.That(prefab, Is.Not.Null, "Arrow.prefab is missing; run Hackathon/Combat/Units - Build Unit Prefabs.");

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                Bounds bounds = Measure(instance);
                Assert.That(bounds.size.z, Is.EqualTo(0.45f).Within(0.02f), "The arrow is calibrated to 0.45 units along +Z.");
                Assert.That(bounds.center.magnitude, Is.LessThan(0.01f), "The projectile flies from its centre.");
                Assert.That(instance.GetComponentsInChildren<Collider>(true), Is.Empty,
                    "The arrow must not catch clicks on the grid.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [TestCase("AllyConfig", "PlayersSwordman")]
        [TestCase("ArcherConfig", "PlayersArcher")]
        [TestCase("EnemyConfig", "EnemySwordman")]
        [TestCase("EnemyArcherConfig", "EnemyArcher")]
        [TestCase("KnightConfig", "PlayersSpearman")]
        public void UnitConfig_ReferencesItsModelPrefab(string configName, string modelName)
        {
            CombatUnitConfig config = AssetDatabase.LoadAssetAtPath<CombatUnitConfig>(
                ConfigsFolder + "/" + configName + ".asset");
            Assert.That(config, Is.Not.Null);
            Assert.That(config.ModelPrefab, Is.Not.Null, $"{configName} has no model prefab.");
            Assert.That(config.ModelPrefab.name, Is.EqualTo(modelName));
            Assert.That(config.TryValidate(out string error), Is.True, error);
        }

        private static Bounds Measure(GameObject instance)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers, Is.Not.Empty, "The prefab has no renderers.");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }
    }
}
