using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Makes spawned models sit exactly on the grid, whatever their pivot or import scale:
    /// it measures the model's renderers, then centres the model on the target point with its
    /// base on the board surface. Optionally scales it to fit and turns a long model (a wall)
    /// so it runs along the right grid axis.
    /// </summary>
    public static class PieceFitter
    {
        public static Bounds GetBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool has = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>Centre the model on target (x/z) and put its lowest point at target.y.</summary>
        public static void SnapTo(GameObject go, Vector3 target)
        {
            var b = GetBounds(go);
            go.transform.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z);
        }

        /// <summary>
        /// Call right after Instantiate (set the rotation you want first).
        /// targetLongSide: scale uniformly so the model's longest side matches this (0 = keep its scale).
        /// orientLongAxis: for walls, rotate 90 degrees if needed so the long side runs along grid x
        /// (or along grid y when longAxisAlongGridY is true).
        /// </summary>
        public static void FitToFootprint(GameObject go, Transform gridOrigin, Vector3 center,
                                          float targetLongSide, bool orientLongAxis, bool longAxisAlongGridY)
        {
            if (orientLongAxis)
            {
                var b = GetBounds(go);
                bool gridXIsWorldX = Mathf.Abs(Vector3.Dot(gridOrigin.right, Vector3.right)) > 0.5f;
                float alongGridX = gridXIsWorldX ? b.size.x : b.size.z;
                float alongGridY = gridXIsWorldX ? b.size.z : b.size.x;

                bool longIsGridY = alongGridY > alongGridX;
                if (Mathf.Abs(alongGridX - alongGridY) > 0.001f && longIsGridY != longAxisAlongGridY)
                    go.transform.Rotate(gridOrigin.up, 90f, Space.World);
            }

            if (targetLongSide > 0f)
            {
                var b = GetBounds(go);
                float longest = Mathf.Max(b.size.x, b.size.z);
                if (longest > 0.0001f) go.transform.localScale *= targetLongSide / longest;
            }

            SnapTo(go, center);
        }
    }
}