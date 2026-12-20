using Main = HeroesEquipmentMod.Main;
using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.Utility;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

internal static class MetamagicPatches
{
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

    [HarmonyPatch(typeof(MetamagicRodMechanics), "IsSuitableAbility", new Type[] { typeof(AbilityData) })]
    private static class CodexMetamagicRodPatch
    {
        private static void Postfix(MetamagicRodMechanics __instance, AbilityData ability, ref bool __result)
        {
            if (!Main.Enabled || __instance == null || ability == null)
            {
                return;
            }
            BlueprintActivatableAbility rodAbility = __instance.RodAbility;
            if (rodAbility == null)
            {
                return;
            }
            RodInfo rodInfo = ResolveRod(rodAbility);
            if (!rodInfo.IsOurs)
            {
                return;
            }
            BlueprintAbility blueprint = ability.Blueprint;
            BlueprintAbilityResource resource = rodInfo.Resource;
            int num;
            if (blueprint != null && ability.Spellbook != null && ability.SourceItem == null && ability.SpellLevel >= 1 && ability.SpellLevel <= rodInfo.MaxSpellLevel && blueprint.Type == AbilityType.Spell && !ability.IsChildSpell && !(ability.StickyTouch != null) && resource != null)
            {
                UnitDescriptor caster = ability.Caster;
                if (caster != null && (caster.Resources?.HasEnoughResource(resource, 1)).GetValueOrDefault())
                {
                    Metamagic metamagic = __instance.Metamagic;
                    if (rodInfo.IsMasterpiece)
                    {
                        bool flag = (blueprint.AvailableMetamagic & metamagic) != 0;
                        bool flag2 = __instance.ForceIgnoreSpellResist && blueprint.SpellResistance;
                        __result = flag || flag2;
                        return;
                    }
                    bool flag3 = !ability.Caster.Unit.CombatState.HasCooldownForCommand(UnitCommand.CommandType.Swift);
                    if (metamagic == Metamagic.Quicken && flag3)
                    {
                        MetamagicData metamagicData = ability.MetamagicData;
                        if (metamagicData == null || !metamagicData.Has(metamagic))
                        {
                            num = (((blueprint.AvailableMetamagic & metamagic) == metamagic) ? 1 : 0);
                            goto IL_0153;
                        }
                    }
                    num = 0;
                    goto IL_0153;
                }
            }
            __result = false;
            return;
        IL_0153:
            __result = (byte)num != 0;
        }
    }

    [HarmonyPatch(typeof(AbilityData), "Cast", new Type[] { typeof(AbilityExecutionContext) })]
    private static class CodexMasterpieceCastPatch
    {
        private static void Prefix(AbilityData __instance, AbilityExecutionContext context)
        {
            if (!Main.Enabled || context == null || context.IsDuplicateSpellApplied || __instance.Spellbook == null || __instance.SourceItem != null || __instance.IsChildSpell || __instance.StickyTouch != null || !(Rulebook.CurrentContext.CurrentEvent is RuleCastSpell { Success: not false, IsCutscene: false } ruleCastSpell) || ruleCastSpell.Context != context || (object)ruleCastSpell.Spell != __instance)
            {
                return;
            }
            UnitAbilityResourceCollection resources = __instance.Caster.Resources;
            foreach (ActivatableAbility activatableAbility in ruleCastSpell.Initiator.ActivatableAbilities)
            {
                if (!activatableAbility.IsOn)
                {
                    continue;
                }
                Buff appliedBuff = activatableAbility.AppliedBuff;
                if (appliedBuff == null || !appliedBuff.Active)
                {
                    continue;
                }
                RodInfo rodInfo = ResolveRod(activatableAbility.Blueprint);
                if (!rodInfo.IsMasterpiece || rodInfo.Resource == null)
                {
                    continue;
                }
                MetamagicRodMechanics component = activatableAbility.AppliedBuff.Blueprint.GetComponent<MetamagicRodMechanics>();
                if (component != null && component.ForceIgnoreSpellResist && component.IsSuitableAbility(__instance))
                {
                    resources.Spend(rodInfo.Resource, 1);
                    context.ForceIgnoreSpellResist = true;
                    if (!resources.HasEnoughResource(rodInfo.Resource, 1))
                    {
                        activatableAbility.TurnOffImmediately();
                    }
                    break;
                }
            }
        }
    }

    [HarmonyPatch(typeof(MetamagicRodMechanics), "OnEventDidTrigger", new Type[] { typeof(RuleCastSpell) })]
    private static class CodexMasterpieceNativeSpendPatch
    {
        private static bool Prefix(MetamagicRodMechanics __instance)
        {
            BlueprintActivatableAbility rodAbility = __instance.RodAbility;
            if (Main.Enabled && rodAbility != null)
            {
                return !ResolveRod(rodAbility).IsMasterpiece;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(BlueprintItemWeapon), "AttackRange", MethodType.Getter)]
    private static class ExpansionWeaponRangePatch
    {
        private static void Postfix(BlueprintItemWeapon __instance, ref Feet __result)
        {
            if (Main.Enabled && _data != null && HeroesEquipmentMod.Registrar.AshanGuids.Contains(__instance.AssetGuid) && _data.WeaponRangesFeet.TryGetValue(__instance.AssetGuid, out var value) && value > 0)
            {
                __result = value.Feet();
            }
        }
    }

    private static AshanRules _data;

    private static ModEntry _entry;

    private static readonly HashSet<BlueprintGuid> RegisteredRodAbilityGuids = new HashSet<BlueprintGuid>();

    private static readonly Dictionary<BlueprintActivatableAbility, RodInfo> RodCache = new Dictionary<BlueprintActivatableAbility, RodInfo>();

    internal static void Init(AshanRules data, ModEntry entry)
    {
        _data = data;
        _entry = entry;
        RegisteredRodAbilityGuids.Clear();
        RodCache.Clear();
        EquipmentResourcePatches.Init(data);
        if (data == null)
        {
            return;
        }
        for (int i = 0; i < data.CodexRods.Count; i++)
        {
            if (data.CodexRods[i].RodAbilityGuid != BlueprintGuid.Empty)
            {
                RegisteredRodAbilityGuids.Add(data.CodexRods[i].RodAbilityGuid);
            }
        }
        if (!data.MechanicsByKind.TryGetValue("codex_rod", out var value))
        {
            return;
        }
        for (int j = 0; j < value.Count; j++)
        {
            BlueprintGuid blueprintGuid = value[j].GuidField("rod_ability");
            if (blueprintGuid == BlueprintGuid.Empty)
            {
                blueprintGuid = value[j].AbilityGuid;
            }
            if (blueprintGuid != BlueprintGuid.Empty)
            {
                RegisteredRodAbilityGuids.Add(blueprintGuid);
            }
        }
    }

    internal static void VerifyCodexMasterpieceBlueprints(AshanRules data, ModEntry entry)
    {
        if (data == null)
        {
            return;
        }
        for (int i = 0; i < data.CodexRods.Count; i++)
        {
            CodexRodDef codexRodDef = data.CodexRods[i];
            if (!string.Equals(codexRodDef.Mode, "masterpiece", StringComparison.OrdinalIgnoreCase) || codexRodDef.BuffGuid == BlueprintGuid.Empty)
            {
                continue;
            }
            BlueprintBuff blueprintBuff = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(codexRodDef.BuffGuid);
            if (blueprintBuff == null)
            {
                if (entry != null)
                {
                    ModLogger logger = entry.Logger;
                    BlueprintGuid buffGuid = codexRodDef.BuffGuid;
                    logger.Warning("[codex] masterpiece buff blueprint not found: " + buffGuid.ToString());
                }
                continue;
            }
            MetamagicRodMechanics component = blueprintBuff.GetComponent<MetamagicRodMechanics>();
            bool flag = component != null && component.Metamagic == (Metamagic.Empower | Metamagic.Maximize) && component.ForceIgnoreSpellResist && component.MaxSpellLevel == 10;
            bool flag2 = false;
            BlueprintComponent[] componentsArray = blueprintBuff.ComponentsArray;
            if (componentsArray != null)
            {
                for (int j = 0; j < componentsArray.Length; j++)
                {
                    if (componentsArray[j] is AddMechanicsFeature { Feature: AddMechanicsFeature.MechanicsFeatureType.PrimalMagicEssence })
                    {
                        flag2 = true;
                        break;
                    }
                }
            }
            if (flag && !flag2)
            {
                if (entry != null)
                {
                    entry.Logger.Log($"[codex] verified Masterpiece mode on '{blueprintBuff.name}' (Empower+Maximize and cast-scoped resistance bypass, MaxLevel={component.MaxSpellLevel}).");
                }
            }
            else if (entry != null)
            {
                entry.Logger.Warning($"[codex] Masterpiece validation warning on '{blueprintBuff.name}': hasMeta={flag}, hasPrimal={flag2}");
            }
        }
    }

    private static RodInfo ResolveRod(BlueprintActivatableAbility rod)
    {
        if (RodCache.TryGetValue(rod, out var value))
        {
            return value;
        }
        bool flag = RegisteredRodAbilityGuids.Contains(rod.AssetGuid) && HeroesEquipmentMod.Registrar.AshanGuids.Contains(rod.AssetGuid);
        bool flag2 = false;
        int maxSpellLevel = 10;
        BlueprintAbilityResource blueprintAbilityResource = null;
        if (flag)
        {
            blueprintAbilityResource = rod.GetComponent<ActivatableAbilityResourceLogic>()?.RequiredResource;
            foreach (CodexRodDef codexRod in _data.CodexRods)
            {
                if (!(codexRod.RodAbilityGuid != rod.AssetGuid))
                {
                    flag2 = string.Equals(codexRod.Mode, "masterpiece", StringComparison.OrdinalIgnoreCase);
                    maxSpellLevel = Math.Max(1, Math.Min(10, codexRod.MaxSpellLevel));
                    if (blueprintAbilityResource == null && codexRod.ResourceGuid != BlueprintGuid.Empty)
                    {
                        blueprintAbilityResource = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(codexRod.ResourceGuid);
                    }
                    break;
                }
            }
            if (!flag2 && rod.name != null)
            {
                flag2 = rod.name.IndexOf("Masterpiece", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        RodInfo rodInfo = new RodInfo(flag, flag2, blueprintAbilityResource, maxSpellLevel);
        if (flag)
        {
            RodCache[rod] = rodInfo;
        }
        return rodInfo;
    }
}
