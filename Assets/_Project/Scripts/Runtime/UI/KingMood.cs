using System;
using UnityEngine;

namespace Hackathon.UI
{
    // Состояние «настроения» короля: покой и короткие реакции на события. Чистая логика без UI:
    // реакция держится ReactionSeconds и сама возвращается в покой, повторное событие того же вида
    // только продлевает её. Вид (спрайт) выбирает вьюха по текущему состоянию.
    public sealed class KingMood
    {
        public enum State
        {
            Idle,
            BuildingPlaced,
            ArmySent,
            TownHallDestroyed
        }

        private float _reactionLeft;

        public KingMood(float reactionSeconds = 2.5f)
        {
            SetReactionSeconds(reactionSeconds);
            Current = State.Idle;
        }

        // Сколько секунд держится реакция, прежде чем король вернётся в покой.
        // Правится на ходу; уже идущую реакцию не укорачивает — только следующие.
        public float ReactionSeconds { get; private set; }

        public State Current { get; private set; }

        // Покой — значит ничего не показывать сверх позы ожидания.
        public bool IsReacting => Current != State.Idle;

        // Сколько ещё держится реакция.
        public float ReactionLeft => _reactionLeft;

        // Длительность следующих реакций. Уже идущую реакцию не укорачивает, чтобы кадр не мигнул.
        public void SetReactionSeconds(float reactionSeconds)
        {
            if (!(reactionSeconds > 0f) || float.IsInfinity(reactionSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(reactionSeconds));
            }

            ReactionSeconds = reactionSeconds;
        }

        // Реакция на событие: переключает состояние и перезапускает отсчёт.
        // true — состояние сменилось, вьюхе нужно обновить картинку.
        public bool React(State reaction)
        {
            if (reaction == State.Idle)
            {
                throw new ArgumentException("Idle is not a reaction.", nameof(reaction));
            }

            _reactionLeft = ReactionSeconds;
            if (Current == reaction)
            {
                return false; // та же реакция — просто продлена
            }

            Current = reaction;
            return true;
        }

        // Шаг таймера. true — реакция только что закончилась и король вернулся в покой.
        public bool Tick(float deltaTime)
        {
            if (!IsReacting || !(deltaTime > 0f) || float.IsInfinity(deltaTime))
            {
                return false;
            }

            _reactionLeft -= deltaTime;
            if (_reactionLeft > 0f)
            {
                return false;
            }

            _reactionLeft = 0f;
            Current = State.Idle;
            return true;
        }

        public void Reset()
        {
            _reactionLeft = 0f;
            Current = State.Idle;
        }
    }
}
