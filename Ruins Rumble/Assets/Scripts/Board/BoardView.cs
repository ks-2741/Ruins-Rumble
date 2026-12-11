using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Builds a grid of clickable tile colliders over your board model, owns the Board state,
    /// converts grid coords to world positions, and raises TileClicked when a tile is clicked.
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
                 "The Hero side is y = 0.")]
        public Transform origin;

        [Header("Highlight materials (use transparent materials)")]
        public Material moveMaterial;
        public Material attackMaterial;
        public Material spawnMaterial;

        [Header("Input")]
        public LayerMask tileMask = ~0;
        public Camera cam;

        public Board Board { get; private set; }
        public event Action<Vector2Int> TileClicked;

        TileView[,] tiles;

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

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = $"Tile {x},{y}";
                    int tilesLayer = LayerMask.NameToLayer("Tiles");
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

        /// <summary>World position at the centre of a tile.</summary>
        public Vector3 GridToWorld(Vector2Int p)
        {
            return origin.position
                 + origin.right * ((p.x + 0.5f) * tileSize)
                 + origin.forward * ((p.y + 0.5f) * tileSize);
        }

        void Update()
        {
            // Uses the old Input Manager. If your project is set to the new Input System only,
            // change Active Input Handling to "Both" in Player settings, or swap this for Mouse.current.
            if (!Input.GetMouseButtonDown(0) || cam == null) return;

            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out var hit, 200f, tileMask))
            {
                var tile = hit.collider.GetComponent<TileView>();
                if (tile != null) TileClicked?.Invoke(tile.coord);
            }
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