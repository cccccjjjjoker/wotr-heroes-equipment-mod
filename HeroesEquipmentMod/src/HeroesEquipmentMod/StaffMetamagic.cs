using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.ActivatableAbilities;

namespace HeroesEquipmentMod
{
    [HarmonyPatch(typeof(MetamagicRodMechanics), nameof(MetamagicRodMechanics.IsSuitableAbility))]
    internal static class StaffMetamagic
    {
        private const string StaffRod = "StaffRod_";
        private const string SupportRod = "StaffRod_Support_";
        private const string SupportHymnRod = "StaffRod_SupportHymn_";
        private const string PersistentRod = "StaffRod_Persistent_";
        private const string UrgashFireRod = "StaffRod_UrgashFire_";
        private const string TidesColdRod = "StaffRod_TidesCold_";

        private enum RodKind : byte
        {
            None = 0,
            Generic = 1,
            Support = 2,
            Persistent = 3,
            UrgashFire = 4,
            TidesCold = 5,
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

        private static readonly Dictionary<BlueprintActivatableAbility, RodCacheEntry> RodCache =
            new Dictionary<BlueprintActivatableAbility, RodCacheEntry>();

        private static RodCacheEntry GetRodInfo(BlueprintActivatableAbility rod)
        {
            if (RodCache.TryGetValue(rod, out var cached))
                return cached;

            var name = rod.name ?? "";
            RodKind kind;
            BlueprintAbilityResource res = null;
            if (!name.StartsWith(StaffRod, StringComparison.Ordinal))
            {
                kind = RodKind.None;
            }
            else
            {
                res = rod.GetComponent<ActivatableAbilityResourceLogic>()?.RequiredResource;
                if (name.StartsWith(SupportRod, StringComparison.Ordinal) || name.StartsWith(SupportHymnRod, StringComparison.Ordinal))
                    kind = RodKind.Support;
                else if (name.StartsWith(PersistentRod, StringComparison.Ordinal))
                    kind = RodKind.Persistent;
                else if (name.StartsWith(UrgashFireRod, StringComparison.Ordinal))
                    kind = RodKind.UrgashFire;
                else if (name.StartsWith(TidesColdRod, StringComparison.Ordinal))
                    kind = RodKind.TidesCold;
                else
                    kind = RodKind.Generic;
            }

            var entry = new RodCacheEntry(kind, res);
            RodCache[rod] = entry;
            return entry;
        }

        private static void Postfix(MetamagicRodMechanics __instance, AbilityData ability, ref bool __result)
        {
            var rod = __instance.RodAbility;
            if (rod == null)
                return;

            var info = GetRodInfo(rod);
            if (info.Kind == RodKind.None)
                return;

            bool isSupport = info.Kind == RodKind.Support;
            if (!isSupport && !__result)
                return;

            var resource = info.Resource;
            var flags = __instance.Metamagic;
            if (ability?.Spellbook == null || ability.SourceItem != null
                || ability.SpellLevel > __instance.MaxSpellLevel
                || ability.Blueprint.Type != AbilityType.Spell
                || ability.MetamagicData?.Has(flags) == true
                || resource == null || ability.Caster?.Resources.HasEnoughResource(resource, 1) != true)
            {
                __result = false;
                return;
            }

            if (isSupport)
            {
                bool listed = __instance.AbilitiesWhiteList.Contains(ability.Blueprint)
                    || (ability.Blueprint.Parent != null
                        && __instance.AbilitiesWhiteList.Contains(ability.Blueprint.Parent));
                __result = listed;
                return;
            }

            if ((ability.Blueprint.AvailableMetamagic & flags) != flags)
            {
                __result = false;
                return;
            }

            if (info.Kind == RodKind.Persistent)
            {
                bool listed = __instance.AbilitiesWhiteList.Contains(ability.Blueprint)
                    || (ability.Blueprint.Parent != null
                        && __instance.AbilitiesWhiteList.Contains(ability.Blueprint.Parent));
                __result = !listed;
            }
            else if (info.Kind == RodKind.UrgashFire)
            {
                __result = (ability.Blueprint.SpellDescriptor & SpellDescriptor.Fire) != 0;
            }
            else if (info.Kind == RodKind.TidesCold)
            {
                __result = (ability.Blueprint.SpellDescriptor & SpellDescriptor.Cold) != 0;
            }
        }
    }
}
