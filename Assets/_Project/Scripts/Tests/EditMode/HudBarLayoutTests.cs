using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Нижняя панель строительства не должна заходить под короля в правом нижнем углу.
    public sealed class HudBarLayoutTests
    {
        private const string HudPrefabPath = "Assets/_Project/UI/Prefabs/GameplayHud.prefab";

        [Test]
        public void BuildBar_IsPinnedToTheBottomLeftCorner()
        {
            var root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            try
            {
                var bar = root.transform.Find("BottomBuildBar") as RectTransform;
                Assert.That(bar, Is.Not.Null, "The HUD prefab keeps a BottomBuildBar.");

                Assert.That(bar.anchorMin, Is.EqualTo(Vector2.zero), "Anchored to the bottom-left corner, so growth goes right.");
                Assert.That(bar.anchorMax, Is.EqualTo(Vector2.zero));
                Assert.That(bar.pivot, Is.EqualTo(Vector2.zero));
                Assert.That(bar.anchoredPosition.x, Is.GreaterThan(0f));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
