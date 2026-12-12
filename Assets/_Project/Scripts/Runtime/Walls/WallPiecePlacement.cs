namespace Hackathon.Walls
{
    /// <summary>Resolved wall piece kind and Y-axis orientation for a perimeter cell.</summary>
    public readonly struct WallPiecePlacement
    {
        public WallPiecePlacement(bool isCorner, float yawDegrees)
        {
            IsCorner = isCorner;
            YawDegrees = yawDegrees;
        }

        public bool IsCorner { get; }

        public float YawDegrees { get; }
    }
}
