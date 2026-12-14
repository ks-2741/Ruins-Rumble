using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Connects the rules (Match) to the scene. Also the single place the UI talks to.
    /// Keys still work for testing: Q = rotate the wall while placing, R = roll for the selected summon card,
    /// C = cast the selected spell card, Esc = cancel casting, A = attack, E = end turn.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Scene")]
        public BoardView boardView;

        [Header("Card data (drag the card assets in)")]
        public SummonCardData[] summonCards;
        public SpellCardData[] spellCards;

        [Header("Rules options")]
        [Tooltip("Tick this if the Hero's summon rows are on the low-y side of the grid.")]
        public bool heroAtLowY = false;
        public bool allowDiagonal = true;

        [Header("Wall and pillar prefabs (project prefabs, not scene objects)")]
        public GameObject wallPrefab;     // covers 2 squares
        public GameObject pillarPrefab;   // covers 1 square
        public bool autoScaleObstacles = true;
        [Range(0.5f, 1f)] public float obstacleFill = 0.92f;

        [Header("Character pieces")]
        public bool autoScalePieces = true;
        [Tooltip("Longest side of a piece as a fraction of one square. 0.5 lets two pieces share a square.")]
        [Range(0.2f, 1f)] public float pieceFill = 0.5f;
        [Tooltip("Extra turn (degrees) if your models don't face +Z by default.")]
        public float pieceYawOffset = 0f;

        [Header("Placement preview")]
        [Tooltip("See-through material for the preview. Leave empty to use BoardView's Move material.")]
        public Material ghostMaterial;

        [Header("Effects")]
        public SpellVfx spellVfx;

        [Header("Ending (drag WinManager in)")]
        public WinSequence winSequence;

        public Match match;

        /// <summary>The card the active player picked in their hand (for rolling / casting / preview).</summary>
        public Card SelectedHandCard { get; private set; }

        /// <summary>True while the player is choosing a target for a spell.</summary>
        public bool IsTargeting => castingSpell != null;

        /// <summary>True while a piece is in the air or the game has ended. Actions are ignored.</summary>
        public bool IsBusy => gameOver || boardView.IsPieceMoving || (dice != null && dice.IsRolling);

        DiceRoller dice;
        bool gameOver;
        int heroDeaths;
        int evilDeaths;

        /// <summary>Latest message for the HUD (dice results, errors, hits).</summary>
        public string StatusMessage { get; private set; } = "";

        /// <summary>Raised after anything changes so the UI can redraw.</summary>
        public event System.Action StateChanged;

        readonly Dictionary<int, GameObject> pieces = new Dictionary<int, GameObject>();
        Card selected;               // selected piece on the board
        Card castingSpell;           // spell waiting for the player to click a target
        bool wallRotated;            // wall extends along grid y instead of grid x
        Vector2Int? hoverTile;
        readonly GhostPreview preview = new GhostPreview();
        readonly Dictionary<int, Bounds> castBounds = new Dictionary<int, Bounds>();
        float deathDelay;            // keeps a killed piece on the board until the spell hits it

        void Start()
        {
            dice = gameObject.AddComponent<DiceRoller>();
            var rng = new System.Random();

            boardView.Board.HeroAtLowY = heroAtLowY;

            var hero = new PlayerState(Team.Hero);
            var evil = new PlayerState(Team.EvilMage);
            hero.Deal(BuildDeck(Team.Hero), rng);
            evil.Deal(BuildDeck(Team.EvilMage), rng);

            // TODO: replace with a real dice roll for who goes first.
            Team first = rng.Next(2) == 0 ? Team.Hero : Team.EvilMage;

            match = new Match(boardView.Board, hero, evil, first, rng);
            match.AllowDiagonal = allowDiagonal;
            match.UnitMoved += OnUnitMoved;
            match.UnitAttacked += OnUnitAttacked;
            match.UnitDied += OnUnitDied;
            match.SpellCast += OnSpellCast;

            boardView.TileClicked += OnTileClicked;
            boardView.TileHovered += OnTileHovered;

            Say($"{first} goes first. Each player places a wall (2 squares, Q rotates it) then a pillar (1 square).");
            LogState();
            Refresh();
        }

        void OnDestroy()
        {
            if (boardView == null) return;
            boardView.TileClicked -= OnTileClicked;
            boardView.TileHovered -= OnTileHovered;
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

            if (Input.GetKeyDown(KeyCode.Q)) ToggleWallRotation();
            if (Input.GetKeyDown(KeyCode.R)) RollSelected();
            if (Input.GetKeyDown(KeyCode.C)) CastSelected();
            if (Input.GetKeyDown(KeyCode.Escape)) CancelTargeting();
            if (Input.GetKeyDown(KeyCode.A)) AttackWithSelected();
            if (Input.GetKeyDown(KeyCode.E)) EndTurnPressed();

            UpdatePreview();
        }

        void Say(string message)
        {
            StatusMessage = message;
            Debug.Log(message);
        }

        void Append(string message)
        {
            StatusMessage = string.IsNullOrEmpty(StatusMessage) ? message : StatusMessage + " " + message;
            Debug.Log(message);
        }

        void Refresh()
        {
            var hand = match.ActivePlayer.Hand;

            // Drop selections if those cards have left the active player's hand.
            if (SelectedHandCard != null && !hand.Contains(SelectedHandCard)) SelectedHandCard = null;
            if (castingSpell != null && !hand.Contains(castingSpell)) castingSpell = null;

            StateChanged?.Invoke();
        }

        // ---------------- Wall / pillar placement ----------------

        public void ToggleWallRotation()
        {
            if (match == null || match.Phase != MatchPhase.PlaceObstacles) return;
            wallRotated = !wallRotated;
            Say(wallRotated ? "Wall will run along the board's length (Q to turn it)." : "Wall will run across the board (Q to turn it).");
            PreviewObstacle();
            Refresh();
        }

        void OnTileHovered(Vector2Int? p)
        {
            hoverTile = p;
            PreviewObstacle();
        }

        // Shows the squares the next piece would cover: green if it fits, red if it doesn't.
        void PreviewObstacle()
        {
            if (match == null || match.Phase != MatchPhase.PlaceObstacles) return;

            boardView.ClearHighlights();
            var next = match.NextObstacle(match.Current);
            if (!hoverTile.HasValue || !next.HasValue) return;

            var tiles = Board.GetObstacleTiles(next.Value, hoverTile.Value, wallRotated);
            bool fits = match.Board.CanPlaceObstacle(next.Value, hoverTile.Value, wallRotated);
            boardView.Highlight(tiles, fits ? HighlightKind.Move : HighlightKind.Attack);
        }

        // Also used by the preview, so the ghost sits exactly where the real one will.
        GameObject CreateObstacle(ObstacleType type, List<Vector2Int> tiles, bool rotated)
        {
            var prefab = type == ObstacleType.Wall ? wallPrefab : pillarPrefab;
            if (prefab == null) return null;

            Vector3 center = boardView.GridToWorld(tiles);
            var go = Instantiate(prefab, center, boardView.origin.rotation);

            float length = autoScaleObstacles ? tiles.Count * boardView.tileSize * obstacleFill : 0f;
            PieceFitter.FitToFootprint(go, boardView.origin, center, length, tiles.Count > 1, rotated);
            return go;
        }

        // ---------------- Placement preview ----------------

        void UpdatePreview()
        {
            if (IsBusy || !hoverTile.HasValue) { preview.Hide(); return; }

            var p = hoverTile.Value;
            var good = ghostMaterial != null ? ghostMaterial : boardView.moveMaterial;
            var bad = boardView.attackMaterial;

            if (match.Phase == MatchPhase.PlaceObstacles)
            {
                var next = match.NextObstacle(match.Current);
                if (!next.HasValue) { preview.Hide(); return; }

                bool rotated = wallRotated;
                bool fits = match.Board.CanPlaceObstacle(next.Value, p, rotated);
                preview.Show((next.Value, p, rotated, fits),
                    () => CreateObstacle(next.Value, Board.GetObstacleTiles(next.Value, p, rotated), rotated),
                    fits ? good : bad);
            }
            else if (match.PendingSummon != null)
            {
                var card = match.PendingSummon;
                bool fits = match.Board.CanSpawn(match.Current, p);
                preview.Show(("summon", card.Id, p, fits), () => CreatePiece(card, p), fits ? good : bad);
            }
            else if (selected != null && pieces.TryGetValue(selected.Id, out var piece)
                     && match.GetMoveTargets(selected).Contains(p))
            {
                preview.Show(("move", selected.Id, p), () =>
                {
                    var copy = Instantiate(piece);
                    int others = match.UnitsOn(p).Count;
                    PieceFitter.SnapTo(copy, SlotPosition(p, others, others + 1));
                    return copy;
                }, good);
            }
            else preview.Hide();
        }

        // ---------------- Hand, summoning and spells (called by the UI) ----------------

        public void SelectHandCard(Card card)
        {
            if (match == null) return;

            // Picking a different card while choosing a spell target cancels the cast.
            if (castingSpell != null && card != castingSpell)
            {
                castingSpell = null;
                boardView.ClearHighlights();
            }

            SelectedHandCard = card;
            Refresh();
        }

        /// <summary>The big button: roll for a summon card, cast a spell card, or cancel a cast in progress.</summary>
        public void PrimaryHandAction()
        {
            if (match == null) return;
            if (IsTargeting) { CancelTargeting(); return; }

            var picked = SelectedHandCard;
            if (picked != null && !picked.IsSummon) CastSelected();
            else RollSelected();
        }

        public void RollSelected()
        {
            if (match == null || IsBusy) return;
            if (match.Phase != MatchPhase.InitialSummoning && match.Phase != MatchPhase.Playing) return;

            if (match.PendingSummon != null)
            {
                Say($"Place {match.PendingSummon.Name} first: click a highlighted tile.");
                Refresh();
                return;
            }

            var card = SelectedHandCard ?? match.ActivePlayer.Hand.Find(c => c.IsSummon);
            if (card == null || !card.IsSummon)
            {
                Say("Select a summon card in your hand first.");
                Refresh();
                return;
            }

            int roll = Random.Range(1, 7);

            var middle = new List<Vector2Int>();
            for (int x = match.Board.Width / 2 - 1; x <= match.Board.Width / 2; x++)
                for (int y = match.Board.Height / 2 - 1; y <= match.Board.Height / 2; y++)
                    middle.Add(new Vector2Int(x, y));

            Color colour = match.Current == Team.Hero ? new Color(0.15f, 0.3f, 0.8f) : new Color(0.7f, 0.08f, 0.08f);

            // The result is only applied once the die has landed.
            dice.Roll(roll, boardView.GridToWorld(middle), boardView.tileSize * 0.6f, colour,
                      () => FinishRoll(card, roll));

            Say($"Rolling for {card.Name}...");
            Refresh();
        }

        void FinishRoll(Card card, int roll)
        {
            var outcome = match.RollForSummon(card, roll);
            string need = $"{card.Summon.diceMin}-{card.Summon.diceMax}";

            if (outcome == RollOutcome.Rejected)
                Say("You can't summon right now (no actions left?).");
            else if (outcome == RollOutcome.Success)
            {
                Say($"Rolled {roll} for {card.Name} (needs {need}): SUCCESS. Click a highlighted tile to place it.");
                ShowSpawnTiles();
            }
            else
                Say($"Rolled {roll} for {card.Name} (needs {need}): FAILED. The card goes back to reserve.");

            LogState();
            Refresh();
        }

        public void CastSelected()
        {
            if (match == null || IsBusy) return;

            var card = SelectedHandCard;
            if (card == null || card.IsSummon)
            {
                Say("Select a spell card in your hand first.");
                Refresh();
                return;
            }
            if (match.Phase != MatchPhase.Playing)
            {
                Say("Spells can only be cast once the main game has started.");
                Refresh();
                return;
            }
            if (!match.Actions.CanUse(ActionType.Spell))
            {
                Say("No actions left this turn.");
                Refresh();
                return;
            }

            // Revive doesn't need a target, so it happens straight away.
            if (card.Spell.effect == SpellEffect.Revive)
            {
                Select(null);
                if (match.TryCastRevive(card) == null) Say("You have no defeated summons to revive.");
                LogState();
                Refresh();
                return;
            }

            var targets = match.GetSpellTargets(card);
            if (targets.Count == 0)
            {
                Say($"{card.Name} has no valid target right now.");
                Refresh();
                return;
            }

            castingSpell = card;
            Select(null);

            var tiles = new List<Vector2Int>();
            foreach (var t in targets)
                if (match.Board.TryGetUnitPos(t.Id, out var pos)) tiles.Add(pos);

            boardView.Highlight(tiles, card.Spell.target == SpellTarget.EnemySummon ? HighlightKind.Attack : HighlightKind.Move);
            Say($"Casting {card.Name}: click a highlighted summon. {card.Spell.Describe()} (Esc to cancel)");
            Refresh();
        }

        public void CancelTargeting()
        {
            if (castingSpell == null) return;
            castingSpell = null;
            boardView.ClearHighlights();
            Say("Cast cancelled.");
            Refresh();
        }

        public void EndTurnPressed()
        {
            if (match == null || IsBusy || match.Phase != MatchPhase.Playing) return;

            if (match.PendingSummon != null)
            {
                Say($"Place {match.PendingSummon.Name} first: click a highlighted tile.");
                Refresh();
                return;
            }

            castingSpell = null;
            match.EndTurn();
            Select(null);
            SelectedHandCard = null;
            Say($"{match.Current}'s turn. Hand refilled from reserve.");
            LogState();
            Refresh();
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

        // ---------------- Clicks on the board ----------------

        void OnTileClicked(Vector2Int p)
        {
            HandleTileClick(p);
            Refresh();
        }

        void HandleTileClick(Vector2Int p)
        {
            if (IsBusy) return;   // wait for the die or the moving piece

            if (match.Phase == MatchPhase.PlaceObstacles)
            {
                var placed = match.TryPlaceObstacle(p, wallRotated);
                if (placed != null)
                {
                    CreateObstacle(placed.Type, placed.Tiles, wallRotated);
                    Say(match.Phase == MatchPhase.PlaceObstacles
                        ? $"{placed.Type} placed. {match.Current} places next."
                        : $"{placed.Type} placed. Setup done: {match.Current} picks a card and rolls.");
                }
                else Say("That doesn't fit: keep it on the board and leave a 1 square gap from other walls/pillars.");

                boardView.ClearHighlights();
                PreviewObstacle();
                return;
            }

            if (match.PendingSummon != null)
            {
                var card = match.PendingSummon;
                if (match.PlacePendingSummon(p))
                {
                    SpawnPiece(card, p);
                    boardView.ClearHighlights();
                    Say($"{card.Name} placed.");
                    LogState();
                }
                else Say("Can't place there: pick a highlighted tile in your first two rows.");
                return;
            }

            if (match.Phase != MatchPhase.Playing) return;

            // Choosing a spell target.
            if (castingSpell != null)
            {
                var spell = castingSpell;
                var valid = match.GetSpellTargets(spell);
                var target = match.UnitsOn(p).Find(c => valid.Contains(c));
                if (target == null)
                {
                    Say($"Pick one of the highlighted summons to cast {spell.Name} on (Esc to cancel).");
                    return;
                }

                castingSpell = null;
                boardView.ClearHighlights();
                RememberPiecePositions();
                deathDelay = spellVfx != null ? spellVfx.ImpactDelay(spell.Spell) : 0f;
                if (!match.TryCastSpell(spell, target)) Say("That spell can't be cast there.");
                deathDelay = 0f;
                LogState();
                return;
            }

            // A piece is selected and the click is one of its legal targets: move (or challenge).
            // OnUnitMoved animates it and re-selects it once it has landed.
            if (selected != null && match.TryMove(selected, p)) return;

            // Otherwise try to select one of your own pieces on that tile.
            Select(match.UnitsOn(p).Find(c => c.Team == match.Current));
        }

        void Select(Card card)
        {
            selected = card;
            boardView.ClearHighlights();
            if (card == null) return;

            var moveTiles = new List<Vector2Int>();
            var challengeTiles = new List<Vector2Int>();
            foreach (var t in match.GetMoveTargets(card))
            {
                if (match.Board.UnitCount(t) > 0) challengeTiles.Add(t);
                else moveTiles.Add(t);
            }
            boardView.Highlight(moveTiles, HighlightKind.Move);
            boardView.Highlight(challengeTiles, HighlightKind.Attack);

            bool canAttack = match.GetAttackTargets(card).Count > 0;
            if (canAttack && match.Board.TryGetUnitPos(card.Id, out var pos))
                boardView.Highlight(new[] { pos }, HighlightKind.Attack);

            string note = card.IsAsleep ? $"It is asleep for {card.SleepTurnsLeft} more turn(s) and can't act. " : "";
            Say($"Selected {card.Name} (HP {card.CurrentHp}). {note}" +
                (canAttack ? "Press A to attack the enemy on this square. " : "") +
                $"{moveTiles.Count} move tiles, {challengeTiles.Count} challenge tiles.");
        }

        public void AttackWithSelected()
        {
            if (match == null || IsBusy) return;
            if (selected == null) { Say("Select one of your pieces on the board first."); Refresh(); return; }

            var targets = match.GetAttackTargets(selected);
            if (targets.Count == 0)
            {
                Say("No enemy on this square (or no attack action left).");
                Refresh();
                return;
            }

            match.TryAttack(selected, targets[0]);
            Select(selected);
            LogState();
            Refresh();
        }

        // ---------------- Reacting to the rules ----------------

        // Taken just before a cast, so effects still know where a piece was if the spell destroys it.
        void RememberPiecePositions()
        {
            castBounds.Clear();
            foreach (var pair in pieces)
            {
                var renderers = pair.Value.GetComponentsInChildren<Renderer>();
                var bounds = new Bounds(pair.Value.transform.position, Vector3.zero);
                if (renderers.Length > 0)
                {
                    bounds = renderers[0].bounds;
                    foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                }
                castBounds[pair.Key] = bounds;
            }
        }

        void OnUnitMoved(Card unit, Vector2Int from, Vector2Int to)
        {
            if (!pieces.TryGetValue(unit.Id, out var go)) return;

            // Make room on the destination square, but leave the mover where it is for now.
            LayoutTile(to, unit.Id);

            // Let PieceFitter work out where the piece should end up, then put it back and fly it there.
            Vector3 start = go.transform.position;
            var here = match.UnitsOn(to);
            PieceFitter.SnapTo(go, SlotPosition(to, here.IndexOf(unit), here.Count));
            Vector3 end = go.transform.position;
            go.transform.position = start;

            boardView.MovePiece(go.transform, end, () =>
            {
                LayoutTile(from);
                Select(unit);
                Refresh();
            });
        }

        void OnUnitAttacked(Card attacker, Card target, int damage)
        {
            string shield = target.ShieldPoints > 0 ? $" (shield {target.ShieldPoints} left)" : "";
            Say($"{attacker.Name} hit {target.Name} for {damage}. {target.Name} HP: {Mathf.Max(0, target.CurrentHp)}{shield}.");
        }

        void OnSpellCast(Card spell, Card target, List<Card> affected)
        {
            var d = spell.Spell;

            if (spellVfx != null)
            {
                spellVfx.PlaySound(d);
                foreach (var c in affected)
                    if (castBounds.TryGetValue(c.Id, out var b)) spellVfx.Play(d, b, boardView.tileSize);
            }
            string names = string.Join(", ", affected.ConvertAll(c => $"{c.Name} (HP {Mathf.Max(0, c.CurrentHp)})"));

            switch (d.effect)
            {
                case SpellEffect.Damage:
                    Say($"{spell.Name}: {d.amount} damage to {names}.");
                    break;
                case SpellEffect.Shield:
                    Say($"{spell.Name}: {target.Name} gets a {d.amount} point shield.");
                    break;
                case SpellEffect.Sleep:
                    Say($"{spell.Name}: {target.Name} is asleep for {d.turns} of its turn(s).");
                    break;
                case SpellEffect.Heal:
                    Say($"{spell.Name}: {target.Name} healed {d.amount} (HP {target.CurrentHp}).");
                    break;
                case SpellEffect.Revive:
                    // It's alive again, so it no longer counts towards losing.
                    if (target.Team == Team.Hero) heroDeaths--;
                    else evilDeaths--;
                    Say($"{spell.Name}: {target.Name} returns to your reserve.");
                    break;
            }
        }

        void OnUnitDied(Card unit, Vector2Int pos)
        {
            if (pieces.TryGetValue(unit.Id, out var go))
            {
                Destroy(go, deathDelay);
                pieces.Remove(unit.Id);
            }
            LayoutTile(pos);
            Append($"{unit.Name} was defeated.");
            CheckForWinner(unit.Team);
        }

        // A side loses once every one of its summons has been defeated.
        void CheckForWinner(Team team)
        {
            int dead = team == Team.Hero ? ++heroDeaths : ++evilDeaths;

            int total = 0;
            foreach (var s in summonCards) if (s != null && s.team == team) total++;
            if (gameOver || dead < total) return;

            gameOver = true;
            StartCoroutine(PlayEnding(team, deathDelay));
        }

        System.Collections.IEnumerator PlayEnding(Team loser, float delay)
        {
            // Let the final hit or spell effect be seen first.
            yield return new WaitForSeconds(delay + 1f);

            boardView.ClearHighlights();
            preview.Hide();

            if (winSequence == null) Debug.LogError("Drag WinManager into the Win Sequence slot on GameManager.");
            else if (loser == Team.Hero) winSequence.EvilWins();
            else winSequence.HeroWins();
        }

        void SpawnPiece(Card card, Vector2Int p)
        {
            var go = CreatePiece(card, p);
            if (go == null) return;

            pieces[card.Id] = go;
            LayoutTile(p);
            HealthBar.Create(go.transform, card, boardView.tileSize);
        }

        GameObject CreatePiece(Card card, Vector2Int p)
        {
            if (card.Summon.piecePrefab == null) return null;

            // The team on the low-y side faces +y, the other team faces -y.
            bool facesPlusY = (card.Team == Team.Hero) == heroAtLowY;
            var rotation = boardView.origin.rotation * Quaternion.Euler(0f, (facesPlusY ? 0f : 180f) + pieceYawOffset, 0f);

            Vector3 centre = boardView.GridToWorld(p);
            var go = Instantiate(card.Summon.piecePrefab, centre, rotation);

            float longest = autoScalePieces ? boardView.tileSize * pieceFill : 0f;
            PieceFitter.FitToFootprint(go, boardView.origin, centre, longest, false, false);
            return go;
        }

        // Centres a lone piece on its square, or sets two pieces sharing a square side by side.
        void LayoutTile(Vector2Int p, int skipId = -1)
        {
            var here = match.UnitsOn(p);
            for (int i = 0; i < here.Count; i++)
            {
                if (here[i].Id == skipId || !pieces.TryGetValue(here[i].Id, out var go)) continue;
                PieceFitter.SnapTo(go, SlotPosition(p, i, here.Count));
            }
        }

        Vector3 SlotPosition(Vector2Int p, int index, int count)
        {
            float side = count == 1 ? 0f : (index == 0 ? -0.25f : 0.25f);
            return boardView.GridToWorld(p) + boardView.origin.forward * (side * boardView.tileSize);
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