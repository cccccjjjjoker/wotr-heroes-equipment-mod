using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.Utility;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// Harmony patches for:
    /// 1) Archmage's Codex metamagic toggles (Masterpiece mode Empower+Maximize and cast-scoped resistance bypass
    ///    and 1-10th level Quicken mode), plus startup blueprint verification.
    /// 2) Custom weapon ranges (e.g., Unicorn Horn Bow 100 ft).
    /// </summary>
    internal static class MetamagicPatches
    {
        private static ModData _data;
        private static UnityModManager.ModEntry _entry;
        private static readonly HashSet<BlueprintGuid> RegisteredRodAbilityGuids = new HashSet<BlueprintGuid>();
        private static readonly Dictionary<BlueprintActivatableAbility, RodInfo> RodCache =
            new Dictionary<BlueprintActivatableAbility, RodInfo>();

        private readonly struct RodInfo
        {
            public readonly bool IsOurs;
            public readonly bool IsMasterpiece;
            public readonly BlueprintAbilityResource Resource;
            public readonly int MaxSpellLevel;

            public RodInfo(bool isOurs, bool isMasterpiece, BlueprintAbilityResource resource, int maxSpellLevel)
            {
                IsOurs = isOurs;
                IsMasterpiece = isMasterpiece;
                Resource = resource;
                MaxSpellLevel = maxSpellLevel;
            }
        }

        internal static void Init(ModData data, UnityModManager.ModEntry entry)
        {
            _data = data;
            _entry = entry;
            RegisteredRodAbilityGuids.Clear();
            RodCache.Clear();
            EquipmentResourcePatches.Init(data);

            if (data == null)
                return;

            for (int i = 0; i < data.CodexRods.Count; i++)
            {
                if (data.CodexRods[i].RodAbilityGuid != BlueprintGuid.Empty)
                    RegisteredRodAbilityGuids.Add(data.CodexRods[i].RodAbilityGuid);
            }
            if (data.MechanicsByKind.TryGetValue("codex_rod", out var rodMechs))
            {
                for (int i = 0; i < rodMechs.Count; i++)
                {
                    var rg = rodMechs[i].GuidField("rod_ability");
                    if (rg == BlueprintGuid.Empty) rg = rodMechs[i].AbilityGuid;
                    if (rg != BlueprintGuid.Empty)
                        RegisteredRodAbilityGuids.Add(rg);
                }
            }
        }

        internal static void VerifyCodexMasterpieceBlueprints(ModData data, UnityModManager.ModEntry entry)
        {
            if (data == null)
                return;

            for (int i = 0; i < data.CodexRods.Count; i++)
            {
                var rod = data.CodexRods[i];
                if (!string.Equals(rod.Mode, "masterpiece", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (rod.BuffGuid == BlueprintGuid.Empty)
                    continue;

                var buffBp = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(rod.BuffGuid);
                if (buffBp == null)
                {
                    entry?.Logger.Warning("[codex] masterpiece buff blueprint not found: " + rod.BuffGuid);
                    continue;
                }

                var metaComp = buffBp.GetComponent<MetamagicRodMechanics>();
                bool hasMeta = metaComp != null
                    && metaComp.Metamagic == (Metamagic.Empower | Metamagic.Maximize)
                    && metaComp.ForceIgnoreSpellResist
                    && metaComp.MaxSpellLevel == 10;

                bool hasPrimal = false;
                var comps = buffBp.ComponentsArray;
                if (comps != null)
                {
                    for (int c = 0; c < comps.Length; c++)
                    {
                        if (comps[c] is AddMechanicsFeature amf
                            && amf.Feature == AddMechanicsFeature.MechanicsFeatureType.PrimalMagicEssence)
                        {
                            hasPrimal = true;
                            break;
                        }
                    }
                }

                if (hasMeta && !hasPrimal)
                    entry?.Logger.Log($"[codex] verified Masterpiece mode on '{buffBp.name}' (Empower+Maximize and cast-scoped resistance bypass, MaxLevel={metaComp.MaxSpellLevel}).");
                else
                    entry?.Logger.Warning($"[codex] Masterpiece validation warning on '{buffBp.name}': hasMeta={hasMeta}, hasPrimal={hasPrimal}");
            }
        }

        private static RodInfo ResolveRod(BlueprintActivatableAbility rod)
        {
            if (RodCache.TryGetValue(rod, out var cached))
                return cached;

            bool isOurs = RegisteredRodAbilityGuids.Contains(rod.AssetGuid)
                && Registrar.RegisteredModGuids.Contains(rod.AssetGuid);
            bool isMasterpiece = false;
            int maxSpellLevel = 10;
            BlueprintAbilityResource resource = null;
            if (isOurs)
            {
                resource = rod.GetComponent<ActivatableAbilityResourceLogic>()?.RequiredResource;
                foreach (var def in _data.CodexRods)
                {
                    if (def.RodAbilityGuid != rod.AssetGuid)
                        continue;
                    isMasterpiece = string.Equals(def.Mode, "masterpiece", StringComparison.OrdinalIgnoreCase);
                    maxSpellLevel = Math.Max(1, Math.Min(10, def.MaxSpellLevel));
                    if (resource == null && def.ResourceGuid != BlueprintGuid.Empty)
                        resource = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(def.ResourceGuid);
                    break;
                }
                if (!isMasterpiece && rod.name != null)
                    isMasterpiece = rod.name.IndexOf("Masterpiece", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            var info = new RodInfo(isOurs, isMasterpiece, resource, maxSpellLevel);
            if (isOurs)
                RodCache[rod] = info;
            return info;
        }

        [HarmonyPatch(typeof(MetamagicRodMechanics), nameof(MetamagicRodMechanics.IsSuitableAbility), new[] { typeof(AbilityData) })]
        private static class CodexMetamagicRodPatch
        {
            private static void Postfix(MetamagicRodMechanics __instance, AbilityData ability, ref bool __result)
            {
                if (!Main.Enabled || __instance == null || ability == null)
                    return;

                var rod = __instance.RodAbility;
                if (rod == null)
                    return;

                var info = ResolveRod(rod);
                if (!info.IsOurs)
                    return;

                var bp = ability.Blueprint;
                var resource = info.Resource;
                if (bp == null || ability.Spellbook == null || ability.SourceItem != null
                    || ability.SpellLevel < 1 || ability.SpellLevel > info.MaxSpellLevel
                    || bp.Type != AbilityType.Spell || ability.IsChildSpell || ability.StickyTouch != null
                    || resource == null
                    || ability.Caster?.Resources?.HasEnoughResource(resource, 1) != true)
                {
                    __result = false;
                    return;
                }

                // Masterpiece rod (Empower | Maximize + ForceIgnoreSpellResist): allow any 1-10th spell
                // that supports at least one of the rod's metamagics OR checks spell resistance (matches
                // vanilla Grandmaster's Rod behavior where Empower+Maximize+IgnoreSR works smoothly on
                // both damage spells and SR-checked control spells).
                var flags = __instance.Metamagic;
                if (info.IsMasterpiece)
                {
                    bool canMeta = (bp.AvailableMetamagic & flags) != 0;
                    bool canPierceSr = __instance.ForceIgnoreSpellResist && bp.SpellResistance;
                    __result = canMeta || canPierceSr;
                    return;
                }

                // Quicken or single-metamagic rod: require the spell to support that metamagic and not already have it
                bool swiftReady = ability.Caster.Unit.CombatState
                    .HasCooldownForCommand(Kingmaker.UnitLogic.Commands.Base.UnitCommand.CommandType.Swift) == false;
                __result = flags == Metamagic.Quicken && swiftReady
                    && ability.MetamagicData?.Has(flags) != true && (bp.AvailableMetamagic & flags) == flags;
            }
        }

        [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.Cast), new[] { typeof(AbilityExecutionContext) })]
        private static class CodexMasterpieceCastPatch
        {
            private static void Prefix(AbilityData __instance, AbilityExecutionContext context)
            {
                // RuleCastSpell reaches this call after validating the target and checking for cast failure.
                if (!Main.Enabled || context == null || context.IsDuplicateSpellApplied
                    || __instance.Spellbook == null || __instance.SourceItem != null
                    || __instance.IsChildSpell || __instance.StickyTouch != null
                    || !(Rulebook.CurrentContext.CurrentEvent is RuleCastSpell cast)
                    || !cast.Success || cast.IsCutscene || !ReferenceEquals(cast.Context, context)
                    || !ReferenceEquals(cast.Spell, __instance))
                    return;

                var resources = __instance.Caster.Resources;
                foreach (var active in cast.Initiator.ActivatableAbilities)
                {
                    if (!active.IsOn || active.AppliedBuff?.Active != true)
                        continue;
                    var info = ResolveRod(active.Blueprint);
                    if (!info.IsMasterpiece || info.Resource == null)
                        continue;
                    var rod = active.AppliedBuff.Blueprint.GetComponent<MetamagicRodMechanics>();
                    if (rod == null || !rod.ForceIgnoreSpellResist || !rod.IsSuitableAbility(__instance))
                        continue;

                    resources.Spend(info.Resource, 1);
                    context.ForceIgnoreSpellResist = true;
                    if (!resources.HasEnoughResource(info.Resource, 1))
                        active.TurnOffImmediately();
                    return;
                }
            }
        }

        [HarmonyPatch(typeof(MetamagicRodMechanics), nameof(MetamagicRodMechanics.OnEventDidTrigger), new[] { typeof(RuleCastSpell) })]
        private static class CodexMasterpieceNativeSpendPatch
        {
            private static bool Prefix(MetamagicRodMechanics __instance)
            {
                // This mode has already handled the cast and its cost before execution.
                var rod = __instance.RodAbility;
                return !Main.Enabled || rod == null || !ResolveRod(rod).IsMasterpiece;
            }
        }

        [HarmonyPatch(typeof(BlueprintItemWeapon), nameof(BlueprintItemWeapon.AttackRange), MethodType.Getter)]
        private static class ExpansionWeaponRangePatch
        {
            private static void Postfix(BlueprintItemWeapon __instance, ref Feet __result)
            {
                if (!Main.Enabled || _data == null || !Registrar.RegisteredModGuids.Contains(__instance.AssetGuid))
                    return;
                if (_data.WeaponRangesFeet.TryGetValue(__instance.AssetGuid, out int rangeFeet) && rangeFeet > 0)
                    __result = rangeFeet.Feet();
            }
        }
    }
}
