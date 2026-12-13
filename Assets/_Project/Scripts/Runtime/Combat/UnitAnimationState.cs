namespace Hackathon.Combat
{
    // Поза, которую показывает Animator юнита. Имена совпадают с состояниями UnitAnimator.controller.
    public enum UnitAnimationState
    {
        Idle,
        Walk,
        Attack,
        Dead
    }

    // Правило выбора позы: смерть важнее атаки, атака — ходьбы, ходьба — покоя.
    // Чистая функция без Unity: её проверяют EditMode-тесты, а UnitView только применяет результат.
    public static class UnitAnimationStateResolver
    {
        public static UnitAnimationState Resolve(bool isDead, bool isMoving, float attackPoseLeft)
        {
            if (isDead)
            {
                return UnitAnimationState.Dead;
            }

            if (attackPoseLeft > 0f)
            {
                return UnitAnimationState.Attack;
            }

            return isMoving ? UnitAnimationState.Walk : UnitAnimationState.Idle;
        }
    }
}
