namespace RuinsRumble
{
    public enum Team { Hero, EvilMage }

    // LVL badge on the card: L / M / H
    public enum Tier { L, M, H }

    // Everything that costs one of the 3 actions per turn
    public enum ActionType { Move, Attack, Spell, Summon, FailedSummon }
}