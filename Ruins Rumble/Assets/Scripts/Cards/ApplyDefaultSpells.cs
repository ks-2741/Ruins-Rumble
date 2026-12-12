#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace RuinsRumble.EditorTools
{
    // Put this file in an Editor folder (e.g. Assets/Scripts/Editor).
    // Menu: Ruins Rumble > Apply Default Spell Effects.
    // These numbers are STARTING GUESSES so you can test spells straight away.
    // Change anything you like afterwards on each spell asset in the Inspector.
    public static class ApplyDefaultSpells
    {
        [MenuItem("Ruins Rumble/Apply Default Spell Effects")]
        public static void Apply()
        {
            int changed = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:SpellCardData"))
            {
                var spell = AssetDatabase.LoadAssetAtPath<SpellCardData>(AssetDatabase.GUIDToAssetPath(guid));
                string n = (string.IsNullOrEmpty(spell.displayName) ? spell.name : spell.displayName).ToLowerInvariant();

                if (n.Contains("super"))          // Super-Fireball: big damage, splashes nearby enemies
                {
                    spell.effect = SpellEffect.Damage; spell.target = SpellTarget.EnemySummon;
                    spell.amount = 75; spell.radius = 1; spell.turns = 0;
                }
                else if (n.Contains("fire"))      // Fireball: damage to one enemy summon
                {
                    spell.effect = SpellEffect.Damage; spell.target = SpellTarget.EnemySummon;
                    spell.amount = 50; spell.radius = 0; spell.turns = 0;
                }
                else if (n.Contains("shield"))    // Shield: one of your summons absorbs the next 50 damage
                {
                    spell.effect = SpellEffect.Shield; spell.target = SpellTarget.FriendlySummon;
                    spell.amount = 50; spell.radius = 0; spell.turns = 0;
                }
                else if (n.Contains("sleep"))     // Sleep: an enemy summon can't act on its next turn
                {
                    spell.effect = SpellEffect.Sleep; spell.target = SpellTarget.EnemySummon;
                    spell.amount = 0; spell.radius = 0; spell.turns = 1;
                }
                else continue;

                EditorUtility.SetDirty(spell);
                changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Applied default effects to {changed} spell asset(s).");
        }
    }
}
#endif