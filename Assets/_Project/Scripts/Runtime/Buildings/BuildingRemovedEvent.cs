using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Buildings
{
    [CreateAssetMenu(menuName = "Hackathon/Events/Building Removed Event")]
    public sealed class BuildingRemovedEvent : GameEvent<BuildingRemovedInfo>
    {
    }
}
