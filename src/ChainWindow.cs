using System;

namespace HeroesEquipmentMod
{
    internal sealed class ChainWindow
    {
        internal long Generation { get; private set; }
        internal double Age(TimeSpan now) => (now - openedAt).TotalSeconds;
        internal int Channel;
        internal bool ArcaneUsed;
        private bool offered;
        private bool reserved;
        private bool spent;
        private object turn;
        private TimeSpan openedAt;

        // Preserve the round lock when equipment or settings change.
        public void Expire()
        {
            spent = true;
            reserved = false;
        }

        public bool Offer(object currentTurn, TimeSpan now)
        {
            if (offered && (reserved || SameRound(currentTurn, now)))
                return false;

            Generation++;
            offered = true;
            spent = false;
            turn = currentTurn;
            openedAt = now;
            return true;
        }

        internal bool Pending => offered && !reserved && !spent;

        public bool IsAvailable(object currentTurn, TimeSpan now) => Pending && SameRound(currentTurn, now);

        private bool SameRound(object currentTurn, TimeSpan now)
        {
            return ReferenceEquals(turn, currentTurn)
                && (turn != null || (now >= openedAt && now - openedAt < TimeSpan.FromSeconds(6)));
        }

        // Losing the tier suspends use without consuming or extending the window.
        public bool CanUse(object currentTurn, TimeSpan now, bool equipped) =>
            equipped && IsAvailable(currentTurn, now);

        internal bool Matches(long generation, object originalTurn, object currentTurn) =>
            Generation == generation && ReferenceEquals(originalTurn, currentTurn);

        public bool TryReserve(object currentTurn, TimeSpan now)
        {
            if (!IsAvailable(currentTurn, now))
                return false;

            reserved = true;
            return true;
        }

        public void Finish(bool cast)
        {
            if (!reserved)
                return;

            reserved = false;
            spent |= cast;
        }
    }
}
