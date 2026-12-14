using System;

namespace HeroesEquipmentMod
{
    internal sealed class ChainWindow
    {
        private bool offered;
        private bool reserved;
        private bool spent;
        private object turn;
        private TimeSpan openedAt;

        // Preserve the per-combat limit when equipment or settings change.
        public void Expire()
        {
            spent = true;
            reserved = false;
            turn = null;
        }

        public bool Offer(object currentTurn, TimeSpan now)
        {
            if (offered)
                return false;

            offered = true;
            turn = currentTurn;
            openedAt = now;
            return true;
        }

        internal bool Pending => offered && !reserved && !spent;

        public bool IsAvailable(object currentTurn, TimeSpan now)
        {
            return Pending && ReferenceEquals(turn, currentTurn)
                && (turn != null || (now >= openedAt && now - openedAt < TimeSpan.FromSeconds(6)));
        }

        // Losing the tier suspends use without consuming or extending the window.
        public bool CanUse(object currentTurn, TimeSpan now, bool equipped) =>
            equipped && IsAvailable(currentTurn, now);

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
