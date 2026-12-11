using UnityEngine;

namespace RuinsRumble
{
    // Placeholder until the spell list is decided. Effects get added later.
    [CreateAssetMenu(menuName = "Ruins Rumble/Spell Card", fileName = "NewSpellCard")]
    public class SpellCardData : ScriptableObject
    {
        public string displayName;
        public Team team;
        [TextArea] public string description;
        public Sprite cardArt;
    }
}