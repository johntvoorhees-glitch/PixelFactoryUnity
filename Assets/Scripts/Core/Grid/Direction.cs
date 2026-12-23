namespace PixelFactory.Core.Grid
{
    /// <summary>
    /// Cardinal world directions in the 2D factory grid.
    /// North is +Y, East is +X, South is -Y, West is -X.
    /// </summary>
    public enum Direction
    {
        North = 0, // (0, +1)
        East = 1,  // (+1, 0)
        South = 2, // (0, -1)
        West = 3   // (-1, 0)
    }

    /// <summary>
    /// Machine-local side relative to a machine's facing direction.
    /// </summary>
    public enum RelativeSide
    {
        Front = 0,
        Right = 1,
        Back = 2,
        Left = 3
    }

    /// <summary>
    /// Pure C# rotation, delta, and coordinate conversion helpers for <see cref="Direction"/>.
    /// </summary>
    public static class DirectionExtensions
    {
        public static readonly Direction[] AllDirections = new Direction[]
        {
            Direction.North,
            Direction.East,
            Direction.South,
            Direction.West
        };

        /// <summary>
        /// Rotates 90 degrees clockwise (North -> East -> South -> West -> North).
        /// </summary>
        public static Direction RotateCW(this Direction d)
        {
            return (Direction)(((int)d + 1) & 3);
        }

        /// <summary>
        /// Rotates 90 degrees counter-clockwise (North -> West -> South -> East -> North).
        /// </summary>
        public static Direction RotateCCW(this Direction d)
        {
            return (Direction)(((int)d + 3) & 3);
        }

        /// <summary>
        /// Returns the opposite cardinal direction (180 degrees).
        /// </summary>
        public static Direction Opposite(this Direction d)
        {
            return (Direction)(((int)d + 2) & 3);
        }

        /// <summary>
        /// Converts a cardinal direction into a unit <see cref="GridPos"/> offset.
        /// </summary>
        public static GridPos ToDelta(this Direction d)
        {
            switch (d)
            {
                case Direction.North:
                    return new GridPos(0, 1);
                case Direction.East:
                    return new GridPos(1, 0);
                case Direction.South:
                    return new GridPos(0, -1);
                case Direction.West:
                    return new GridPos(-1, 0);
                default:
                    return GridPos.Zero;
            }
        }

        /// <summary>
        /// Returns the Z-axis rotation in degrees (counter-clockwise) for sprites authored facing North.
        /// North = 0, East = -90, South = 180, West = 90.
        /// </summary>
        public static float ToUnityZRotation(this Direction d)
        {
            switch (d)
            {
                case Direction.North:
                    return 0f;
                case Direction.East:
                    return -90f;
                case Direction.South:
                    return 180f;
                case Direction.West:
                    return 90f;
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// Converts a machine-relative side into a world cardinal <see cref="Direction"/>
        /// given the machine's current <paramref name="facing"/> direction.
        /// </summary>
        public static Direction RelativeToWorld(this Direction facing, RelativeSide side)
        {
            switch (side)
            {
                case RelativeSide.Front:
                    return facing;
                case RelativeSide.Right:
                    return facing.RotateCW();
                case RelativeSide.Back:
                    return facing.Opposite();
                case RelativeSide.Left:
                    return facing.RotateCCW();
                default:
                    return facing;
            }
        }

        /// <summary>
        /// Converts a world cardinal <paramref name="worldSide"/> into a machine-relative
        /// <see cref="RelativeSide"/> given the machine's current <paramref name="facing"/> direction.
        /// </summary>
        public static RelativeSide WorldToRelative(this Direction facing, Direction worldSide)
        {
            int delta = (((int)worldSide - (int)facing) + 4) & 3;
            return (RelativeSide)delta;
        }
    }
}
