using System.Collections.Generic;
using DAO.Rules;
using UnityEngine;
using Grid = DAO.Rules.Grid;

namespace DAO.Game
{
    sealed class TileView : MonoBehaviour
    {
        [System.NonSerialized] public Cell Cell;
        [System.NonSerialized] public Color Base;

        public void Tint(Color color) => GetComponent<Renderer>().sharedMaterial = Palette.Mat(color);
    }

    /// <summary>Baut das Schlachtfeld aus dem Raster: Boden, Ebenen, Mauern, Kisten.</summary>
    sealed class BoardView
    {
        const float LevelHeight = 0.5f;
        const float Depth = 0.3f;

        readonly Grid grid;
        readonly Transform parent;
        GameObject sight;
        readonly Dictionary<Cell, TileView> tiles = new Dictionary<Cell, TileView>();

        public BoardView(Grid grid, Transform parent)
        {
            this.grid = grid;
            this.parent = parent;
            var random = new System.Random(3);
            // Knapp unter den Feldern, damit die Fugen nicht als schwarze Gräben erscheinen.
            Palette.Shape(PrimitiveType.Cube, "Erdboden", parent,
                new Vector3(grid.Width / 2f, -0.08f, grid.Depth / 2f), new Vector3(80, 0.1f, 80), Palette.Ground);

            for (var x = 0; x < grid.Width; x++)
                for (var z = 0; z < grid.Depth; z++)
                {
                    var cell = new Cell(x, z);
                    var symbol = grid.Tile(cell);
                    if (symbol == '#')
                    {
                        // Der Rand bleibt niedrig, damit er keine Figuren verdeckt.
                        var border = x == 0 || z == 0 || x == grid.Width - 1 || z == grid.Depth - 1;
                        var height = border ? 0.3f + (float)random.NextDouble() * 0.35f : 1.2f;
                        Column("Mauer", parent, x, z, height, 0.98f, Palette.Wall);
                        continue;
                    }

                    var level = grid.Height(cell);
                    var color = (x + z) % 2 == 0 ? Palette.FloorA : Palette.FloorB;
                    color = Color.Lerp(color, Palette.Text, 0.1f * level);
                    var tile = Column("Feld", parent, x, z, level * LevelHeight, 0.96f, color).AddComponent<TileView>();
                    tile.Cell = cell;
                    tile.Base = color;
                    tiles[cell] = tile;

                    if (symbol == 'o')
                    {
                        var crate = Palette.Shape(PrimitiveType.Cube, "Kiste", parent,
                            new Vector3(x, 0.38f, z), Vector3.one * 0.76f, Palette.Wood, true);
                        crate.transform.localRotation = Quaternion.Euler(0, random.Next(-18, 19), 0);
                    }
                }
        }

        static GameObject Column(string name, Transform parent, int x, int z, float top, float size, Color color) =>
            Palette.Shape(PrimitiveType.Cube, name, parent,
                new Vector3(x, (top - Depth) / 2, z), new Vector3(size, top + Depth, size), color, true);

        /// <summary>Weltposition der Oberkante eines Feldes.</summary>
        public Vector3 Surface(Cell cell) => new Vector3(cell.X, grid.Height(cell) * LevelHeight, cell.Z);

        public void Clear()
        {
            foreach (var tile in tiles.Values) tile.Tint(tile.Base);
            if (sight != null) sight.SetActive(false);
        }

        /// <summary>Schussbahn zwischen zwei Figuren, bis zum nächsten Clear.</summary>
        public void ShowSight(Cell from, Cell to, Color color)
        {
            if (sight == null)
                sight = Palette.Shape(PrimitiveType.Cube, "Schussbahn", parent, Vector3.zero, Vector3.one, color);
            var start = Surface(from) + Vector3.up * 1.05f;
            var end = Surface(to) + Vector3.up * 1.05f;
            sight.transform.position = (start + end) / 2;
            sight.transform.rotation = Quaternion.LookRotation(end - start);
            sight.transform.localScale = new Vector3(0.025f, 0.025f, Vector3.Distance(start, end));
            sight.GetComponent<Renderer>().sharedMaterial = Palette.Mat(color);
            sight.SetActive(true);
        }

        public void Tint(Cell cell, Color color)
        {
            if (tiles.TryGetValue(cell, out var tile)) tile.Tint(color);
        }
    }
}
