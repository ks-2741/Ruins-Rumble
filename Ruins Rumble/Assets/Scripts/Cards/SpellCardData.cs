using UnityEngine;

namespace RuinsRumble
{
    public enum SpellEffect { Damage, Shield, Sleep, Heal, Revive }
    public enum SpellTarget { EnemySummon, FriendlySummon }

    /// <summary>
    /// A spell card. Set the effect in the Inspector: no code needed per spell.
    /// Casting costs 1 action, and the card goes to the death pile afterwards.
    /// </summary>
    [CreateAssetMenu(menuName = "Ruins Rumble/Spell Card", fileName = "NewSpellCard")]
    public class SpellCardData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName;
        public Team team;
        [Tooltip("Optional. Leave empty to show an auto-written description of the effect.")]
        [TextArea] public string description;
        public Sprite cardArt;

        [Header("Effects (optional)")]
        [Tooltip("Leave empty to use the built-in effect for this spell type.")]
        public GameObject vfxPrefab;
        [Tooltip("Optional. Spawns above the target and falls onto it, e.g. a fireball.")]
        public GameObject fallingPrefab;
        public AudioClip castSound;

        [Header("Effect")]
        public SpellEffect effect = SpellEffect.Damage;
        public SpellTarget target = SpellTarget.EnemySummon;

        [Tooltip("Damage dealt / HP healed / shield points granted / HP a revived summon comes back with.")]
        [Min(0)] public int amount = 50;

        [Tooltip("Sleep: how many of the target's turns it can't act. " +
                 "Shield: how many rounds it lasts (0 = lasts until it has absorbed all its points).")]
        [Min(0)] public int turns = 1;

        [Tooltip("Damage only: also hits every enemy summon within this many squares of the target (0 = just the target).")]
        [Min(0)] public int radius = 0;

        public GameObject cardPrefab;

        public string Describe()
        {
            if (!string.IsNullOrWhiteSpace(description)) return description;

            string who = target == SpellTarget.EnemySummon ? "an enemy summon" : "one of your summons";
            switch (effect)
            {
                case SpellEffect.Damage:
                    return radius > 0
                        ? $"Deals {amount} damage to {who} and every enemy summon within {radius} square(s) of it."
                        : $"Deals {amount} damage to {who}.";
                case SpellEffect.Shield:
                    return turns > 0
                        ? $"Gives {who} a {amount} point shield for {turns} round(s)."
                        : $"Gives {who} a shield that absorbs the next {amount} damage.";
                case SpellEffect.Sleep:
                    return $"Puts {who} to sleep: it can't move or attack for {turns} of its turn(s).";
                case SpellEffect.Revive:
                    return $"Returns a random summon card from your graveyard to your reserve. It comes back with {amount} HP.";
                case SpellEffect.Heal:
                    return $"Restores {amount} HP to {who}.";
            }
            return "";
        }
    }
}