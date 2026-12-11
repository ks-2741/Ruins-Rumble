using System.Collections.Generic;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Pure board state: which tiles are blocked (walls/pillars) and which unit stands where.
    /// No GameObjects in here. Hero side is y = 0, Evil Mage side is y = Height - 1.
    /// </summary>
    public class Board
    {
        public const int NoUnit = -1;

        public int Width { get; }
        public int Height { get; }

        readonly bool[,] blocked;
        readonly int[,] occupant;
        readonly Dictionary<int, Vector2Int> unitPos = new Dictionary<int, Vector2Int>();

        public Board(int width, int height)
        {
            Width = width;
            Height = height;
            blocked = new bool[width, height];
            occupant = new int[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    occupant[x, y] = NoUnit;
        }

        public bool InBounds(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < Width && p.y < Height;
        public bool IsBlocked(Vector2Int p) => InBounds(p) && blocked[p.x, p.y];
        public int OccupantAt(Vector2Int p) => InBounds(p) ? occupant[p.x, p.y] : NoUnit;
        public bool IsFree(Vector2Int p) => InBounds(p) && !blocked[p.x, p.y] && occupant[p.x, p.y] == NoUnit;
        public bool TryGetUnitPos(int unitId, out Vector2Int pos) => unitPos.TryGetValue(unitId, out pos);

        // ---- Walls and pillars ----

        /// <summary>
        /// Rules: wall/pillar pieces can go anywhere, with a minimum gap between pieces.
        /// minGap = 1 means no other wall/pillar on any of the 8 surrounding tiles.
        /// (Change minGap if you read the "1 block radius" rule differently.)
        /// </summary>
        public bool CanPlaceObstacle(Vector2Int p, int minGap = 1)
        {
            if (!InBounds(p) || blocked[p.x, p.y]) return false;
            for (int dx = -minGap; dx <= minGap; dx++)
                for (int dy = -minGap; dy <= minGap; dy++)
                    if (IsBlocked(new Vector2Int(p.x + dx, p.y + dy))) return false;
            return true;
        }

        public bool TryPlaceObstacle(Vector2Int p, int minGap = 1)
        {
            if (!CanPlaceObstacle(p, minGap)) return false;
            blocked[p.x, p.y] = true;
            return true;
        }

        // ---- Spawning ----

        /// <summary>Summons can only be placed on the two rows closest to your summoner.</summary>
        public bool IsSpawnRow(Team team, int y, int rows = 2)
            => team == Team.Hero ? y < rows : y >= Height - rows;

        public bool CanSpawn(Team team, Vector2Int p) => IsFree(p) && IsSpawnRow(team, p.y);

        // ---- Units ----

        public bool TryPlaceUnit(int unitId, Vector2Int p)
        {
            if (!IsFree(p) || unitPos.ContainsKey(unitId)) return false;
            occupant[p.x, p.y] = unitId;
            unitPos[unitId] = p;
            return true;
        }

        public void RemoveUnit(int unitId)
        {
            if (!unitPos.TryGetValue(unitId, out var p)) return;
            occupant[p.x, p.y] = NoUnit;
            unitPos.Remove(unitId);
        }

        public bool TryMoveUnit(int unitId, Vector2Int to)
        {
            if (!unitPos.TryGetValue(unitId, out var from) || !IsFree(to)) return false;
            occupant[from.x, from.y] = NoUnit;
            occupant[to.x, to.y] = unitId;
            unitPos[unitId] = to;
            return true;
        }
    }
}