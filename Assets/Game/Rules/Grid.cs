using System;
using System.Collections.Generic;

namespace DAO.Rules
{
    public struct Cell : IEquatable<Cell>
    {
        public int X;
        public int Z;

        public Cell(int x, int z) { X = x; Z = z; }

        /// <summary>Abstand in Feldern, diagonal zählt wie gerade.</summary>
        public int DistanceTo(Cell other) => Math.Max(Math.Abs(X - other.X), Math.Abs(Z - other.Z));

        /// <summary>Weg von b nach a als Versatz.</summary>
        public static Cell operator -(Cell a, Cell b) => new Cell(a.X - b.X, a.Z - b.Z);

        public bool Equals(Cell other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => X * 397 ^ Z;
        public override string ToString() => $"({X},{Z})";
    }

    public struct PathNode
    {
        public int Cost;       // in Metern
        public int Diagonals;  // entscheidet nur zwischen gleich langen Wegen
        public Cell Previous;
    }

    /// <summary>
    /// Raster mit 1 m Kantenlänge. Zeichen: '.' Boden, '#' Mauer, 'o' Kiste,
    /// '1' und '2' erhöhte Ebenen. Ein Schritt überwindet höchstens eine Ebene.
    /// </summary>
    public sealed class Grid
    {
        public readonly int Width;
        public readonly int Depth;
        readonly char[,] tiles;

        public Grid(params string[] rows)
        {
            Depth = rows.Length;
            Width = rows[0].Length;
            tiles = new char[Width, Depth];
            // Die erste Zeile liegt hinten (größtes Z).
            for (var z = 0; z < Depth; z++)
                for (var x = 0; x < Width; x++)
                    tiles[x, z] = rows[Depth - 1 - z][x];
        }

        public bool Contains(Cell c) => c.X >= 0 && c.Z >= 0 && c.X < Width && c.Z < Depth;
        public char Tile(Cell c) => tiles[c.X, c.Z];
        public bool Walkable(Cell c) => Contains(c) && tiles[c.X, c.Z] != '#' && tiles[c.X, c.Z] != 'o';
        public int Height(Cell c) => char.IsDigit(tiles[c.X, c.Z]) ? tiles[c.X, c.Z] - '0' : 0;

        bool CanStep(Cell from, Cell to)
        {
            if (!Walkable(to) || Math.Abs(Height(to) - Height(from)) > 1) return false;
            if (from.X == to.X || from.Z == to.Z) return true;
            // Keine Diagonale um eine Mauerecke herum.
            return Walkable(new Cell(from.X, to.Z)) && Walkable(new Cell(to.X, from.Z));
        }

        /// <summary>
        /// Nahkampf: niemand schlägt durch Mauern. Die Linie zwischen den beiden Feldmitten darf keine
        /// Mauer berühren, auch nicht an der Ecke, und keine Stufe, die beide um zwei Ebenen überragt.
        /// Über Kisten hinweg geht der Schlag.
        /// </summary>
        public bool CanStrike(Cell from, Cell to)
        {
            if (Math.Abs(Height(from) - Height(to)) > 1) return false;
            var highest = Math.Max(Height(from), Height(to)) + 1;
            foreach (var cell in Between(from, to))
                if (Tile(cell) == '#' || Height(cell) > highest) return false;
            return true;
        }

        /// <summary>
        /// Sicht für den Fernkampf: null, wenn eine Mauer (auch ihre Ecke) oder eine Stufe, die beide
        /// um zwei Ebenen überragt, die Linie versperrt. Sonst die Stufen Deckung: Steht direkt vor dem
        /// Ziel eine Kiste oder Kante, über die der Schütze nicht hinwegschaut, ist es halb verdeckt (1),
        /// liegt sie zwei Ebenen über dem Ziel, ist nur ein Viertel zu sehen (2).
        /// </summary>
        public int? Cover(Cell from, Cell to)
        {
            var highest = Math.Max(Height(from), Height(to)) + 1;
            var cover = 0;
            foreach (var cell in Between(from, to))
            {
                if (Tile(cell) == '#' || Height(cell) > highest) return null;
                var top = Height(cell) + (Tile(cell) == 'o' ? 1 : 0);
                if (cell.DistanceTo(to) == 1 && top > Height(to) && top >= Height(from))
                    cover = Math.Max(cover, top - Height(to) >= 2 ? 2 : 1);
            }
            return cover;
        }

        /// <summary>
        /// Steht das Feld einer Waffe im Weg, die von "from" aus geführt wird? Mauern immer, Kisten,
        /// wenn sie über den Boden des Kämpfers ragen, Stufen ab zwei Ebenen darüber.
        /// </summary>
        public bool Obstructs(Cell from, Cell cell)
        {
            if (!Contains(cell)) return false;
            if (Tile(cell) == '#') return true;
            if (Tile(cell) == 'o') return Height(cell) + 1 > Height(from);
            return Height(cell) - Height(from) >= 2;
        }

        /// <summary>Felder zwischen zwei Feldern. Geht die Linie genau durch eine Ecke, zählen beide Nachbarn.</summary>
        static IEnumerable<Cell> Between(Cell from, Cell to)
        {
            int dx = Math.Abs(to.X - from.X), dz = Math.Abs(to.Z - from.Z);
            int stepX = Math.Sign(to.X - from.X), stepZ = Math.Sign(to.Z - from.Z);
            var cell = from;
            for (int ix = 0, iz = 0; ix < dx || iz < dz;)
            {
                // Welche Feldgrenze die Linie zuerst erreicht, ohne Brüche verglichen.
                var side = (1 + 2 * ix) * dz - (1 + 2 * iz) * dx;
                if (side == 0)
                {
                    yield return new Cell(cell.X + stepX, cell.Z);
                    yield return new Cell(cell.X, cell.Z + stepZ);
                }
                if (side <= 0) { cell.X += stepX; ix++; }
                if (side >= 0) { cell.Z += stepZ; iz++; }
                if (!cell.Equals(to)) yield return cell;
            }
        }

        public IEnumerable<Cell> Neighbours(Cell c)
        {
            for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    var n = new Cell(c.X + dx, c.Z + dz);
                    if (Contains(n) && CanStep(c, n)) yield return n;
                }
        }

        /// <summary>
        /// Kürzeste Wege. Jeder Schritt zählt 1 m, auch diagonal und eine Ebene hinauf oder hinab.
        /// Unter gleich langen Wegen gewinnt der mit den wenigsten Diagonalen.
        /// </summary>
        public Dictionary<Cell, PathNode> Paths(Cell start, int maxCost, Func<Cell, bool> blocked)
        {
            var result = new Dictionary<Cell, PathNode> { { start, new PathNode { Cost = 0, Previous = start } } };
            var open = new List<Cell> { start };
            while (open.Count > 0)
            {
                var best = 0;
                for (var i = 1; i < open.Count; i++)
                    if (Shorter(result[open[i]], result[open[best]])) best = i;
                var current = open[best];
                open.RemoveAt(best);

                foreach (var next in Neighbours(current))
                {
                    if (blocked(next)) continue;
                    var diagonal = next.X != current.X && next.Z != current.Z;
                    var node = new PathNode
                    {
                        Cost = result[current].Cost + 1,
                        Diagonals = result[current].Diagonals + (diagonal ? 1 : 0),
                        Previous = current
                    };
                    if (node.Cost > maxCost) continue;
                    if (result.TryGetValue(next, out var known) && !Shorter(node, known)) continue;
                    result[next] = node;
                    if (!open.Contains(next)) open.Add(next);
                }
            }
            return result;
        }

        static bool Shorter(PathNode a, PathNode b) =>
            a.Cost < b.Cost || (a.Cost == b.Cost && a.Diagonals < b.Diagonals);

        public static List<Cell> Trace(Dictionary<Cell, PathNode> paths, Cell target)
        {
            var path = new List<Cell> { target };
            var current = target;
            while (!paths[current].Previous.Equals(current))
            {
                current = paths[current].Previous;
                path.Add(current);
            }
            path.Reverse();
            return path;
        }
    }
}
