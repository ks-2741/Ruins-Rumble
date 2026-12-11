using System.Collections.Generic;

namespace RuinsRumble
{
    /// <summary>
    /// One player's cards: hand, reserve (face-down deck), death pile and active summons.
    /// Rule: hand limit is 4 and an active summon still counts toward it until it dies.
    /// </summary>
    public class PlayerState
    {
        public const int HandLimit = 4;

        public Team Team { get; }

        public readonly List<Card> Hand = new List<Card>();
        public readonly List<Card> Reserve = new List<Card>();   // top of the pile = last item
        public readonly List<Card> Death = new List<Card>();
        public readonly List<Card> ActiveSummons = new List<Card>();

        public PlayerState(Team team) { Team = team; }

        public int SlotsUsed => Hand.Count + ActiveSummons.Count;

        public bool HasSummonInHand
        {
            get
            {
                foreach (var c in Hand) if (c.IsSummon) return true;
                return false;
            }
        }

        /// <summary>Shuffle everything, draw 4 into hand, the rest face down in reserve.</summary>
        public void Deal(IEnumerable<Card> cards, System.Random rng)
        {
            Hand.Clear(); Reserve.Clear(); Death.Clear(); ActiveSummons.Clear();

            var all = new List<Card>(cards);
            Shuffle(all, rng);
            for (int i = 0; i < all.Count; i++)
            {
                if (i < HandLimit) Hand.Add(all[i]);
                else Reserve.Add(all[i]);
            }
        }

        /// <summary>Start of turn: refill up to the hand limit. If reserve runs out, carry on with what's left.</summary>
        public List<Card> Replenish()
        {
            var drawn = new List<Card>();
            while (SlotsUsed < HandLimit && Reserve.Count > 0)
            {
                var c = Reserve[Reserve.Count - 1];
                Reserve.RemoveAt(Reserve.Count - 1);
                Hand.Add(c);
                drawn.Add(c);
            }
            return drawn;
        }

        /// <summary>Failed summon roll: card goes into reserve and the reserve is reshuffled.</summary>
        public void ReturnFailedSummon(Card card, System.Random rng)
        {
            Hand.Remove(card);
            Reserve.Add(card);
            Shuffle(Reserve, rng);
        }

        public void ActivateSummon(Card card)
        {
            Hand.Remove(card);
            ActiveSummons.Add(card);
        }

        public void KillSummon(Card card)
        {
            ActiveSummons.Remove(card);
            Death.Add(card);
        }

        public void PlaySpell(Card card)
        {
            Hand.Remove(card);
            Death.Add(card);
        }

        public static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }
    }
}