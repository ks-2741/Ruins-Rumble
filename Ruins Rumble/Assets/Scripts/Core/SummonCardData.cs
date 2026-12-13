using UnityEngine;

namespace RuinsRumble
{
    [CreateAssetMenu(menuName = "Ruins Rumble/Summon Card", fileName = "NewSummonCard")]
    public class SummonCardData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName;
        public Team team;
        public Tier tier;

        [Header("MAD stats")]
        [Min(1)] public int maxHp = 75;
        [Min(1)] public int move = 1;
        [Min(0)] public int attack = 25;
        [Range(1, 6)] public int diceMin = 1;
        [Range(1, 6)] public int diceMax = 5;

        [Header("Visuals")]
        public Sprite cardArt;
        public GameObject piecePrefab;
        public GameObject cardPrefab;

        // A summon succeeds when the d6 roll falls inside this card's own dice range.
        public bool RollSucceeds(int roll) => roll >= diceMin && roll <= diceMax;
    }
}