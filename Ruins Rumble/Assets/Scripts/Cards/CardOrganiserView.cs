using System.Collections.Generic;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// One player's physical card mat beside the board: Reserve (face-down pile),
    /// Summons On-Field (2x2) and Graveyard (pile).
    /// Only reads from the Match; it never changes the rules.
    /// </summary>
    public class CardOrganiserView : MonoBehaviour
    {
        [Header("Links")]
        public GameManager gameManager;
        public Team team;

        [Tooltip("Prefab shown for face-down cards in the reserve.")]
        public GameObject cardBackPrefab;

        [Header("Zones (empty objects in the CENTRE of each box, just above the mat)")]
        public Transform reserveAnchor;
        public Transform fieldAnchor;
        public Transform graveyardAnchor;

        [Header("Layout")]
        public float cardScale = 1f;
        [Tooltip("Only needed if your prefabs don't lie flat and upright by themselves.")]
        public Vector3 rotationOffset = Vector3.zero;
        public Vector2 fieldSpacing = new Vector2(2.6f, 3.6f);
        public float stackHeight = 0.05f;

        readonly List<GameObject> spawned = new List<GameObject>();

        void Start()
        {
            if (gameManager != null) gameManager.StateChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (gameManager != null) gameManager.StateChanged -= Refresh;
        }

        void Refresh()
        {
            if (gameManager == null || gameManager.match == null) return;

            var player = gameManager.match.PlayerOf(team);
            Clear();

            // Reserve: face down, one card per card held, so the pile height shows the count.
            for (int i = 0; i < player.Reserve.Count; i++)
                Spawn(cardBackPrefab, reserveAnchor, reserveAnchor.position, i);

            // On field: 2 columns x 2 rows, centred on the anchor.
            for (int i = 0; i < player.ActiveSummons.Count; i++)
            {
                float x = (i % 2 - 0.5f) * fieldSpacing.x;
                float z = (0.5f - i / 2) * fieldSpacing.y;
                Vector3 position = fieldAnchor.position + fieldAnchor.right * x + fieldAnchor.forward * z;
                Spawn(PrefabOf(player.ActiveSummons[i]), fieldAnchor, position, 0);
            }

            // Graveyard: dead summons and used spells.
            int height = 0;
            foreach (Card card in player.Death)
                Spawn(PrefabOf(card), graveyardAnchor, graveyardAnchor.position, height++);
        }

        GameObject PrefabOf(Card card)
        {
            GameObject prefab = card.IsSummon ? card.Summon.cardPrefab : card.Spell.cardPrefab;
            if (prefab == null) Debug.LogWarning($"{card.Name} has no Card Prefab assigned.", this);
            return prefab;
        }

        void Spawn(GameObject prefab, Transform anchor, Vector3 position, int layer)
        {
            if (prefab == null) return;

            Quaternion rotation = anchor.rotation * Quaternion.Euler(rotationOffset) * prefab.transform.rotation;
            var go = Instantiate(prefab, position + Vector3.up * (stackHeight * layer), rotation);
            go.transform.localScale = prefab.transform.localScale * cardScale;

            spawned.Add(go);
        }

        void Clear()
        {
            foreach (var go in spawned) Destroy(go);
            spawned.Clear();
        }
    }
}