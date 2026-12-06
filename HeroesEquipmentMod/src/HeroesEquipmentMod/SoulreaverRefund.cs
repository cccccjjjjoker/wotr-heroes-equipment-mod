using System;

namespace HeroesEquipmentMod
{
    internal static class SoulreaverRefund
    {
        internal static Action<string> Warn = delegate { };

        internal static void Init(ModData data)
        {
            // Soulreaver slot refund T3/T4/T5 and combat tracking moved to
            // EventBus-driven EquipmentMechanics in 0.1.14.
        }

        internal static void SettleAfterCombat() { }
    }
}
