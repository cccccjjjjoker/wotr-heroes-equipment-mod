using System;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities;

namespace HeroesEquipmentMod;

internal static class Spellbook
{
    internal static bool Check(UnitEntityData unit, string spellGuid)
    {
        if (unit == null || string.IsNullOrEmpty(spellGuid))
        {
            return false;
        }
        BlueprintGuid blueprintGuid;
        try
        {
            blueprintGuid = BlueprintGuid.Parse(spellGuid);
        }
        catch (Exception)
        {
            return false;
        }
        AbilityCollection abilityCollection = ((unit.Descriptor == null) ? null : unit.Descriptor.Abilities);
        if (abilityCollection == null)
        {
            return false;
        }
        foreach (Ability item in abilityCollection)
        {
            AbilityData abilityData = item?.Data;
            if (!(abilityData == null) && abilityData.Blueprint != null && !(abilityData.Blueprint.AssetGuid != blueprintGuid))
            {
                BlueprintSpellbook spellbookBlueprint = abilityData.SpellbookBlueprint;
                if (spellbookBlueprint != null && !spellbookBlueprint.Spontaneous && abilityData.SpellLevelInSpellbook.HasValue)
                {
                    return true;
                }
            }
        }
        return false;
    }
}
