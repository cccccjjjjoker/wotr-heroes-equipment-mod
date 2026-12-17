using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.ActivatableAbilities;

namespace HeroesEquipmentMod;

[HarmonyPatch(typeof(MetamagicRodMechanics), "IsSuitableAbility")]
internal static class StaffMetamagic
{
    private enum RodKind : byte
    {
        None,
        Generic,
        Support,
        Persistent,
        UrgashFire,
        TidesCold
    }

    private readonly struct RodCacheEntry
    {
        public readonly RodKind Kind;

        public readonly BlueprintAbilityResource Resource;

        public RodCacheEntry(RodKind kind, BlueprintAbilityResource resource)
        {
            Kind = kind;
            Resource = resource;
        }
    }

    private const string StaffRod = "StaffRod_";

    private const string SupportRod = "StaffRod_Support_";

    private const string SupportHymnRod = "StaffRod_SupportHymn_";

    private const string PersistentRod = "StaffRod_Persistent_";

    private const string UrgashFireRod = "StaffRod_UrgashFire_";

    private static readonly BlueprintGuid ColdConversion = BlueprintGuid.Parse("7ad83cd9291a56e28d1b8a74fd0070fa");
    private const string TidesColdRod = "StaffRod_TidesCold_";

    private static readonly Dictionary<BlueprintActivatableAbility, RodCacheEntry> RodCache = new Dictionary<BlueprintActivatableAbility, RodCacheEntry>();

    private static RodCacheEntry GetRodInfo(BlueprintActivatableAbility rod)
    {
        if (RodCache.TryGetValue(rod, out var value))
        {
            return value;
        }
        string text = rod.name ?? "";
        BlueprintAbilityResource resource = null;
        RodKind kind;
        if (!text.StartsWith("StaffRod_", StringComparison.Ordinal))
        {
            kind = RodKind.None;
        }
        else
        {
            resource = rod.GetComponent<ActivatableAbilityResourceLogic>()?.RequiredResource;
            kind = ((text.StartsWith("StaffRod_Support_", StringComparison.Ordinal) || text.StartsWith("StaffRod_SupportHymn_", StringComparison.Ordinal)) ? RodKind.Support : (text.StartsWith("StaffRod_Persistent_", StringComparison.Ordinal) ? RodKind.Persistent : (text.StartsWith("StaffRod_UrgashFire_", StringComparison.Ordinal) ? RodKind.UrgashFire : ((!text.StartsWith("StaffRod_TidesCold_", StringComparison.Ordinal)) ? RodKind.Generic : RodKind.TidesCold))));
        }
        RodCacheEntry rodCacheEntry = new RodCacheEntry(kind, resource);
        RodCache[rod] = rodCacheEntry;
        return rodCacheEntry;
    }

    private static void Postfix(MetamagicRodMechanics __instance, AbilityData ability, ref bool __result)
    {
        BlueprintActivatableAbility rodAbility = __instance.RodAbility;
        if (rodAbility == null)
        {
            return;
        }
        RodCacheEntry rodInfo = GetRodInfo(rodAbility);
        if (rodInfo.Kind == RodKind.None)
        {
            return;
        }
        bool flag = rodInfo.Kind == RodKind.Support;
        if (!flag && !__result)
        {
            return;
        }
        BlueprintAbilityResource resource = rodInfo.Resource;
        Metamagic metamagic = __instance.Metamagic;
        if (ability?.Spellbook != null && ability.SourceItem == null && ability.SpellLevel <= __instance.MaxSpellLevel && ability.Blueprint.Type == AbilityType.Spell)
        {
            MetamagicData metamagicData = ability.MetamagicData;
            if ((metamagicData == null || !metamagicData.Has(metamagic)) && resource != null)
            {
                UnitDescriptor caster = ability.Caster;
                if (caster != null && caster.Resources.HasEnoughResource(resource, 1))
                {
                    if (flag)
                    {
                        bool flag2 = __instance.AbilitiesWhiteList.Contains(ability.Blueprint) || (ability.Blueprint.Parent != null && __instance.AbilitiesWhiteList.Contains(ability.Blueprint.Parent));
                        __result = flag2;
                    }
                    else if ((ability.Blueprint.AvailableMetamagic & metamagic) != metamagic)
                    {
                        __result = false;
                    }
                    else if (rodInfo.Kind == RodKind.Persistent)
                    {
                        bool flag3 = __instance.AbilitiesWhiteList.Contains(ability.Blueprint) || (ability.Blueprint.Parent != null && __instance.AbilitiesWhiteList.Contains(ability.Blueprint.Parent));
                        __result = !flag3;
                    }
                    else if (rodInfo.Kind == RodKind.UrgashFire)
                    {
                        __result = (ability.Blueprint.SpellDescriptor & SpellDescriptor.Fire) != 0;
                    }
                    else if (rodInfo.Kind == RodKind.TidesCold)
                    {
                        var elements = ability.Blueprint.SpellDescriptor;
                        const SpellDescriptor converted = SpellDescriptor.Fire | SpellDescriptor.Acid |
                            SpellDescriptor.Electricity | SpellDescriptor.Sonic;
                        __result = (elements & SpellDescriptor.Cold) != 0 ||
                            ((elements & converted) != 0 && Resonance.Live(caster.Unit, ColdConversion));
                    }
                    return;
                }
            }
        }
        __result = false;
    }
}
