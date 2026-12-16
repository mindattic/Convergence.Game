using System;

namespace Convergence.Core
{
    /// <summary>Board tile coordinate. X = column (0..Cols-1, left→right), Y = row (0..Rows-1, top→bottom).</summary>
    public readonly struct Coord : IEquatable<Coord>
    {
        public readonly int X;
        public readonly int Y;

        public Coord(int x, int y) { X = x; Y = y; }

        public static readonly Coord Up = new Coord(0, -1);
        public static readonly Coord Down = new Coord(0, 1);
        public static readonly Coord Left = new Coord(-1, 0);
        public static readonly Coord Right = new Coord(1, 0);
        public static readonly Coord[] Cardinals = { Up, Right, Down, Left };
        /// <summary>The four steps in right, left, down, up order, the order the scans that use it break ties in.</summary>
        public static readonly Coord[] Orthogonals = { Right, Left, Down, Up };

        public static Coord operator +(Coord a, Coord b) => new Coord(a.X + b.X, a.Y + b.Y);
        public static Coord operator -(Coord a, Coord b) => new Coord(a.X - b.X, a.Y - b.Y);
        public static Coord operator *(Coord a, int k) => new Coord(a.X * k, a.Y * k);
        public static bool operator ==(Coord a, Coord b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Coord a, Coord b) => !(a == b);

        public int Manhattan(Coord o) => Math.Abs(X - o.X) + Math.Abs(Y - o.Y);
        public int Chebyshev(Coord o) => Math.Max(Math.Abs(X - o.X), Math.Abs(Y - o.Y));
        public bool IsCardinalNeighbor(Coord o) => Manhattan(o) == 1;
        public bool IsDiagonalNeighbor(Coord o) => Chebyshev(o) == 1 && Manhattan(o) == 2;

        /// <summary>One step toward <paramref name="to"/> along the longer axis (x on a tie), as the runner steps a rule
        /// move; null when already there.</summary>
        public Coord? StepToward(Coord to)
        {
            if (this == to) return null;
            int dx = to.X - X, dy = to.Y - Y;
            return Math.Abs(dx) >= Math.Abs(dy) ? new Coord(Math.Sign(dx), 0) : new Coord(0, Math.Sign(dy));
        }

        /// <summary>GG-T3417: the two neighbour tiles that close on <paramref name="to"/>, longer axis first (x on a tie): a
        /// walker tries the first, then the second. A zero axis gives this tile itself, which callers skip.</summary>
        public (Coord First, Coord Second) StepsToward(Coord to)
        {
            int dx = to.X - X, dy = to.Y - Y;
            var xs = new Coord(X + Math.Sign(dx), Y);
            var ys = new Coord(X, Y + Math.Sign(dy));
            return Math.Abs(dx) >= Math.Abs(dy) ? (xs, ys) : (ys, xs);
        }

        public bool Equals(Coord o) => X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is Coord c && Equals(c);
        public override int GetHashCode() => (X * 397) ^ Y;
        public override string ToString() => $"({X},{Y})";
    }
}
