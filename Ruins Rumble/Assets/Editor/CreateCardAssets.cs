#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RuinsRumble.EditorTools
{
    // Put this file in an Editor folder (e.g. Assets/Scripts/Editor).
    // Menu: Ruins Rumble > Create Summon Card Assets. Safe to re-run: it updates existing assets
    // and keeps any art/prefab you've already assigned.
    public static class CreateCardAssets
    {
        const string Folder = "Assets/RuinsRumble/Cards";

        [MenuItem("Ruins Rumble/Create Summon Card Assets")]
        public static void Create()
        {
            Directory.CreateDirectory(Folder);

            // Evil Mage (red)
            Make("Demon", Team.EvilMage, Tier.M, 100, 1, 50, 3, 6);
            Make("Orc", Team.EvilMage, Tier.M, 100, 1, 50, 3, 6);
            Make("Mage", Team.EvilMage, Tier.L, 75, 1, 25, 1, 5);
            Make("Skeleton", Team.EvilMage, Tier.L, 75, 1, 25, 1, 5);
            Make("Dragon", Team.EvilMage, Tier.H, 125, 3, 75, 5, 6);
            Make("Goblin", Team.EvilMage, Tier.L, 75, 1, 25, 1, 5);

            // Hero (blue)
            Make("Golem", Team.Hero, Tier.M, 100, 1, 50, 3, 6);
            Make("Knight", Team.Hero, Tier.M, 100, 1, 50, 3, 6);
            Make("Griffin", Team.Hero, Tier.H, 125, 3, 75, 5, 6);
            Make("Wizard", Team.Hero, Tier.L, 75, 1, 25, 1, 5);
            Make("Elf", Team.Hero, Tier.L, 75, 1, 25, 1, 5);
            Make("Archer", Team.Hero, Tier.L, 75, 1, 25, 1, 5);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void Make(string name, Team team, Tier tier, int hp, int move, int atk, int dMin, int dMax)
        {
            string path = $"{Folder}/{name}.asset";
            var card = AssetDatabase.LoadAssetAtPath<SummonCardData>(path);
            bool isNew = card == null;
            if (isNew) card = ScriptableObject.CreateInstance<SummonCardData>();

            card.displayName = name;
            card.team = team;
            card.tier = tier;
            card.maxHp = hp;
            card.move = move;
            card.attack = atk;
            card.diceMin = dMin;
            card.diceMax = dMax;

            if (isNew) AssetDatabase.CreateAsset(card, path);
            else EditorUtility.SetDirty(card);
        }
    }
}
#endif