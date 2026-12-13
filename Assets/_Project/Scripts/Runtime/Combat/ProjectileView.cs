using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкий вид летящего снаряда лучника: держит отрезок полёта и сам себя убирает.
    // Логика боя о снаряде не знает — урон нанесён мгновенно, здесь только визуал.
    // Основа — вытянутый кубик-трассер; свой префаб (модель стрелы) задаётся в CombatBootstrapper
    // и, если он есть, ставится вместо кубика без правки этого класса.
    public sealed class ProjectileView : MonoBehaviour
    {
        // скорость полёта в клетках в секунду: трассер долетает быстро и не отстаёт от боя
        private const float Speed = 24f;

        // тонкий вытянутый кубик: длина вдоль полёта, толщина поперёк
        private const float TrailLength = 0.45f;
        private const float TrailThickness = 0.06f;

        private Vector3 _from;
        private Vector3 _to;
        private float _distance;
        private float _flown;

        // Кладёт снаряд и разворачивает его по направлению полёта. from и to — в клетках мира (Y — высота полёта).
        // preserveScale — для готового префаба (шар требушета, модель стрелы): его масштаб не перетирается
        // размерами кубика-трассера.
        public void Bind(Vector3 from, Vector3 to, bool preserveScale = false)
        {
            _from = from;
            _to = to;
            _distance = Vector3.Distance(from, to);
            _flown = 0f;

            transform.position = from;
            Vector3 direction = _distance > 0f ? (to - from) / _distance : Vector3.forward;
            if (direction != Vector3.forward)
            {
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }

            if (!preserveScale)
            {
                transform.localScale = new Vector3(TrailThickness, TrailThickness, TrailLength);
            }
        }

        // Шаг полёта. true — снаряд ещё летит; на последнем шаге объект удаляется.
        public bool Tick(float deltaTime)
        {
            _flown += Speed * deltaTime;
            if (_flown >= _distance)
            {
                // в EditMode Destroy отложен до конца кадра — там нужен DestroyImmediate
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }
                else
                {
                    DestroyImmediate(gameObject);
                }

                return false;
            }

            transform.position = Vector3.Lerp(_from, _to, _flown / _distance);
            return true;
        }
    }
}
