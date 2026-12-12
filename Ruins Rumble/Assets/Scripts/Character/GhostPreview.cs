using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace RuinsRumble
{
    /// <summary>
    /// Shows one see-through copy of a piece, wall or pillar. It is only rebuilt when the key changes,
    /// so it is safe to call Show every frame.
    /// </summary>
    public class GhostPreview
    {
        GameObject ghost;
        object key;

        public void Show(object newKey, Func<GameObject> build, Material material)
        {
            if (ghost != null && Equals(key, newKey)) return;

            Hide();
            if (material == null) return;

            ghost = build();
            if (ghost == null) return;

            key = newKey;
            MakeGhost(ghost, material);
        }

        public void Hide()
        {
            if (ghost != null) UnityEngine.Object.Destroy(ghost);
            ghost = null;
            key = null;
        }

        static void MakeGhost(GameObject go, Material material)
        {
            go.name = "Preview";

            // The preview must never block the mouse or bump into real pieces.
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var body in go.GetComponentsInChildren<Rigidbody>())
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }
}