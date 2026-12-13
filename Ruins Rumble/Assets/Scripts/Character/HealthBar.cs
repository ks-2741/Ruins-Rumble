using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Floating HP bar (with a blue shield strip) above a summon's piece.
    /// Not parented to the piece, so model scale and rotation can't distort it.
    /// </summary>
    public class HealthBar : MonoBehaviour
    {
        Transform target;
        Card card;
        Renderer[] targetRenderers;
        Transform fill, shield;
        SpriteRenderer fillRenderer;
        float width, height;

        public static void Create(Transform piece, Card card, float tileSize)
        {
            var bar = new GameObject($"Health Bar ({card.Name})").AddComponent<HealthBar>();
            bar.target = piece;
            bar.card = card;
            bar.targetRenderers = piece.GetComponentsInChildren<Renderer>();
            bar.width = tileSize * 0.45f;
            bar.height = tileSize * 0.07f;
            bar.Build();
        }

        void Build()
        {
            var centre = new Vector2(0.5f, 0.5f);
            var left = new Vector2(0f, 0.5f);
            float border = height * 0.25f;

            var back = MakeBit("Back", centre, new Color(0.05f, 0.05f, 0.05f), 100);
            back.transform.localScale = new Vector3(width + border, height + border, 1f);

            fillRenderer = MakeBit("Fill", left, Color.green, 101);
            fill = fillRenderer.transform;
            fill.localPosition = new Vector3(-width / 2f, 0f, 0f);

            shield = MakeBit("Shield", left, new Color(0.3f, 0.7f, 1f), 101).transform;
            shield.localPosition = new Vector3(-width / 2f, height * 0.9f, 0f);
        }

        SpriteRenderer MakeBit(string name, Vector2 pivot, Color colour, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);

            var tex = Texture2D.whiteTexture;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, tex.width);
            renderer.color = colour;
            renderer.sortingOrder = order;
            return renderer;
        }

        void LateUpdate()
        {
            // The piece was destroyed, so the bar goes too.
            if (target == null) { Destroy(gameObject); return; }

            // Sit just above the top of the model, even while it is moving.
            var bounds = new Bounds(target.position, Vector3.zero);
            if (targetRenderers.Length > 0)
            {
                bounds = targetRenderers[0].bounds;
                foreach (var r in targetRenderers) bounds.Encapsulate(r.bounds);
            }
            transform.position = new Vector3(bounds.center.x, bounds.max.y + height * 2f, bounds.center.z);

            var cam = ActiveCamera();
            if (cam != null) transform.rotation = cam.transform.rotation;

            float hp = Mathf.Clamp01((float)card.CurrentHp / card.Summon.maxHp);
            fill.localScale = new Vector3(width * hp, height, 1f);
            fillRenderer.color = hp > 0.5f ? Color.green : hp > 0.25f ? Color.yellow : Color.red;

            float guard = Mathf.Clamp01((float)card.ShieldPoints / card.Summon.maxHp);
            shield.localScale = new Vector3(width * guard, height * 0.5f, 1f);
        }

        // Works with your two switching cameras: uses whichever enabled one draws on top.
        static Camera ActiveCamera()
        {
            Camera best = null;
            foreach (var c in Camera.allCameras)
                if (best == null || c.depth > best.depth) best = c;
            return best;
        }
    }
}