using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.UnitLogic.Abilities.Blueprints;

namespace HeroesEquipmentExpansion;

internal static class AbilityDivineExtensions
{
    public static bool BlueprintNameIsDivineOrHoly(this BlueprintAbility bp, BlueprintSpellbook sb)
    {
        if (bp == null)
        {
            return false;
        }
        if ((bp.SpellDescriptor & (SpellDescriptor.Good | SpellDescriptor.Cure | SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal | SpellDescriptor.Divine)) != SpellDescriptor.None)
        {
            return true;
        }
        if (sb != null)
        {
            return !sb.IsArcane;
        }
        return false;
    }
}
