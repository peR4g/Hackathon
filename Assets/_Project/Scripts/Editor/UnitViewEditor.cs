using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // Живой инспектор юнита: простым языком показывает, что юнит сейчас делает,
    // и подсказывает, что с ним можно делать (перетаскивать в Scene).
    [CustomEditor(typeof(Hackathon.Combat.UnitView))]
    public sealed class UnitViewEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var view = (Hackathon.Combat.UnitView)target;
            Hackathon.Combat.CombatUnit unit = view.Unit;

            if (unit == null)
            {
                EditorGUILayout.HelpBox("Юнит появится здесь в режиме Play (кнопка ▶ сверху).", MessageType.Info);
                return;
            }

            if (Application.isPlaying)
            {
                Repaint(); // чтобы значения обновлялись каждый кадр
            }

            EditorGUILayout.LabelField("Кто это",
                unit.Team == Hackathon.Combat.UnitTeam.Enemy ? "Враг" : "Союзник");
            EditorGUILayout.LabelField("Здоровье",
                unit.Health.ToString("0") + " / " + unit.MaxHealth.ToString("0"));
            EditorGUILayout.LabelField("Сейчас делает",
                unit.CurrentAction != null ? unit.CurrentAction.name : "ничего");
            EditorGUILayout.LabelField("Дерётся", unit.FightTarget != null ? "да" : "нет");
            EditorGUILayout.LabelField("Преследует врага", unit.HuntTarget != null ? "да" : "нет");
            EditorGUILayout.LabelField("Осталось идти", unit.Path.Count + " клеток");
            EditorGUILayout.LabelField("Станция", unit.StationPoint.ToString("F1"));

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Перетащи юнита мышью в окне Scene — он телепортируется и продолжит логику с нового места:\n" +
                "• союзник вернётся на свою станцию или атакует врага, если тот рядом;\n" +
                "• враг снова пойдёт к точке атаки.\n" +
                "Не ставь юнита в красные зоны (стены) — маршрут там не построится.",
                MessageType.Info);
        }
    }
}
