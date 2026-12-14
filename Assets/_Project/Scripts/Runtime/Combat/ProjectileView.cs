using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкий вид летящего снаряда: держит отрезок полёта и сам себя убирает.
    // Логика боя о снаряде не знает — урон нанесён мгновенно, здесь только визуал.
    // Основа — вытянутый кубик-трассер; свой префаб (модель стрелы, шар требушета) задаётся в
    // CombatBootstrapper и, если он есть, ставится вместо кубика. Шар требушета летит по дуге вверх,
    // стрела — по прямой.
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
        private float _arcHeight;
        private float _speed = Speed;
        private float _worldScale = 1f;

        // Кладёт снаряд и разворачивает его по направлению полёта. from и to — в клетках мира (Y — высота полёта).
        // preserveScale — для готового префаба (шар требушета, модель стрелы): его масштаб не перетирается
        // размерами кубика-трассера. arcHeight > 0 — полёт по дуге вверх (снаряд требушета), 0 — прямая.
        // worldScale — размер клетки: скорость и трассер растут вместе с миром.
        public void Bind(Vector3 from, Vector3 to, bool preserveScale = false, float arcHeight = 0f, float worldScale = 1f)
        {
            _from = from;
            _to = to;
            _distance = Vector3.Distance(from, to);
            _flown = 0f;
            _arcHeight = arcHeight > 0f && !float.IsInfinity(arcHeight) ? arcHeight : 0f;
            _worldScale = worldScale > 0f && !float.IsNaN(worldScale) && !float.IsInfinity(worldScale) ? worldScale : 1f;
            _speed = Speed * _worldScale;

            transform.position = from;
            Vector3 direction = _distance > 0f ? (to - from) / _distance : Vector3.forward;
            if (direction != Vector3.forward)
            {
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }

            if (!preserveScale)
            {
                transform.localScale = new Vector3(TrailThickness, TrailThickness, TrailLength) * _worldScale;
            }
        }

        // Шаг полёта. true — снаряд ещё летит; на последнем шаге объект удаляется.
        public bool Tick(float deltaTime)
        {
            _flown += _speed * deltaTime;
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
            if (_arcHeight > 0f)
            {
                float t = _flown / _distance;
                transform.position += Vector3.up * (4f * _arcHeight * t * (1f - t));

                // снаряд летит по касательной к дуге, чтобы модель не смотрела в землю на подъёме
                Vector3 tangent = (_to - _from) + Vector3.up * (4f * _arcHeight * (1f - 2f * t));
                if (tangent.sqrMagnitude > 0.000001f)
                {
                    transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                }
            }

            return true;
        }
    }
}
