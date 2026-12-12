using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RuinsRumble
{
    /// <summary>
    /// A simple screen-space HUD built from code (no prefabs needed):
    /// turn banner + status line, the active player's hand along the bottom, a large preview of the
    /// selected / being-placed card, a list of summons on the board with their status, and
    /// Roll / Cast / End Turn buttons.
    /// Put this on an empty GameObject called "HandUI" and assign the GameManager.
    /// </summary>
    public class HandUI : MonoBehaviour
    {
        public GameManager gameManager;

        static readonly Color HeroColor = new Color(0.45f, 0.65f, 1f);
        static readonly Color EvilColor = new Color(1f, 0.4f, 0.4f);
        static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.55f);

        Font font;
        Text banner, status, counts, previewInfo, boardInfo, rollLabel, endTurnLabel;
        Image previewImage;
        GameObject previewPanel;
        RectTransform handRoot;
        Button rollButton, endTurnButton;

        void Awake()
        {
            // Unity 2022.2+ built-in font. On older versions use "Arial.ttf" instead.
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas();
        }

        void Start()
        {
            // Buttons need an EventSystem. Uses the old Input Manager, same as BoardView.
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            if (gameManager != null) gameManager.StateChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (gameManager != null) gameManager.StateChanged -= Refresh;
        }

        // ---------------- Building the canvas ----------------

        void BuildCanvas()
        {
            var canvasGO = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);

            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            Transform root = canvasGO.transform;

            // Top: whose turn + status message (doesn't block clicks on the board)
            var top = MakePanel("Top Panel", root, false);
            Place(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 110));

            banner = MakeText("Banner", top, 38, TextAnchor.MiddleCenter, Color.white);
            Place(banner.rectTransform, new Vector2(0, 0.5f), Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            status = MakeText("Status", top, 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.9f));
            Place(status.rectTransform, Vector2.zero, new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Left: summons on the board and their status (shield / asleep)
            var board = MakePanel("Board Info Panel", root, false);
            Place(board, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -125), new Vector2(520, 330));
            boardInfo = MakeText("Board Info", board, 22, TextAnchor.UpperLeft, Color.white);
            Place(boardInfo.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24, -20));

            // Bottom: hand, counts, buttons
            var bottom = MakePanel("Bottom Panel", root, true);
            Place(bottom, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 330));

            handRoot = MakeRect("Hand", bottom);
            Place(handRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1300, 290));
            var layout = handRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            counts = MakeText("Counts", bottom, 24, TextAnchor.MiddleLeft, Color.white);
            Place(counts.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -12), new Vector2(800, 40));

            rollButton = MakeButton("Roll Button", bottom, "Roll Dice", out rollLabel);
            Place((RectTransform)rollButton.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 110), new Vector2(340, 70));
            rollButton.onClick.AddListener(() => gameManager.PrimaryHandAction());

            endTurnButton = MakeButton("End Turn Button", bottom, "End Turn", out endTurnLabel);
            Place((RectTransform)endTurnButton.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 25), new Vector2(340, 70));
            endTurnButton.onClick.AddListener(() => gameManager.EndTurnPressed());

            // Right side: large preview of the card being picked / placed
            var preview = MakePanel("Preview Panel", root, true);
            previewPanel = preview.gameObject;
            Place(preview, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, 110), new Vector2(400, 640));

            var imgRt = MakeRect("Preview Image", preview);
            previewImage = imgRt.gameObject.AddComponent<Image>();
            previewImage.preserveAspect = true;
            previewImage.raycastTarget = false;
            Place(imgRt, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -15), new Vector2(360, 480));

            previewInfo = MakeText("Preview Info", preview, 24, TextAnchor.UpperCenter, Color.white);
            Place(previewInfo.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(-24, 130));
        }

        // ---------------- Redrawing ----------------

        void Refresh()
        {
            if (gameManager == null || gameManager.match == null) return;

            var m = gameManager.match;
            var player = m.ActivePlayer;
            Card pending = m.PendingSummon;
            Card picked = gameManager.SelectedHandCard;
            Card shown = pending ?? picked;

            // Banner and status
            banner.text = $"{(m.Current == Team.Hero ? "HERO (blue)" : "EVIL MAGE (red)")}  -  {PhaseText(m)}";
            banner.color = m.Current == Team.Hero ? HeroColor : EvilColor;
            status.text = gameManager.StatusMessage;

            counts.text = $"Hand slots: {player.SlotsUsed}/{PlayerState.HandLimit}     " +
                          $"Reserve: {player.Reserve.Count}     Death pile: {player.Death.Count}     " +
                          $"Active summons: {player.ActiveSummons.Count}";

            boardInfo.text = "Your summons\n" + SummonLines(player) +
                             "\n\nEnemy summons\n" + SummonLines(m.PlayerOf(Match.Other(m.Current)));

            // Hand
            for (int i = handRoot.childCount - 1; i >= 0; i--)
            {
                var child = handRoot.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            foreach (var card in player.Hand) AddSlot(card, card == shown);

            // Preview
            if (shown == null)
            {
                previewPanel.SetActive(false);
            }
            else
            {
                previewPanel.SetActive(true);
                previewImage.sprite = ArtOf(shown);
                previewImage.enabled = previewImage.sprite != null;
                previewInfo.text = (pending != null ? "Placing:\n" : "") + CardDetails(shown);
            }

            // Main button: roll for a summon, cast a spell, or cancel a cast in progress
            bool summoning = m.Phase == MatchPhase.InitialSummoning || m.Phase == MatchPhase.Playing;
            bool canAct;
            string actLabel;

            if (gameManager.IsTargeting)
            {
                canAct = true;
                actLabel = "Cancel casting";
            }
            else if (picked != null && !picked.IsSummon)
            {
                canAct = m.Phase == MatchPhase.Playing && pending == null && m.GetSpellTargets(picked).Count > 0;
                actLabel = $"Cast {picked.Name}";
            }
            else
            {
                canAct = summoning
                      && pending == null
                      && picked != null && picked.IsSummon
                      && (m.Phase != MatchPhase.Playing || m.Actions.CanUse(ActionType.Summon));
                actLabel = picked != null && picked.IsSummon
                    ? $"Roll for {picked.Name} (need {picked.Summon.diceMin}-{picked.Summon.diceMax})"
                    : "Roll Dice";
            }

            rollButton.interactable = canAct;
            rollLabel.color = canAct ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            rollLabel.text = actLabel;

            bool canEnd = m.Phase == MatchPhase.Playing && pending == null;
            endTurnButton.interactable = canEnd;
            endTurnLabel.color = canEnd ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        }

        static string PhaseText(Match m)
        {
            switch (m.Phase)
            {
                case MatchPhase.PlaceObstacles:
                    {
                        var next = m.NextObstacle(m.Current);
                        return next == ObstacleType.Wall
                            ? "Place your wall (2 squares, Q to rotate)"
                            : "Place your pillar (1 square)";
                    }
                case MatchPhase.InitialSummoning:
                    return m.PendingSummon != null ? "Initial summoning: place your summon" : "Initial summoning: pick a card and roll";
                case MatchPhase.Playing:
                    return $"Turn {m.TurnNumber}  -  Actions left: {m.Actions.Remaining}/{TurnActions.MaxActions}";
                default:
                    return "Game over";
            }
        }

        static string SummonLines(PlayerState p)
        {
            if (p.ActiveSummons.Count == 0) return "-";

            var lines = p.ActiveSummons.ConvertAll(c =>
            {
                string s = $"{c.Name}  {Mathf.Max(0, c.CurrentHp)}/{c.Summon.maxHp} HP";
                if (c.ShieldPoints > 0) s += $"  shield {c.ShieldPoints}";
                if (c.IsAsleep) s += $"  asleep {c.SleepTurnsLeft}";
                return s;
            });
            return string.Join("\n", lines);
        }

        static Sprite ArtOf(Card card) => card.IsSummon ? card.Summon.cardArt : card.Spell.cardArt;

        static string CardDetails(Card card)
        {
            if (card.IsSummon)
            {
                var s = card.Summon;
                return $"{s.displayName}  (LVL {s.tier})\nHP {s.maxHp}   Move {s.move}   Attack {s.attack}\nDice needed: {s.diceMin}-{s.diceMax}";
            }
            return $"{card.Spell.displayName}\n{card.Spell.Describe()}";
        }

        void AddSlot(Card card, bool highlighted)
        {
            var rt = MakeRect("Card " + card.Name, handRoot);
            rt.sizeDelta = new Vector2(200, 268);

            var img = rt.gameObject.AddComponent<Image>();
            Sprite art = ArtOf(card);
            img.sprite = art;
            img.preserveAspect = true;
            img.color = art != null ? Color.white : new Color(0.25f, 0.25f, 0.3f, 1f);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var c = card;
            btn.onClick.AddListener(() => gameManager.SelectHandCard(c));

            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.85f, 0.2f, 1f);
            outline.effectDistance = new Vector2(6, -6);
            outline.enabled = highlighted;
            if (highlighted) rt.localScale = Vector3.one * 1.08f;

            // No art assigned yet: show the name and stats as text so the card is still usable.
            if (art == null)
            {
                var label = MakeText("Label", rt, 24, TextAnchor.MiddleCenter, Color.white);
                Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12, -12));
                label.text = CardDetails(card);
            }
        }

        // ---------------- Small UI helpers ----------------

        RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        RectTransform MakePanel(string name, Transform parent, bool blocksClicks)
        {
            var rt = MakeRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = PanelColor;
            img.raycastTarget = blocksClicks;
            return rt;
        }

        Text MakeText(string name, Transform parent, int size, TextAnchor anchor, Color color)
        {
            var rt = MakeRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        Button MakeButton(string name, Transform parent, string label, out Text labelText)
        {
            var rt = MakeRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.15f, 0.15f, 0.2f, 0.95f);

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            labelText = MakeText("Label", rt, 28, TextAnchor.MiddleCenter, Color.white);
            labelText.text = label;
            Place(labelText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return btn;
        }

        static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }
    }
}