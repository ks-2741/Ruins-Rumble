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
        public const int ObstaclesPerPlayer = 2;

        public readonly Board Board;
        public readonly PlayerState Hero;
        public readonly PlayerState Evil;
        public readonly TurnActions Actions = new TurnActions();

        public MatchPhase Phase { get; private set; }
        public Team Current { get; private set; }
        public int TurnNumber { get; private set; }
        public Card PendingSummon { get; private set; }

        readonly Team firstPlayer;
        readonly System.Random rng;
        readonly Dictionary<Team, int> obstaclesLeft = new Dictionary<Team, int>();

        public Match(Board board, PlayerState hero, PlayerState evil, Team firstPlayer, System.Random rng)
        {
            Board = board;
            Hero = hero;
            Evil = evil;
            this.firstPlayer = firstPlayer;
            this.rng = rng;

            Current = firstPlayer;
            Phase = MatchPhase.PlaceObstacles;
            obstaclesLeft[Team.Hero] = ObstaclesPerPlayer;
            obstaclesLeft[Team.EvilMage] = ObstaclesPerPlayer;
        }

        public static Team Other(Team t) => t == Team.Hero ? Team.EvilMage : Team.Hero;
        public PlayerState PlayerOf(Team t) => t == Team.Hero ? Hero : Evil;
        public PlayerState ActivePlayer => PlayerOf(Current);
        public int ObstaclesLeft(Team t) => obstaclesLeft[t];

        // ---------------- Setup: walls and pillars ----------------

        public bool TryPlaceObstacle(Vector2Int p)
        {
            if (Phase != MatchPhase.PlaceObstacles) return false;
            if (obstaclesLeft[Current] <= 0) return false;
            if (!Board.TryPlaceObstacle(p, 1)) return false;

            obstaclesLeft[Current]--;

            if (obstaclesLeft[Team.Hero] == 0 && obstaclesLeft[Team.EvilMage] == 0)
            {
                Current = firstPlayer;
                Phase = MatchPhase.InitialSummoning;
            }
            else
            {
                var next = Other(Current);
                if (obstaclesLeft[next] > 0) Current = next;
            }
            return true;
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
            ActivePlayer.ActivateSummon(card);
            card.CurrentHp = card.Summon.maxHp;
            card.SummonedOnTurn = TurnNumber;
            PendingSummon = null;

            if (Phase == MatchPhase.Playing) Actions.TryUse(ActionType.Summon);
            else AdvanceInitialTurn();
            return true;
        }

        /// <summary>A newly summoned character cannot be used until the next turn.</summary>
        public bool CanActThisTurn(Card summon) => summon.SummonedOnTurn < TurnNumber;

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
        }

        public void EndTurn()
        {
            if (Phase != MatchPhase.Playing || PendingSummon != null) return;
            Current = Other(Current);
            TurnNumber++;
            BeginTurn();
        }
    }
}