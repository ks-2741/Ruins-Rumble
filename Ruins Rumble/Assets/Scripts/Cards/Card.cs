namespace RuinsRumble
{
    /// <summary>
    /// One physical card in a match. Wraps either summon data or spell data.
    /// The card's Id doubles as the unit id on the Board while it is an active summon.
    /// </summary>
    public class Card
    {
        static int nextId = 1;

        public int Id { get; } = nextId++;
        public SummonCardData Summon { get; }
        public SpellCardData Spell { get; }

        public bool IsSummon => Summon != null;
        public Team Team => IsSummon ? Summon.team : Spell.team;
        public string Name => IsSummon ? Summon.displayName : Spell.displayName;

        // Live state (summons only)
        public int CurrentHp;
        public int SummonedOnTurn = -1;
        public int ReviveHp;          // HP it comes back with when next summoned (0 = full)

        // Spell effects currently on this summon
        public int ShieldPoints;      // damage it will absorb before HP is touched
        public int ShieldTurnsLeft;   // rounds left on the shield (0 = until used up)
        public int SleepTurnsLeft;    // own turns it still can't act
        public bool IsAsleep => SleepTurnsLeft > 0;

        public Card(SummonCardData summon)
        {
            Summon = summon;
            CurrentHp = summon.maxHp;
        }

        public Card(SpellCardData spell)
        {
            Spell = spell;
        }
    }
}