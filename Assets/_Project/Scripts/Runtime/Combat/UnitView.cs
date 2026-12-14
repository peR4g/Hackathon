using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкая вьюха боевой единицы: держит модель с анимациями (или примитив-плейсхолдер),
    // синхронизирует позицию, поворот и позу с логикой и ловит перетаскивание юнита мышью в окне Scene:
    // если Transform сдвинулся снаружи — юнит телепортируется в новое место.
    public sealed class UnitView : MonoBehaviour
    {
        // поза атаки держится столько секунд: клип одноразовый, а удар — раз в AttackInterval
        private const float AttackPoseSeconds = 0.35f;

        // сколько секунд лежит мёртвый юнит, прежде чем исчезнуть
        private const float DeathPoseSeconds = 1.2f;

        // корень вьюхи стоит в центре коллайдера, поэтому модель опускается ступнями на пол
        private const float ModelFootOffset = -0.5f;

        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private static readonly int AttackParameter = Animator.StringToHash("Attack");
        private static readonly int DeadParameter = Animator.StringToHash("Dead");

        private CombatUnit _unit;
        private TextMesh _label;
        private Transform _model;
        private Animator _animator;
        private Vector3 _lastSyncedPosition; // куда мы сами выставили transform в прошлый Sync

        private float _attackPoseLeft;
        private float _deathLeft;
        private bool _dying;
        private bool _deadParameter;
        private float _speedParameter = -1f; // −1 — параметр ещё не выставляли
        private UnitAnimationState _pose = UnitAnimationState.Idle;

        public CombatUnit Unit => _unit;

        public bool IsDying => _dying;

        // Привязывает вьюху к юниту. viewScale — размер юнита из конфига (CombatUnitConfig.ViewScale).
        public void Bind(CombatUnit unit, float viewScale)
        {
            if (_unit != null)
            {
                _unit.Attacked -= HandleAttacked;
            }

            _unit = unit;
            transform.localScale = Vector3.one * viewScale;
            _lastSyncedPosition = transform.position;
            CreateBody();
            CreateLabel();
            _unit.Attacked += HandleAttacked;
            Sync();
        }

        private void OnDestroy()
        {
            if (_unit != null)
            {
                _unit.Attacked -= HandleAttacked;
            }
        }

        // Тело юнита: сфера-триггер по его размеру. Триггер — потому что ход и расталкивание считает
        // логика, физика не должна двигать юнита и отвечать на клики по сетке. Радиус коллайдера
        // совпадает с CombatUnit.Radius: по нему можно наводиться мышью, а модель ставится на шар.
        private void CreateBody()
        {
            // у куба-плейсхолдера уже есть BoxCollider — тело всё равно должно быть круглым,
            // иначе углы цепляют соседей раньше, чем сёстры
            foreach (Collider existing in GetComponents<Collider>())
            {
                if (existing is SphereCollider)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(existing);
                }
                else
                {
                    DestroyImmediate(existing);
                }
            }

            SphereCollider body = gameObject.GetComponent<SphereCollider>();
            if (body == null)
            {
                body = gameObject.AddComponent<SphereCollider>();
            }

            body.isTrigger = true;
            body.radius = 0.5f; // localScale = viewScale, поэтому в мире радиус равен половине размера юнита
        }

        // Навешивает префаб модели (Art/Models/Units) дочерним «Model». Корень вьюхи остаётся
        // примитивом с коллайдером и подписью, но его меш выключается; модель откалибрована
        // до высоты 1 со ступнями в pivot, поэтому просто опускается на пол.
        public void AttachModel(GameObject modelPrefab)
        {
            if (modelPrefab == null)
            {
                return; // штатный путь примитива: модель не задана в конфиге
            }

            GameObject model = Instantiate(modelPrefab);
            model.name = "Model";
            model.transform.SetParent(transform, false);
            model.transform.localPosition = new Vector3(0f, ModelFootOffset, 0f);
            model.transform.localRotation = Quaternion.identity;

            MeshRenderer primitive = GetComponent<MeshRenderer>();
            if (primitive != null)
            {
                primitive.enabled = false;
            }

            _model = model.transform;
            _animator = model.GetComponentInChildren<Animator>(true);
            if (_animator == null)
            {
                GameLog.Warn(LogCategory.Gameplay,
                    $"Unit model '{modelPrefab.name}' has no Animator: the unit stays static.");
                return;
            }

            _animator.applyRootMotion = false;
            ApplyPose(force: true);
        }

        public void Sync()
        {
            if (_unit == null || _dying)
            {
                return; // мёртвый юнит уже лёг: позицию и подпись не трогаем
            }

            // transform изменился СНАРУЖИ — кто-то перетащил юнита в окне Scene.
            // Сравниваем с тем, что выставили сами в прошлый кадр: обычное движение юнита
            // так не считается, иначе каждый кадр телепортировал бы юнита назад и он «замер» бы.
            if (transform.position != _lastSyncedPosition)
            {
                _unit.TeleportTo(transform.position);
            }

            transform.position = _unit.Position;
            _lastSyncedPosition = _unit.Position;

            if (_label != null)
            {
                _label.text = (_unit.Team == UnitTeam.Enemy ? "Враг " : "Союзник ")
                    + _unit.Tag + " " + _unit.Health.ToString("0") + " HP";
            }

            FaceDirection();
            TickAttackPose();
            ApplyPose(force: false);
        }

        // Мёртвый юнит не исчезает сразу: он ложится, а вьюха живёт ещё DeathPoseSeconds секунд.
        // Возвращает true, когда позу смерти пора убирать вместе с объектом.
        public void BeginDeath()
        {
            if (_dying)
            {
                return;
            }

            _dying = true;
            _deathLeft = DeathPoseSeconds;
            if (_label != null)
            {
                _label.gameObject.SetActive(false);
            }

            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                SetSpeed(0f);
                SetDead(true);
            }
        }

        public bool TickDeath(float deltaTime)
        {
            if (!_dying)
            {
                return false;
            }

            _deathLeft -= deltaTime;
            return _deathLeft <= 0f;
        }

        private void HandleAttacked()
        {
            _attackPoseLeft = AttackPoseSeconds;
        }

        private void TickAttackPose()
        {
            if (_attackPoseLeft <= 0f)
            {
                return;
            }

            _attackPoseLeft -= Time.deltaTime;
            if (_attackPoseLeft < 0f)
            {
                _attackPoseLeft = 0f;
            }
        }

        // Модель смотрит туда, куда идёт, или на противника, которого бьёт. Корень вьюхи не вращается:
        // подпись остаётся вертикальной, а коллайдеру поворот не нужен.
        private void FaceDirection()
        {
            if (_model == null)
            {
                return;
            }

            Vector3 direction;
            if (_unit.FightTarget != null)
            {
                direction = _unit.FightTarget.Position - _unit.Position;
            }
            else if (_unit.MovedThisTick)
            {
                // только свой реальный шаг: стоящий юнит не дёргает yaw от расталкивания
                direction = _unit.Heading;
            }
            else
            {
                return; // стоит без цели — сохраняет последний поворот
            }

            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            _model.localRotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        // Поза пишется в Animator только при смене: Speed/Dead — по значению, Attack — триггером
        // на входе в позу атаки, иначе одноразовый клип перезапускался бы каждый кадр.
        private void ApplyPose(bool force)
        {
            UnitAnimationState pose = UnitAnimationStateResolver.Resolve(
                _unit.IsDead, _unit.MovedThisTick, _attackPoseLeft);
            if (pose == _pose && !force)
            {
                return;
            }

            _pose = pose;
            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                return;
            }

            switch (pose)
            {
                case UnitAnimationState.Dead:
                    SetSpeed(0f);
                    SetDead(true);
                    break;
                case UnitAnimationState.Attack:
                    SetSpeed(0f);
                    SetDead(false);
                    _animator.SetTrigger(AttackParameter);
                    break;
                case UnitAnimationState.Walk:
                    SetSpeed(1f);
                    SetDead(false);
                    break;
                default:
                    SetSpeed(0f);
                    SetDead(false);
                    break;
            }
        }

        private void SetSpeed(float speed)
        {
            if (Mathf.Approximately(_speedParameter, speed))
            {
                return;
            }

            _speedParameter = speed;
            _animator.SetFloat(SpeedParameter, speed);
        }

        private void SetDead(bool dead)
        {
            if (_deadParameter == dead)
            {
                return;
            }

            _deadParameter = dead;
            _animator.SetBool(DeadParameter, dead);
        }

        // маленькая подпись над юнитом, чтобы в Scene было видно, кто перед вами
        private void CreateLabel()
        {
            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 1.2f, 0f);

            _label = labelObject.AddComponent<TextMesh>();
            _label.fontSize = 48;
            _label.characterSize = 0.1f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.color = _unit.Team == UnitTeam.Enemy
                ? new Color(1f, 0.45f, 0.45f)
                : new Color(0.55f, 1f, 0.55f);

            // без назначения материала шрифта текст не отрисуется
            labelObject.GetComponent<MeshRenderer>().sharedMaterial = _label.font.material;
        }
    }
}
