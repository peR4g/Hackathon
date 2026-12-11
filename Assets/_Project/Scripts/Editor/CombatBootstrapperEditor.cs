using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // Подписывает расстановку прямо в окне Scene: видно, где враги, союзники,
    // их станции и точка атаки. В режиме Play подписи рисуют сами юниты (UnitView).
    [CustomEditor(typeof(Hackathon.Combat.CombatBootstrapper))]
    public sealed class CombatBootstrapperEditor : UnityEditor.Editor
    {
        private void OnSceneGUI()
        {
            if (Application.isPlaying)
            {
                return;
            }

            SerializedObject so = serializedObject;

            SerializedProperty enemies = so.FindProperty("_enemySpawnPoints");
            for (int i = 0; i < enemies.arraySize; i++)
            {
                var armyPoint = enemies.GetArrayElementAtIndex(i).objectReferenceValue as Hackathon.Combat.ArmyPoint;
                if (armyPoint != null)
                {
                    Handles.Label(armyPoint.transform.position + Vector3.up * 0.9f,
                        "Враг " + (i + 1) + " ×" + armyPoint.UnitCount);
                }
            }

            SerializedProperty allies = so.FindProperty("_allySpawnPoints");
            for (int i = 0; i < allies.arraySize; i++)
            {
                var armyPoint = allies.GetArrayElementAtIndex(i).objectReferenceValue as Hackathon.Combat.ArmyPoint;
                if (armyPoint != null)
                {
                    Handles.Label(armyPoint.transform.position + Vector3.up * 0.9f,
                        "Союзник " + (i + 1) + " ×" + armyPoint.UnitCount);
                }
            }

            SerializedProperty stations = so.FindProperty("_allyStationPoints");
            int stationCount = Mathf.Min(stations.arraySize, allies.arraySize);
            for (int i = 0; i < stationCount; i++)
            {
                Transform marker = stations.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                if (marker != null)
                {
                    Handles.Label(marker.position + Vector3.up * 0.4f, "Станция союзника " + (i + 1));
                }
            }

            SerializedProperty walls = so.FindProperty("_forbiddenZones");
            for (int i = 0; i < walls.arraySize; i++)
            {
                Transform marker = walls.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                if (marker != null)
                {
                    Handles.Label(marker.position + Vector3.up * 0.7f, "Стена " + (i + 1));
                }
            }

            SerializedProperty gates = so.FindProperty("_gateMarkers");
            for (int i = 0; i < gates.arraySize; i++)
            {
                Transform marker = gates.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                if (marker != null)
                {
                    Handles.Label(marker.position + Vector3.up * 1.4f, "Ворота " + (i + 1));
                }
            }

            SerializedProperty point = so.FindProperty("_targetPointPosition");
            Handles.Label(point.vector3Value + Vector3.up * 0.7f, "Точка атаки врагов");
        }
    }
}
