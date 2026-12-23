using System;

namespace PixelFactory.Core.Grid
{
    /// <summary>
    /// Immutable 2D integer grid coordinate.
    /// </summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public static readonly GridPos Zero = new GridPos(0, 0);
        public static readonly GridPos Up = new GridPos(0, 1);
        public static readonly GridPos Right = new GridPos(1, 0);
        public static readonly GridPos Down = new GridPos(0, -1);
        public static readonly GridPos Left = new GridPos(-1, 0);

        public int X { get; }
        public int Y { get; }

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>
        /// Computes the L1 (Manhattan) distance between this position and <paramref name="other"/>.
        /// </summary>
        public int ManhattanDistance(GridPos other)
        {
            return Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
        }

        /// <summary>
        /// Computes the L1 (Manhattan) distance between two positions.
        /// </summary>
        public static int ManhattanDistance(GridPos a, GridPos b)
        {
            return a.ManhattanDistance(b);
        }

        /// <summary>
        /// Returns the position offset in the given cardinal direction by <paramref name="distance"/> tiles.
        /// </summary>
        public GridPos Step(Direction direction, int distance = 1)
        {
            return this + (direction.ToDelta() * distance);
        }

        /// <summary>
        /// Returns the 4 orthogonal neighbors in North, East, South, West order.
        /// </summary>
        public GridPos[] Neighbors4()
        {
            return new GridPos[]
            {
                new GridPos(X, Y + 1),
                new GridPos(X + 1, Y),
                new GridPos(X, Y - 1),
                new GridPos(X - 1, Y)
            };
        }

        public bool Equals(GridPos other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is GridPos other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public override string ToString()
        {
            return "(" + X + ", " + Y + ")";
        }

        public static GridPos operator +(GridPos a, GridPos b)
        {
            return new GridPos(a.X + b.X, a.Y + b.Y);
        }

        public static GridPos operator -(GridPos a, GridPos b)
        {
            return new GridPos(a.X - b.X, a.Y - b.Y);
        }

        public static GridPos operator -(GridPos a)
        {
            return new GridPos(-a.X, -a.Y);
        }

        public static GridPos operator *(GridPos a, int scalar)
        {
            return new GridPos(a.X * scalar, a.Y * scalar);
        }

        public static GridPos operator *(int scalar, GridPos a)
        {
            return new GridPos(a.X * scalar, a.Y * scalar);
        }

        public static bool operator ==(GridPos a, GridPos b)
        {
            return a.X == b.X && a.Y == b.Y;
        }

        public static bool operator !=(GridPos a, GridPos b)
        {
            return a.X != b.X || a.Y != b.Y;
        }
    }
}
