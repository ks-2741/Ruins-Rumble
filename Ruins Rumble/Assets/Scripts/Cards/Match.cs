using System.Collections.Generic;
using UnityEngine;

namespace RuinsRumble
{
    public enum MatchPhase { PlaceObstacles, InitialSummoning, Playing, GameOver }
    public enum RollOutcome { Rejected, Failed, Success }

    /// <summary>
    /// The rules and turn flow, following the Ruins Rumble rules doc. No GameObjects in here.
    /// Flow: PlaceObstacles -> InitialSummoning -> Playing (3 actions per turn).
    /// </summary>
    public class Match
    {
        /// <summary>What each player places during setup, in this order: a wall (2 squares) then a pillar (1 square).</summary>
        public static readonly ObstacleType[] ObstacleSet = { ObstacleType.Wall, ObstacleType.Pillar };

        public readonly Board Board;
        public readonly PlayerState Hero;
        public readonly PlayerState Evil;
        public readonly TurnActions Actions = new TurnActions();

        /// <summary>The doc says summons move "in any direction". Set false for orthogonal-only.</summary>
        public bool AllowDiagonal = true;

        public MatchPhase Phase { get; private set; }
        public Team Current { get; private set; }
        public int TurnNumber { get; private set; }
        public Card PendingSummon { get; private set; }

        // Views listen to these to move/destroy pieces and show messages.
        public event System.Action<Card, Vector2Int, Vector2Int> UnitMoved;
        public event System.Action<Card, Card, int> UnitAttacked;
        public event System.Action<Card, Vector2Int> UnitDied;
        /// <summary>spell card, the target that was clicked, everything the spell affected.</summary>
        public event System.Action<Card, Card, List<Card>> SpellCast;

        readonly Team firstPlayer;
        readonly System.Random rng;
        readonly Dictionary<Team, List<ObstacleType>> obstaclesToPlace = new Dictionary<Team, List<ObstacleType>>();
        readonly Dictionary<int, Card> unitCards = new Dictionary<int, Card>();

        static readonly Vector2Int[] Orthogonal =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
        };

        static readonly Vector2Int[] AllEight =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        public Match(Board board, PlayerState hero, PlayerState evil, Team firstPlayer, System.Random rng)
        {
            Board = board;
            Hero = hero;
            Evil = evil;
            this.firstPlayer = firstPlayer;
            this.rng = rng;

            Current = firstPlayer;
            Phase = MatchPhase.PlaceObstacles;
            obstaclesToPlace[Team.Hero] = new List<ObstacleType>(ObstacleSet);
            obstaclesToPlace[Team.EvilMage] = new List<ObstacleType>(ObstacleSet);
        }

        public static Team Other(Team t) => t == Team.Hero ? Team.EvilMage : Team.Hero;
        public PlayerState PlayerOf(Team t) => t == Team.Hero ? Hero : Evil;
        public PlayerState ActivePlayer => PlayerOf(Current);

        public int ObstaclesLeft(Team t) => obstaclesToPlace[t].Count;

        /// <summary>The piece this team has to place next, or null when they're done.</summary>
        public ObstacleType? NextObstacle(Team t)
            => obstaclesToPlace[t].Count > 0 ? obstaclesToPlace[t][0] : (ObstacleType?)null;

        public List<Card> UnitsOn(Vector2Int p)
        {
            var list = new List<Card>();
            foreach (int id in Board.UnitsAt(p))
                if (unitCards.TryGetValue(id, out var c)) list.Add(c);
            return list;
        }

        // ---------------- Setup: walls and pillars ----------------

        /// <summary>
        /// Places the current player's next piece (wall first, then pillar) with its anchor square at
        /// "anchor". Returns the placed obstacle, or null if it doesn't fit.
        /// </summary>
        public PlacedObstacle TryPlaceObstacle(Vector2Int anchor, bool rotated)
        {
            if (Phase != MatchPhase.PlaceObstacles) return null;

            var mine = obstaclesToPlace[Current];
            if (mine.Count == 0) return null;

            var placed = Board.TryPlaceObstacle(mine[0], anchor, rotated, 1);
            if (placed == null) return null;

            mine.RemoveAt(0);

            if (obstaclesToPlace[Team.Hero].Count == 0 && obstaclesToPlace[Team.EvilMage].Count == 0)
            {
                Current = firstPlayer;
                Phase = MatchPhase.InitialSummoning;
            }
            else
            {
                var next = Other(Current);
                if (obstaclesToPlace[next].Count > 0) Current = next;
            }
            return placed;
        }

        // ---------------- Summoning ----------------

        /// <summary>
        /// Step 1 of a summon: the player picked a card from hand and rolled the d6.
        /// Success -> the card becomes PendingSummon and you call PlacePendingSummon with a tile.
        /// Failure -> card goes to reserve, reserve is reshuffled (and costs an action once Playing).
        /// </summary>
        public RollOutcome RollForSummon(Card card, int roll)
        {
            if (PendingSummon != null) return RollOutcome.Rejected;
            if (Phase != MatchPhase.InitialSummoning && Phase != MatchPhase.Playing) return RollOutcome.Rejected;

            var player = ActivePlayer;
            if (card == null || !card.IsSummon || !player.Hand.Contains(card)) return RollOutcome.Rejected;
            if (Phase == MatchPhase.Playing && !Actions.CanUse(ActionType.Summon)) return RollOutcome.Rejected;

            if (card.Summon.RollSucceeds(roll))
            {
                PendingSummon = card;
                return RollOutcome.Success;
            }

            player.ReturnFailedSummon(card, rng);
            if (Phase == MatchPhase.Playing) Actions.TryUse(ActionType.FailedSummon);
            else AdvanceInitialTurn();
            return RollOutcome.Failed;
        }

        /// <summary>Step 2: put the summoned card on one of your first two rows.</summary>
        public bool PlacePendingSummon(Vector2Int tile)
        {
            if (PendingSummon == null) return false;
            if (!Board.CanSpawn(Current, tile)) return false;

            var card = PendingSummon;
            Board.TryPlaceUnit(card.Id, tile);
            unitCards[card.Id] = card;
            ActivePlayer.ActivateSummon(card);
            card.CurrentHp = card.ReviveHp > 0 ? Mathf.Min(card.ReviveHp, card.Summon.maxHp) : card.Summon.maxHp;
            card.ReviveHp = 0;
            card.SummonedOnTurn = TurnNumber;
            PendingSummon = null;

            if (Phase == MatchPhase.Playing) Actions.TryUse(ActionType.Summon);
            else AdvanceInitialTurn();
            return true;
        }

        /// <summary>A newly summoned character cannot be used until the next turn.</summary>
        public bool CanActThisTurn(Card summon) => summon.SummonedOnTurn < TurnNumber;

        // ---------------- Movement and combat ----------------

        bool CanCommand(Card unit, ActionType type)
        {
            return Phase == MatchPhase.Playing
                && PendingSummon == null
                && unit != null && unit.IsSummon
                && unit.Team == Current
                && ActivePlayer.ActiveSummons.Contains(unit)
                && CanActThisTurn(unit)
                && !unit.IsAsleep
                && Actions.CanUse(type, unit.Id);
        }

        /// <summary>
        /// Tiles this summon can move to right now (empty tiles within its M, plus enemy tiles to challenge).
        /// Summons cannot pass through other summons or obstacles. An enemy tile can only be the last step.
        /// </summary>
        public List<Vector2Int> GetMoveTargets(Card unit)
        {
            var result = new List<Vector2Int>();
            if (!CanCommand(unit, ActionType.Move)) return result;
            if (!Board.TryGetUnitPos(unit.Id, out var start)) return result;

            var dirs = AllowDiagonal ? AllEight : Orthogonal;
            var dist = new Dictionary<Vector2Int, int> { [start] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                int d = dist[cur];
                if (d >= unit.Summon.move) continue;

                foreach (var dir in dirs)
                {
                    var n = cur + dir;
                    if (!Board.InBounds(n) || Board.IsBlocked(n) || dist.ContainsKey(n)) continue;

                    var here = Board.UnitsAt(n);
                    if (here.Count == 0)
                    {
                        dist[n] = d + 1;
                        result.Add(n);
                        queue.Enqueue(n);
                    }
                    else if (here.Count == 1 && unitCards[here[0]].Team != unit.Team)
                    {
                        dist[n] = d + 1;
                        result.Add(n);          // challenge: stop here, can't walk through
                    }
                }
            }
            return result;
        }

        public bool TryMove(Card unit, Vector2Int to)
        {
            if (!GetMoveTargets(unit).Contains(to)) return false;
            Board.TryGetUnitPos(unit.Id, out var from);
            if (!Board.TryMoveUnit(unit.Id, to)) return false;

            Actions.TryUse(ActionType.Move, unit.Id);
            UnitMoved?.Invoke(unit, from, to);
            return true;
        }

        /// <summary>Enemies on the same square as this summon (you challenge by moving onto them).</summary>
        public List<Card> GetAttackTargets(Card unit)
        {
            var result = new List<Card>();
            if (!CanCommand(unit, ActionType.Attack)) return result;
            if (!Board.TryGetUnitPos(unit.Id, out var pos)) return result;

            foreach (int id in Board.UnitsAt(pos))
                if (unitCards.TryGetValue(id, out var c) && c.Team != unit.Team) result.Add(c);
            return result;
        }

        public bool TryAttack(Card attacker, Card target)
        {
            if (!GetAttackTargets(attacker).Contains(target)) return false;

            int damage = attacker.Summon.attack;
            var deaths = new List<KeyValuePair<Card, Vector2Int>>();
            ApplyDamage(target, damage, deaths);
            Actions.TryUse(ActionType.Attack, attacker.Id);

            UnitAttacked?.Invoke(attacker, target, damage);
            RaiseDeaths(deaths);
            return true;
        }

        // Shield soaks damage first, then HP. A summon at 0 HP is removed and its card goes to the death pile.
        void ApplyDamage(Card target, int damage, List<KeyValuePair<Card, Vector2Int>> deaths)
        {
            int absorbed = Mathf.Min(target.ShieldPoints, damage);
            target.ShieldPoints -= absorbed;
            if (target.ShieldPoints <= 0) target.ShieldTurnsLeft = 0;
            target.CurrentHp -= damage - absorbed;

            if (target.CurrentHp > 0) return;

            Board.TryGetUnitPos(target.Id, out var pos);
            Board.RemoveUnit(target.Id);
            PlayerOf(target.Team).KillSummon(target);
            unitCards.Remove(target.Id);
            deaths.Add(new KeyValuePair<Card, Vector2Int>(target, pos));
        }

        void RaiseDeaths(List<KeyValuePair<Card, Vector2Int>> deaths)
        {
            foreach (var d in deaths) UnitDied?.Invoke(d.Key, d.Value);
        }

        // ---------------- Spells ----------------

        bool CanCastSpell(Card spell)
        {
            return Phase == MatchPhase.Playing
                && PendingSummon == null
                && spell != null && !spell.IsSummon
                && ActivePlayer.Hand.Contains(spell)
                && Actions.CanUse(ActionType.Spell);
        }

        /// <summary>Summons on the board this spell can be cast on right now (empty if it can't be cast).</summary>
        public List<Card> GetSpellTargets(Card spell)
        {
            var result = new List<Card>();
            if (!CanCastSpell(spell)) return result;
            if (spell.Spell.effect == SpellEffect.Revive) return result;   // no board target, see TryCastRevive

            var pool = spell.Spell.target == SpellTarget.EnemySummon
                ? PlayerOf(Other(Current)).ActiveSummons
                : ActivePlayer.ActiveSummons;
            result.AddRange(pool);
            return result;
        }

        /// <summary>Costs 1 action. The spell card goes to the death pile once it has been used.</summary>
        public bool TryCastSpell(Card spell, Card target)
        {
            if (!GetSpellTargets(spell).Contains(target)) return false;

            var data = spell.Spell;
            var affected = new List<Card>();
            var deaths = new List<KeyValuePair<Card, Vector2Int>>();

            switch (data.effect)
            {
                case SpellEffect.Damage:
                    affected.Add(target);
                    if (data.radius > 0 && Board.TryGetUnitPos(target.Id, out var centre))
                    {
                        foreach (var other in PlayerOf(target.Team).ActiveSummons)
                        {
                            if (other == target || !Board.TryGetUnitPos(other.Id, out var op)) continue;
                            int dist = Mathf.Max(Mathf.Abs(op.x - centre.x), Mathf.Abs(op.y - centre.y));
                            if (dist <= data.radius) affected.Add(other);
                        }
                    }
                    foreach (var c in affected) ApplyDamage(c, data.amount, deaths);
                    break;

                case SpellEffect.Shield:
                    target.ShieldPoints += data.amount;
                    target.ShieldTurnsLeft = data.turns;
                    affected.Add(target);
                    break;

                case SpellEffect.Sleep:
                    target.SleepTurnsLeft = Mathf.Max(target.SleepTurnsLeft, data.turns);
                    affected.Add(target);
                    break;

                case SpellEffect.Heal:
                    target.CurrentHp = Mathf.Min(target.Summon.maxHp, target.CurrentHp + data.amount);
                    affected.Add(target);
                    break;
            }

            ActivePlayer.PlaySpell(spell);
            Actions.TryUse(ActionType.Spell);

            SpellCast?.Invoke(spell, target, affected);
            RaiseDeaths(deaths);
            return true;
        }

        /// <summary>
        /// Revive: a random summon from your death pile goes back into your reserve.
        /// Returns that card, or null if the spell can't be cast (nothing is used up).
        /// </summary>
        public Card TryCastRevive(Card spell)
        {
            if (!CanCastSpell(spell) || spell.Spell.effect != SpellEffect.Revive) return null;

            var player = ActivePlayer;
            var dead = player.Death.FindAll(c => c.IsSummon);
            if (dead.Count == 0) return null;

            var card = dead[rng.Next(dead.Count)];
            player.Death.Remove(card);

            // Clear anything left over from its last life.
            card.ShieldPoints = 0;
            card.ShieldTurnsLeft = 0;
            card.SleepTurnsLeft = 0;
            card.SummonedOnTurn = -1;
            card.ReviveHp = spell.Spell.amount;

            player.Reserve.Insert(rng.Next(player.Reserve.Count + 1), card);
            player.PlaySpell(spell);
            Actions.TryUse(ActionType.Spell);

            SpellCast?.Invoke(spell, card, new List<Card>());
            return card;
        }

        // ---------------- Turn flow ----------------

        void AdvanceInitialTurn()
        {
            // Initial phase ends when both players have no summons left in hand.
            if (!Hero.HasSummonInHand && !Evil.HasSummonInHand)
            {
                StartPlaying();
                return;
            }
            var next = Other(Current);
            if (PlayerOf(next).HasSummonInHand) Current = next;
        }

        void StartPlaying()
        {
            Phase = MatchPhase.Playing;
            Current = firstPlayer;
            TurnNumber = 1;
            BeginTurn();
        }

        void BeginTurn()
        {
            ActivePlayer.Replenish();
            Actions.StartTurn();

            // Timed shields tick down at the start of their owner's turn.
            foreach (var c in ActivePlayer.ActiveSummons)
                if (c.ShieldTurnsLeft > 0 && --c.ShieldTurnsLeft == 0) c.ShieldPoints = 0;
        }

        public void EndTurn()
        {
            if (Phase != MatchPhase.Playing || PendingSummon != null) return;

            // Sleep wears off at the end of the sleeper's own turn.
            foreach (var c in ActivePlayer.ActiveSummons)
                if (c.SleepTurnsLeft > 0) c.SleepTurnsLeft--;

            Current = Other(Current);
            TurnNumber++;
            BeginTurn();
        }
    }
}