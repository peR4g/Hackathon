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
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";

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

        [TestCase("PlayersSwordman", "PlayerSwordmanMat", "knight_uv_palette")]
        [TestCase("PlayersSpearman", "PlayerSpearmanMat", "spearman_uv_palette")]
        [TestCase("PlayersArcher", "PlayerArcherMat", "archer_uv_palette")]
        [TestCase("PlayersCrossbow", "PlayerCrossbowMat", "crossbowman_uv_palette")]
        [TestCase("EnemySwordman", "EnemyMaterial", "warrior_uv_palette")]
        [TestCase("EnemyArcher", "EnemyMaterial", "warrior_uv_palette")]
        public void UnitPrefab_UsesOneSharedMaterial_OnOneSkinnedMesh(string modelName, string materialName, string expectedTexture)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/" + modelName + ".prefab");
            Assert.That(prefab, Is.Not.Null);

            Material expected = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/" + materialName + ".mat");
            Assert.That(expected, Is.Not.Null, $"Material '{materialName}' is missing.");

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                Assert.That(renderers.Length, Is.EqualTo(1),
                    "All parts are combined into one renderer: one unit must stay at one draw call.");

                SkinnedMeshRenderer renderer = renderers[0] as SkinnedMeshRenderer;
                Assert.That(renderer, Is.Not.Null, "The combined mesh must stay skinned to keep the bone animation.");
                Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(1));
                Assert.That(renderer.sharedMaterial, Is.SameAs(expected),
                    "The renderer must use the shared material instead of an embedded FBX material.");
                Assert.That(renderer.sharedMesh, Is.Not.Null);
                Assert.That(renderer.sharedMesh.vertexCount, Is.GreaterThan(0));
                Assert.That(renderer.bones.Length, Is.GreaterThan(0));
                Assert.That(renderer.rootBone, Is.Not.Null);

                Assert.That(expected.GetTexture("_BaseMap").name, Is.EqualTo(expectedTexture));
                Assert.That(expected.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                Assert.That(expected.enableInstancing, Is.True, "GPU instancing batches identical meshes across units.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void ArrowPrefab_UsesTheArcherMaterial()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/Arrow.prefab");
            Assert.That(prefab, Is.Not.Null);
            Material expected = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/PlayerArcherMat.mat");
            Assert.That(expected, Is.Not.Null);

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(renderers, Is.Not.Empty);
                foreach (MeshRenderer renderer in renderers)
                {
                    Assert.That(renderer.sharedMaterial, Is.SameAs(expected));
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void PlayersSwordman_UsesBorrowedIdle_BecauseItHasNoIdleClip()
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
                Assert.That(idle.name, Is.EqualTo("Idle"));
                Assert.That(AssetDatabase.GetAssetPath(idle), Does.EndWith("EnemySwordman.fbx"),
                    "PlayersSwordman imports no Idle take: the Idle state borrows one from the matching skeleton.");
                Assert.That(walk.name, Is.EqualTo("Walk"));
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
