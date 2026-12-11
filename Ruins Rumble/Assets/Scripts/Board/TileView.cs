using UnityEngine;

namespace RuinsRumble
{
    public enum HighlightKind { None, Move, Attack, Spawn }

    /// <summary>Attached automatically to each tile collider that BoardView creates.</summary>
    public class TileView : MonoBehaviour
    {
        public Vector2Int coord;

        Renderer rend;

        void Awake()
        {
            rend = GetComponent<Renderer>();
            if (rend != null) rend.enabled = false;
        }

        public void SetHighlight(HighlightKind kind, Material material)
        {
            if (rend == null) return;
            if (kind == HighlightKind.None || material == null)
            {
                rend.enabled = false;
                return;
            }
            rend.sharedMaterial = material;
            rend.enabled = true;
        }
    }
}