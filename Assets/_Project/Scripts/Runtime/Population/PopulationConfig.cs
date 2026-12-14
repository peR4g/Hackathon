using UnityEngine;

namespace Hackathon.Population
{
    /// <summary>Resident data: how much food one resident consumes per economy cycle.</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Population Config")]
    public sealed class PopulationConfig : ScriptableObject
    {
        [SerializeField] private int _foodPerResidentPerCycle = 1;
        [SerializeField] private bool _countSceneArmies = true;

        public int FoodPerResidentPerCycle => _foodPerResidentPerCycle;

        public bool CountSceneArmies => _countSceneArmies;

        public bool TryValidate(out string error)
        {
            if (_foodPerResidentPerCycle <= 0)
            {
                error = $"{nameof(_foodPerResidentPerCycle)} must be positive (got {_foodPerResidentPerCycle}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
