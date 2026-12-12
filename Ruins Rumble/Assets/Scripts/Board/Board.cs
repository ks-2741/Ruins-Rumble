using System.Collections.Generic;
using UnityEngine;

namespace RuinsRumble
{
    public enum ObstacleType { Wall, Pillar }

    /// <summary>A wall (2 squares) or pillar (1 square) that has been placed on the board.</summary>
    public class PlacedObstacle
    {
        public int Id;
        public ObstacleType Type;
        public List<Vector2Int> Tiles;
    }

    /// <summary>
    /// Pure board state: blocked tiles (walls/pillars) and which units stand where.
    /// A tile can hold up to 2 units (an attacker sharing a square with the unit it challenged).
    /// Team rules (who may enter which tile) live in Match, not here.
    /// </summary>
    public class Board
    {
        public int Width { get; }
        public int Height { get; }

        /// <summary>
        /// Which end of the grid (y = 0) belongs to the Hero. Set this from GameManager.
        /// false = the Evil Mage starts on the low-y rows.
        /// </summary>
        public bool HeroAtLowY = false;

        readonly bool[,] blocked;
        readonly List<int>[,] units;
        readonly Dictionary<int, Vector2Int> unitPos = new Dictionary<int, Vector2Int>();
        readonly List<PlacedObstacle> obstacles = new List<PlacedObstacle>();
        int nextObstacleId = 1;
        static readonly List<int> NoUnits = new List<int>();

        public Board(int width, int height)
        {
            Width = width;
            Height = height;
            blocked = new bool[width, height];
            units = new List<int>[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    units[x, y] = new List<int>();
        }

        public bool InBounds(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < Width && p.y < Height;
        public bool IsBlocked(Vector2Int p) => InBounds(p) && blocked[p.x, p.y];
        public IReadOnlyList<int> UnitsAt(Vector2Int p) => InBounds(p) ? units[p.x, p.y] : NoUnits;
        public int UnitCount(Vector2Int p) => InBounds(p) ? units[p.x, p.y].Count : 0;
        public bool IsFree(Vector2Int p) => InBounds(p) && !blocked[p.x, p.y] && units[p.x, p.y].Count == 0;
        public bool TryGetUnitPos(int unitId, out Vector2Int pos) => unitPos.TryGetValue(unitId, out pos);
        public IReadOnlyList<PlacedObstacle> Obstacles => obstacles;

        // ---- Walls and pillars ----

        /// <summary>
        /// The squares a piece covers. A pillar covers the clicked square. A wall covers the clicked
        /// square plus the one to its +x side (or its +y side when rotated).
        /// </summary>
        public static List<Vector2Int> GetObstacleTiles(ObstacleType type, Vector2Int anchor, bool rotated)
        {
            var tiles = new List<Vector2Int> { anchor };
            if (type == ObstacleType.Wall)
                tiles.Add(anchor + (rotated ? Vector2Int.up : Vector2Int.right));
            return tiles;
        }

        /// <summary>
        /// Every square must be on the board and free, with a minimum gap between pieces.
        /// minGap = 1 means no other wall/pillar square on any of the 8 surrounding squares.
        /// </summary>
        public bool CanPlaceObstacle(ObstacleType type, Vector2Int anchor, bool rotated, int minGap = 1)
        {
            foreach (var t in GetObstacleTiles(type, anchor, rotated))
            {
                if (!InBounds(t) || blocked[t.x, t.y]) return false;
                for (int dx = -minGap; dx <= minGap; dx++)
                    for (int dy = -minGap; dy <= minGap; dy++)
                        if (IsBlocked(new Vector2Int(t.x + dx, t.y + dy))) return false;
            }
            return true;
        }

        /// <summary>Returns the placed obstacle, or null if it doesn't fit.</summary>
        public PlacedObstacle TryPlaceObstacle(ObstacleType type, Vector2Int anchor, bool rotated, int minGap = 1)
        {
            if (!CanPlaceObstacle(type, anchor, rotated, minGap)) return null;

            var placed = new PlacedObstacle
            {
                Id = nextObstacleId++,
                Type = type,
                Tiles = GetObstacleTiles(type, anchor, rotated)
            };
            foreach (var t in placed.Tiles) blocked[t.x, t.y] = true;
            obstacles.Add(placed);
            return placed;
        }

        // ---- Spawning ----

        /// <summary>Summons can only be placed on the two rows closest to your summoner.</summary>
        public bool IsSpawnRow(Team team, int y, int rows = 2)
        {
            bool lowSide = (team == Team.Hero) == HeroAtLowY;
            return lowSide ? y < rows : y >= Height - rows;
        }

        public bool CanSpawn(Team team, Vector2Int p) => IsFree(p) && IsSpawnRow(team, p.y);

        // ---- Units ----

        public bool TryPlaceUnit(int unitId, Vector2Int p)
        {
            if (!IsFree(p) || unitPos.ContainsKey(unitId)) return false;
            units[p.x, p.y].Add(unitId);
            unitPos[unitId] = p;
            return true;
        }

        public void RemoveUnit(int unitId)
        {
            if (!unitPos.TryGetValue(unitId, out var p)) return;
            units[p.x, p.y].Remove(unitId);
            unitPos.Remove(unitId);
        }

        /// <summary>Moves a unit to any non-blocked tile holding fewer than 2 units. Match decides if it's legal.</summary>
        public bool TryMoveUnit(int unitId, Vector2Int to)
        {
            if (!unitPos.TryGetValue(unitId, out var from)) return false;
            if (!InBounds(to) || blocked[to.x, to.y] || units[to.x, to.y].Count >= 2) return false;
            units[from.x, from.y].Remove(unitId);
            units[to.x, to.y].Add(unitId);
            unitPos[unitId] = to;
            return true;
        }
    }
}