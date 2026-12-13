using UnityEngine;

namespace Hackathon.Core
{
    // Канал запросов на смену состояния игры: UI просит Playing/Paused/Won/Lost, а применяет запрос
    // GameBootstrapper через GameStateController — переходы по-прежнему проверяются в одном месте.
    [CreateAssetMenu(menuName = "Hackathon/Events/Game State Request Event")]
    public sealed class GameStateRequestEvent : GameEvent<GameState>
    {
    }
}
