using System;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Decides whether a character can already cast a given spell from a prepared (non-spontaneous)
    /// spellbook. That is the design-sheet condition for using a staff active through the caster's own
    /// caster level and DC instead of the item's fixed values.
    /// </summary>
    internal static class Spellbook
    {
        internal static bool Check(UnitEntityData unit, string spellGuid)
        {
            if (unit == null || string.IsNullOrEmpty(spellGuid))
                return false;

            BlueprintGuid guid;
            try
            {
                guid = BlueprintGuid.Parse(spellGuid);
            }
            catch (Exception)
            {
                return false;
            }

            var abilities = unit.Descriptor == null ? null : unit.Descriptor.Abilities;
            if (abilities == null)
                return false;

            foreach (var ability in abilities)
            {
                var data = ability == null ? null : ability.Data;
                if (data == null || data.Blueprint == null || data.Blueprint.AssetGuid != guid)
                    continue;
                var book = data.SpellbookBlueprint;
                if (book == null || book.Spontaneous)
                    continue;                       // prepared spellbooks only
                if (data.SpellLevelInSpellbook == null)
                    continue;                       // not actually slotted yet
                return true;
            }
            return false;
        }
    }
}