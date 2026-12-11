using System.Collections.Generic;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Debug harness for the rules. Click tiles to place walls/pillars and summons.
    /// R = roll a d6 for the first summon in the active player's hand. E = end turn.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Scene")]
        public BoardView boardView;

        [Header("Card data (drag the card assets in)")]
        public SummonCardData[] summonCards;
        public SpellCardData[] spellCards;

        [Header("Optional prefabs for testing")]
        public GameObject obstaclePrefab;

        public Match match;

        readonly Dictionary<int, GameObject> pieces = new Dictionary<int, GameObject>();

        void Start()
        {
            var rng = new System.Random();

            var hero = new PlayerState(Team.Hero);
            var evil = new PlayerState(Team.EvilMage);
            hero.Deal(BuildDeck(Team.Hero), rng);
            evil.Deal(BuildDeck(Team.EvilMage), rng);

            // TODO: replace with a real dice roll for who goes first.
            Team first = rng.Next(2) == 0 ? Team.Hero : Team.EvilMage;

            match = new Match(boardView.Board, hero, evil, first, rng);
            boardView.TileClicked += OnTileClicked;

            Debug.Log($"Match start. {first} goes first. Place walls/pillars: click a tile (2 each, alternating).");
            LogState();
        }

        void OnDestroy()
        {
            if (boardView != null) boardView.TileClicked -= OnTileClicked;
        }

        List<Card> BuildDeck(Team team)
        {
            var list = new List<Card>();
            foreach (var s in summonCards) if (s != null && s.team == team) list.Add(new Card(s));
            foreach (var s in spellCards) if (s != null && s.team == team) list.Add(new Card(s));
            return list;
        }

        void Update()
        {
            if (match == null) return;

            if (Input.GetKeyDown(KeyCode.R)) DebugRoll();
            if (Input.GetKeyDown(KeyCode.E))
            {
                match.EndTurn();
                LogState();
            }
        }

        void DebugRoll()
        {
            if (match.Phase != MatchPhase.InitialSummoning && match.Phase != MatchPhase.Playing) return;

            var card = match.ActivePlayer.Hand.Find(c => c.IsSummon);
            if (card == null) { Debug.Log("No summon card in hand."); return; }

            int roll = Random.Range(1, 7);
            var outcome = match.RollForSummon(card, roll);
            Debug.Log($"{match.Current} rolled {roll} for {card.Name} (needs {card.Summon.diceMin}-{card.Summon.diceMax}): {outcome}");

            if (outcome == RollOutcome.Success) ShowSpawnTiles();
            LogState();
        }

        void OnTileClicked(Vector2Int p)
        {
            if (match.Phase == MatchPhase.PlaceObstacles)
            {
                if (match.TryPlaceObstacle(p))
                {
                    if (obstaclePrefab != null)
                        Instantiate(obstaclePrefab, boardView.GridToWorld(p), Quaternion.identity);
                    Debug.Log($"Obstacle placed at {p}. Phase: {match.Phase}, now {match.Current}'s turn.");
                }
                else Debug.Log($"Can't place an obstacle at {p} (needs a 1 tile gap from other walls/pillars).");
                return;
            }

            if (match.PendingSummon != null)
            {
                var card = match.PendingSummon;
                if (match.PlacePendingSummon(p))
                {
                    SpawnPiece(card, p);
                    boardView.ClearHighlights();
                    Debug.Log($"{card.Name} placed at {p}.");
                    LogState();
                }
                else Debug.Log($"Can't place at {p}: it must be a free tile in your first two rows.");
            }
        }

        void ShowSpawnTiles()
        {
            boardView.ClearHighlights();
            var tiles = new List<Vector2Int>();
            for (int x = 0; x < match.Board.Width; x++)
                for (int y = 0; y < match.Board.Height; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (match.Board.CanSpawn(match.Current, p)) tiles.Add(p);
                }
            boardView.Highlight(tiles, HighlightKind.Spawn);
        }

        void SpawnPiece(Card card, Vector2Int p)
        {
            if (card.Summon.piecePrefab == null) return;
            pieces[card.Id] = Instantiate(card.Summon.piecePrefab, boardView.GridToWorld(p), Quaternion.identity);
        }

        void LogState()
        {
            var p = match.ActivePlayer;
            Debug.Log($"[{match.Phase}] Turn {match.TurnNumber}, {match.Current} | " +
                      $"Hand: {Names(p.Hand)} | Active: {Names(p.ActiveSummons)} | " +
                      $"Reserve: {p.Reserve.Count} | Dead: {p.Death.Count} | Actions left: {match.Actions.Remaining}");
        }

        static string Names(List<Card> cards)
        {
            return cards.Count == 0 ? "-" : string.Join(", ", cards.ConvertAll(c => c.Name));
        }
    }
}