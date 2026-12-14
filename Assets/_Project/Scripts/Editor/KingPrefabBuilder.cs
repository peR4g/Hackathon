using Hackathon.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Editor
{
    // Собирает Assets/_Project/UI/Prefabs/King.prefab: Canvas в правом нижнем углу с картинкой короля.
    // Весь UI авторингован здесь, в рантайме ничего не создаётся (правило UI). Повторный запуск
    // пересобирает префаб с нуля и раскладывает спрайты состояний.
    public static class KingPrefabBuilder
    {
        private const string MenuPath = "Hackathon/UI - Rebuild King Prefab";
        private const string PrefabPath = "Assets/_Project/UI/Prefabs/King.prefab";

        [MenuItem(MenuPath)]
        public static void Build()
        {
            KingArtImporter.Reimport();

            var root = new GameObject("King", typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // ниже панели найма (10), выше сетки
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Квадрат-подложка в углу: раскладку и размеры считает KingView.ApplyLayout по своим полям.
            // RectMask2D обрезает широкий 16:9-спрайт по границам квадрата, чтобы король не вылезал наружу.
            var frameObject = new GameObject("Frame", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            RectTransform frame = (RectTransform)frameObject.transform;
            frame.SetParent(root.transform, false);
            Image frameImage = frameObject.GetComponent<Image>();
            frameImage.raycastTarget = false;

            var portraitObject = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            RectTransform portrait = (RectTransform)portraitObject.transform;
            portrait.SetParent(frame, false);

            Image image = portraitObject.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = KingArtImporter.LoadIdle();

            KingView view = root.AddComponent<KingView>();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_frame").objectReferenceValue = frame;
            serialized.FindProperty("_portrait").objectReferenceValue = image;
            serialized.FindProperty("_idle").objectReferenceValue = KingArtImporter.LoadIdle();
            serialized.FindProperty("_buildingPlaced").objectReferenceValue = KingArtImporter.LoadReaction("KingBuilding.png");
            serialized.FindProperty("_armySent").objectReferenceValue = KingArtImporter.LoadReaction("KingArmy.png");
            serialized.FindProperty("_townHallDestroyed").objectReferenceValue = KingArtImporter.LoadReaction("KingTownHallDestroyed.png");
            // Фон не рисуем: портрет висит над игрой, а не в тёмном квадрате; снизу отступ под панель билда.
            serialized.FindProperty("_frameSize").floatValue = 320f;
            serialized.FindProperty("_cornerInset").floatValue = 8f;
            serialized.FindProperty("_bottomInset").floatValue = 140f;
            serialized.FindProperty("_frameColor").colorValue = new Color(0.09f, 0.09f, 0.12f, 0f);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            view.ApplyLayout();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[KingPrefabBuilder] Saved " + PrefabPath);
        }
    }
}
