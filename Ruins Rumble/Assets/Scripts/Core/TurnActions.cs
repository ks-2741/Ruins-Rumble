using System.Collections.Generic;

namespace RuinsRumble
{
    /// <summary>
    /// Tracks the 3 actions per turn and the "one use per action type per summon" rule.
    /// Spells are unlimited per summon (1 spell = 1 action). Summon and failed-summon
    /// attempts cost an action but are not tied to a unit on the board.
    /// </summary>
    public class TurnActions
    {
        public const int MaxActions = 3;

        public int Used { get; private set; }
        public int Remaining => MaxActions - Used;

        readonly HashSet<(int unitId, ActionType type)> usedByUnit = new HashSet<(int, ActionType)>();

        public void StartTurn()
        {
            Used = 0;
            usedByUnit.Clear();
        }

        public bool CanUse(ActionType type, int unitId = -1)
        {
            if (Remaining <= 0) return false;
            if (type == ActionType.Move || type == ActionType.Attack)
                return !usedByUnit.Contains((unitId, type));
            return true;
        }

        public bool TryUse(ActionType type, int unitId = -1)
        {
            if (!CanUse(type, unitId)) return false;
            if (type == ActionType.Move || type == ActionType.Attack)
                usedByUnit.Add((unitId, type));
            Used++;
            return true;
        }
    }
}