using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RuinsRumble
{
    /// <summary>
    /// Builds a grid of clickable tile colliders over your board model, owns the Board state,
    /// converts grid coords to world positions, and raises TileHovered / TileClicked.
    /// Put this on an empty GameObject called "BoardView" and set the Origin transform.
    /// </summary>
    public class BoardView : MonoBehaviour
    {
        [Header("Grid size")]
        public int width = 8;
        public int height = 8;
        public float tileSize = 1f;

        [Header("Placement")]
        [Tooltip("Empty transform at the BOTTOM-LEFT corner of the playable grid, on the board surface. " +
                 "Its right (red X) axis runs along x, its forward (blue Z) axis runs along y. " +
                 "Rotate/move this to line the yellow gizmo grid up with the squares on your board model.")]
        public Transform origin;

        [Header("Highlight materials (use transparent materials)")]
        public Material moveMaterial;
        public Material attackMaterial;
        public Material spawnMaterial;

        [Header("Input")]
        public LayerMask tileMask = ~0;
        public Camera cam;

        public Board Board { get; private set; }

        /// <summary>True while a piece is in the air. Tile clicks are ignored during this time.</summary>
        public bool IsPieceMoving { get; private set; }

        /// <summary>The tile under the mouse changed (null = mouse is off the board or over the UI).</summary>
        public event Action<Vector2Int?> TileHovered;
        public event Action<Vector2Int> TileClicked;

        TileView[,] tiles;
        Vector2Int? lastHover;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (origin == null) origin = transform;

            Board = new Board(width, height);
            BuildTiles();
        }

        void BuildTiles()
        {
            tiles = new TileView[width, height];
            var parent = new GameObject("Tiles").transform;
            parent.SetParent(transform, false);

            int tilesLayer = LayerMask.NameToLayer("Tiles");

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = $"Tile {x},{y}";
                    if (tilesLayer >= 0) go.layer = tilesLayer;
                    go.transform.SetParent(parent, false);
                    go.transform.position = GridToWorld(new Vector2Int(x, y)) + origin.up * 0.005f;
                    go.transform.rotation = origin.rotation;
                    go.transform.localScale = new Vector3(tileSize * 0.98f, 0.01f, tileSize * 0.98f);

                    var tile = go.AddComponent<TileView>();
                    tile.coord = new Vector2Int(x, y);
                    tiles[x, y] = tile;
                }
            }
        }

        /// <summary>World position at the centre of a tile, on the board surface.</summary>
        public Vector3 GridToWorld(Vector2Int p)
        {
            return origin.position
                 + origin.right * ((p.x + 0.5f) * tileSize)
                 + origin.forward * ((p.y + 0.5f) * tileSize);
        }

        /// <summary>World position at the middle of a group of tiles (e.g. a 2-square wall).</summary>
        public Vector3 GridToWorld(IReadOnlyList<Vector2Int> group)
        {
            Vector3 sum = Vector3.zero;
            foreach (var p in group) sum += GridToWorld(p);
            return group.Count > 0 ? sum / group.Count : origin.position;
        }

        // ---- Piece movement ----

        /// <summary>
        /// Lifts a piece, carries it to a world position and sets it down.
        /// </summary>
        public bool MovePiece(Transform piece, Vector3 target, Action onArrived = null)
        {
            if (IsPieceMoving) return false;

            var mover = piece.GetComponent<PieceMover>();
            if (mover == null) mover = piece.gameObject.AddComponent<PieceMover>();
            if (mover.IsMoving) return false;

            ClearHighlights();
            IsPieceMoving = true;
            return mover.MoveTo(target, () =>
            {
                IsPieceMoving = false;
                onArrived?.Invoke();
            });
        }

        void Update()
        {
            if (cam == null) return;

            // Uses the old Input Manager. If your project is set to the new Input System only,
            // change Active Input Handling to "Both" in Player settings, or swap this for Mouse.current.
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            Vector2Int? hover = null;
            if (!overUI)
            {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out var hit, 200f, tileMask))
                {
                    var tile = hit.collider.GetComponent<TileView>();
                    if (tile != null) hover = tile.coord;
                }
            }

            if (hover != lastHover)
            {
                lastHover = hover;
                TileHovered?.Invoke(hover);
            }

            if (!IsPieceMoving && Input.GetMouseButtonDown(0) && hover.HasValue)
                TileClicked?.Invoke(hover.Value);
        }

        // ---- Highlighting ----

        public void ClearHighlights()
        {
            foreach (var t in tiles) t.SetHighlight(HighlightKind.None, null);
        }

        public void Highlight(IEnumerable<Vector2Int> coords, HighlightKind kind)
        {
            var mat = kind == HighlightKind.Move ? moveMaterial
                    : kind == HighlightKind.Attack ? attackMaterial
                    : spawnMaterial;

            foreach (var c in coords)
                if (Board.InBounds(c)) tiles[c.x, c.y].SetHighlight(kind, mat);
        }

        // Draws the grid in the Scene view so you can line it up with your board model.
        void OnDrawGizmos()
        {
            var o = origin != null ? origin : transform;
            Gizmos.color = Color.yellow;
            Vector3 r = o.right * tileSize, f = o.forward * tileSize;

            for (int x = 0; x <= width; x++)
                Gizmos.DrawLine(o.position + r * x, o.position + r * x + f * height);
            for (int y = 0; y <= height; y++)
                Gizmos.DrawLine(o.position + f * y, o.position + f * y + r * width);
        }
    }
}