using System;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>ScriptableObject data for one wall layer (inner or outer ring).</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Walls/Wall Config")]
    public sealed class WallConfig : ScriptableObject
    {
        // Unity's flags dropdown пишет «Everything» как -1; по смыслу это все стороны, а не ошибка.
        private const WallGateSides Everything = (WallGateSides)(-1);

        [SerializeField] private WallLayer _layer;
        [SerializeField] private int _maxHp = 100;
        [SerializeField] private GameObject _prefab;
        [SerializeField] private GameObject _cornerPrefab;
        [SerializeField] private GameObject _gatePrefab;
        [SerializeField] private int _gateMaxHp = 200;
        [SerializeField] private WallGateSides _gateSides = WallGateSides.All;

        public WallLayer Layer => _layer;

        public int MaxHp => _maxHp;

        public GameObject Prefab => _prefab;

        public GameObject CornerPrefab => _cornerPrefab;

        public GameObject GatePrefab => _gatePrefab;

        public int GateMaxHp => _gateMaxHp;

        public WallGateSides GateSides => _gateSides == Everything ? WallGateSides.All : _gateSides;

        // Инспектор может оставить «Everything» в сериализованном поле — сразу приводим его к All.
        private void OnValidate()
        {
            if (_gateSides == Everything)
            {
                _gateSides = WallGateSides.All;
            }
        }

        public bool TryValidate(out string error)
        {
            if (!Enum.IsDefined(typeof(WallLayer), _layer))
            {
                error = $"{nameof(_layer)} must be a defined {nameof(WallLayer)} value (got {(int)_layer}).";
                return false;
            }

            if (_maxHp <= 0)
            {
                error = $"{nameof(_maxHp)} must be positive (got {_maxHp}).";
                return false;
            }

            if (_gateMaxHp <= 0)
            {
                error = $"{nameof(_gateMaxHp)} must be positive (got {_gateMaxHp}).";
                return false;
            }

            WallGateSides gateSides = GateSides;
            if (((int)gateSides & ~(int)WallGateSides.All) != 0)
            {
                error = $"{nameof(_gateSides)} contains undefined flags (got {(int)gateSides}).";
                return false;
            }

            if (!TryValidatePrefab(_prefab, nameof(_prefab), out error) ||
                !TryValidatePrefab(_cornerPrefab, nameof(_cornerPrefab), out error) ||
                !TryValidatePrefab(_gatePrefab, nameof(_gatePrefab), out error))
            {
                return false;
            }

            error = null;
            return true;
        }

        private static bool TryValidatePrefab(GameObject prefab, string fieldName, out string error)
        {
            if (prefab == null)
            {
                error = $"{fieldName} must be assigned.";
                return false;
            }

            if (prefab.GetComponentInChildren<MeshFilter>() == null)
            {
                error = $"{fieldName} must contain a {nameof(MeshFilter)}.";
                return false;
            }

            if (prefab.GetComponentInChildren<MeshRenderer>() == null)
            {
                error = $"{fieldName} must contain a {nameof(MeshRenderer)}.";
                return false;
            }

            error = null;
            return true;
        }
    }
}
