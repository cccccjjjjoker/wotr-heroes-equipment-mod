using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Controllers;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums.Damage;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.Components;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;

namespace HeroesEquipmentExpansion
{
    internal sealed partial class ExpansionMechanics : IUnitLifeStateChanged
    {
        private sealed class FirstHighSpell
        {
            public AbilityExecutionContext Cast;
            public AbilityExecutionContext Delivery;
            public EntityFact Fact;
            public int Penalty;
            public int AcceptedCombatId;
            public bool AcceptedInCombat;
        }

        private static readonly Dictionary<UnitEntityData, FirstHighSpell> FirstHighSpellCtxByCaster =
            new Dictionary<UnitEntityData, FirstHighSpell>();

        private static readonly ConditionalWeakTable<AbilityExecutionContext, FirstHighSpell> AcceptedHighSpells =
            new ConditionalWeakTable<AbilityExecutionContext, FirstHighSpell>();

        private static readonly ConditionalWeakTable<Ability, AbilityExecutionContext> TouchSpellOrigins =
            new ConditionalWeakTable<Ability, AbilityExecutionContext>();

        private static readonly Dictionary<UnitEntityData, (UnitEntityData caster, TimeSpan expires)> PendingTuidhanaKills =
            new Dictionary<UnitEntityData, (UnitEntityData, TimeSpan)>();

        private static bool HasAshAuraProtectionBypass(UnitEntityData attacker, UnitEntityData target)
        {
            if (!Main.Enabled || attacker == null || target == null || !attacker.IsEnemy(target))
                return false;

            foreach (var guid in AshEffectBuffGuids)
            {
                var blueprint = GetBuffBp(guid);
                var ash = blueprint != null ? target.Buffs.GetBuff(blueprint) : null;
                if (ash?.IsActive != true)
                    continue;
                var auraCaster = ash.Context?.MaybeCaster;
                if (auraCaster != null && (auraCaster == attacker || auraCaster.IsAlly(attacker)))
                    return true;
            }
            return false;
        }

        [HarmonyPatch(typeof(UnitPartMirrorImage), nameof(UnitPartMirrorImage.TryAbsorbHit))]
        private static class AshMirrorImagePatch
        {
            private static bool Prefix(ref int __result)
            {
                if (!(Rulebook.CurrentContext?.CurrentEvent is RuleAttackRoll attack)
                    || !HasAshAuraProtectionBypass(attack.Initiator, attack.Target))
                    return true;

                // Zero is the native no-image result. No image is reserved or spent.
                __result = 0;
                return false;
            }
        }

        private static void ApplyAshRoundDamageFlags(RuleCalculateDamage rule)
        {
            var context = rule.ParentRule?.Reason?.Context ?? rule.Reason?.Context;
            if (!(context?.AssociatedBlueprint is BlueprintBuff buff) || !AshEffectBuffGuids.Contains(buff.AssetGuid))
                return;

            foreach (var damage in rule.DamageBundle)
            {
                if (damage is EnergyDamage energy && energy.EnergyType == DamageEnergyType.NegativeEnergy)
                {
                    energy.IgnoreReduction = true;
                    energy.IgnoreImmunities = true;
                }
            }
        }

        private static void TryRewardTuidhanaControlBuff(Buff buff, UnitEntityData caster, UnitEntityData target)
        {
            var spell = buff.Context.SourceAbility;
            if (caster?.IsPlayerFaction != true || caster == target || !buff.IsActive || target.State.IsDead
                || IsEchoContext(buff.Context) || spell?.Type != AbilityType.Spell
                || buff.Context.SavingThrow?.Success == true)
                return;
            if (spell.School != SpellSchool.Necromancy
                && ((spell.SpellDescriptor | buff.Context.SpellDescriptor) & SpellDescriptor.MindAffecting) == 0)
                return;

            if (caster.IsEnemy(target) && !caster.IsAlly(target)
                && buff.Blueprint.GetComponents<AddCondition>().Any(c => IsTuidhanaControl(c.Condition)
                    && target.State.HasCondition(c.Condition)))
            {
                TryRewardTuidhana(caster);
                return;
            }

            // Domination changes the owner's faction before the buff-add event is raised.
            foreach (var component in buff.Components)
            {
                if (component.SourceBlueprintComponent is ChangeFaction
                    && component.TryGetData<ChangeFaction.ComponentData>(out var change)
                    && change.OriginalFaction != null && change.OriginalFaction != target.Faction
                    && (change.OriginalAttackFactions?.Contains(caster.Faction) == true
                        || caster.AttackFactions.Contains(change.OriginalFaction)))
                {
                    TryRewardTuidhana(caster);
                    return;
                }
            }
        }

        private static bool IsTuidhanaControl(UnitCondition condition)
        {
            switch (condition)
            {
                case UnitCondition.Paralyzed:
                case UnitCondition.Staggered:
                case UnitCondition.Petrified:
                case UnitCondition.Dazed:
                case UnitCondition.Slowed:
                case UnitCondition.Entangled:
                case UnitCondition.Frightened:
                case UnitCondition.Prone:
                case UnitCondition.Sleeping:
                case UnitCondition.CantMove:
                case UnitCondition.Stunned:
                case UnitCondition.Helpless:
                case UnitCondition.Confusion:
                case UnitCondition.ForceMove:
                case UnitCondition.CantAct:
                case UnitCondition.AttackNearest:
                case UnitCondition.Unconscious:
                case UnitCondition.CanNotAttack:
                case UnitCondition.MovementBan:
                case UnitCondition.Cowering:
                case UnitCondition.UseAbilityForbidden:
                case UnitCondition.SpellcastingForbidden:
                case UnitCondition.CantUseStandardActions:
                    return true;
                default:
                    return false;
            }
        }

        private static void TryRewardTuidhana(UnitEntityData caster)
        {
            var mechanic = GetBestActiveMech(caster, "necro_control_kill_temp_hp_pierce");
            if (mechanic != null && ConsumePerRoundFlag(caster, "n2_trigger_" + mechanic.Slug))
                ApplyTuidhanaReward(caster, mechanic);
        }

        private static void RecordTuidhanaDamageKill(UnitEntityData caster, UnitEntityData target)
        {
            if (!HasActiveKind(caster, "necro_control_kill_temp_hp_pierce"))
                return;
            if (target.State.IsDead)
                TryRewardTuidhana(caster);
            else
                PendingTuidhanaKills[target] = (caster, Game.Instance.TimeController.GameTime + TimeSpan.FromSeconds(6));
        }

        public void HandleUnitLifeStateChanged(UnitEntityData unit, UnitLifeState previous)
        {
            if (!Main.Enabled || previous == UnitLifeState.Dead || !unit.State.IsDead
                || !PendingTuidhanaKills.TryGetValue(unit, out var kill))
                return;

            PendingTuidhanaKills.Remove(unit);
            if (Game.Instance.TimeController.GameTime <= kill.expires)
                TryRewardTuidhana(kill.caster);
        }

        [HarmonyPatch(typeof(ContextActionKill), nameof(ContextActionKill.RunAction))]
        private static class TuidhanaDirectKillPatch
        {
            private static void Prefix(out (UnitEntityData caster, UnitEntityData target) __state)
            {
                __state = default;
                if (!Main.Enabled)
                    return;
                var data = ContextData<MechanicsContext.Data>.Current;
                var caster = data?.Context?.MaybeCaster;
                var target = data?.CurrentTarget?.Unit;
                if (caster?.IsPlayerFaction == true && target != null && !target.State.IsDead
                    && !target.State.MarkedForDeath && caster.IsEnemy(target) && !caster.IsAlly(target)
                    && !IsEchoContext(data.Context))
                    __state = (caster, target);
            }

            private static void Postfix((UnitEntityData caster, UnitEntityData target) __state)
            {
                if (__state.target?.State.MarkedForDeath == true)
                    RecordTuidhanaDamageKill(__state.caster, __state.target);
            }
        }

        private static void ClaimFirstHighSpell(UnitEntityData caster, FirstHighSpell first)
        {
            bool belongsToCombat = _combatId == first.AcceptedCombatId
                || (!first.AcceptedInCombat && _combatId == first.AcceptedCombatId + 1);
            if (belongsToCombat && (caster.IsInCombat || Game.Instance.Player.IsInCombat)
                && !FirstHighSpellCtxByCaster.ContainsKey(caster))
                FirstHighSpellCtxByCaster.Add(caster, first);
        }

        [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.Cast), new[] { typeof(AbilityExecutionContext) })]
        private static class AcceptedSpellCastPatch
        {
            private static void Postfix(AbilityExecutionContext context, AbilityExecutionProcess __result)
            {
                // The executor has queued the spell after targeting, UMD and failure checks.
                // Its later tick runs delivery and saving throws, including on child contexts.
                if (!Main.Enabled || __result == null || IsEchoContext(context)
                    || !(Rulebook.CurrentContext?.CurrentEvent is RuleCastSpell cast) || !cast.Success
                    || !ReferenceEquals(cast.Context, context) || cast.IsCutscene
                    || cast.Initiator?.IsPlayerFaction != true)
                    return;

                var caster = cast.Initiator;
                if (cast.Spell.StickyTouch != null)
                {
                    var touch = caster.Get<UnitPartTouch>()?.Ability;
                    if (touch != null && TouchSpellOrigins.TryGetValue(touch, out var original))
                    {
                        if (AcceptedHighSpells.TryGetValue(original, out var first))
                        {
                            first.Delivery = context;
                            AcceptedHighSpells.Add(context, first);
                            ClaimFirstHighSpell(caster, first);
                        }
                        context.ForceIgnoreSpellResist |= original.ForceIgnoreSpellResist;
                    }
                    return;
                }

                if (cast.Spell.Blueprint.Type != AbilityType.Spell)
                    return;

                var pierce = FindSpellBuff(caster, "necro_control_kill_temp_hp_pierce");
                if (pierce?.IsActive == true)
                {
                    context.ForceIgnoreSpellResist = true;
                    pierce.Remove();
                }

                if (FirstHighSpellCtxByCaster.ContainsKey(caster))
                    return;
                var mechanic = GetBestActiveMech(caster, "first_high_spell_save_penalty");
                if (mechanic == null || cast.Spell.SpellLevel < mechanic.Int("min_spell_level", 6))
                    return;

                var eligible = new FirstHighSpell
                {
                    Cast = context,
                    Fact = GetUnitFact(caster, mechanic.FeatureGuid),
                    Penalty = Math.Abs(mechanic.Int("save_penalty", 3)),
                    AcceptedCombatId = _combatId,
                    AcceptedInCombat = caster.IsInCombat || Game.Instance.Player.IsInCombat,
                };
                AcceptedHighSpells.Add(context, eligible);
                ClaimFirstHighSpell(caster, eligible);
            }
        }

        [HarmonyPatch(typeof(OffensiveActionsController), nameof(OffensiveActionsController.OnTryToApplyAbilityEffect))]
        private static class OpeningHighSpellPatch
        {
            private static void Postfix(AbilityExecutionContext context, TargetWrapper target)
            {
                // This callback can start combat between an accepted cast and its first save.
                if (Main.Enabled && target?.Unit != null && context?.MaybeCaster != null
                    && AcceptedHighSpells.TryGetValue(context, out var first))
                    ClaimFirstHighSpell(context.MaybeCaster, first);
            }
        }

        [HarmonyPatch(typeof(UnitPartTouch), nameof(UnitPartTouch.Init))]
        private static class TouchSpellOriginPatch
        {
            private static void Postfix(UnitPartTouch __instance, AbilityExecutionContext context)
            {
                if (Main.Enabled && context != null && __instance.Ability != null)
                    TouchSpellOrigins.Add(__instance.Ability, context);
            }
        }

        [ThreadStatic] private static (ContextRankConfig rank, MechanicsContext context, int bonus) _durationRank;

        private static int AddDurationCasterLevel(ContextRankConfig rank, MechanicsContext context, int baseValue)
        {
            return ReferenceEquals(_durationRank.rank, rank) && ReferenceEquals(_durationRank.context, context)
                ? baseValue + _durationRank.bonus : baseValue;
        }

        [HarmonyPatch(typeof(ContextDurationValue), nameof(ContextDurationValue.Calculate))]
        private static class MagisterDurationPatch
        {
            private static readonly AccessTools.FieldRef<ContextRankConfig, ContextRankBaseValueType> RankBase =
                AccessTools.FieldRefAccess<ContextRankConfig, ContextRankBaseValueType>("m_BaseValueType");

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var native = AccessTools.Method(typeof(ContextValueHelper), nameof(ContextValueHelper.CalculateDiceValue));
                var evaluate = AccessTools.DeclaredMethod(typeof(MagisterDurationPatch), nameof(CalculateDurationDiceValue));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(native))
                        instruction.operand = evaluate;
                    yield return instruction;
                }
            }

            private static int CalculateDurationDiceValue(DiceType diceType, ContextValue diceCount, ContextValue flatBonus,
                MechanicsContext context)
            {
                if (Main.Enabled && context?.SourceAbility?.Type == AbilityType.Spell
                    && (!diceCount.IsValueSimple || !flatBonus.IsValueSimple))
                {
                    var mechanic = GetBestActiveMech(context.MaybeCaster, "spell_duration_cl_bonus");
                    int bonus = mechanic?.Int("cl_bonus", 4) ?? 0;
                    if (bonus > 0)
                    {
                        var adjustedShared = new Dictionary<AbilitySharedValue, int?>();
                        diceCount = AdjustDurationValue(diceCount, context, bonus, adjustedShared);
                        flatBonus = AdjustDurationValue(flatBonus, context, bonus, adjustedShared);
                    }
                }
                return ContextValueHelper.CalculateDiceValue(diceType, diceCount, flatBonus, context);
            }

            private static ContextValue AdjustDurationValue(ContextValue value, MechanicsContext context, int bonus,
                Dictionary<AbilitySharedValue, int?> adjustedShared)
            {
                if (value.IsValueRank)
                {
                    var rank = context.AssociatedBlueprint.GetComponents<ContextRankConfig>().LastOrDefault(c => c.Type == value.ValueRank);
                    if (rank == null || RankBase(rank) != ContextRankBaseValueType.CasterLevel)
                        return value;

                    // Reuse native progression, min/max and caster-level caps for this duration operand.
                    var previous = _durationRank;
                    _durationRank = (rank, context, bonus);
                    try
                    {
                        int adjustedRank = rank.GetValue(context);
                        return adjustedRank == context[value.ValueRank] ? value : (ContextValue)adjustedRank;
                    }
                    finally { _durationRank = previous; }
                }

                if (!value.IsValueShared)
                    return value;
                if (adjustedShared.TryGetValue(value.ValueShared, out var cached))
                    return cached.HasValue ? (ContextValue)cached.Value : value;

                // Keep the cached game value while resolving shared references that form a cycle.
                adjustedShared.Add(value.ValueShared, null);
                var shared = context.AssociatedBlueprint.GetComponents<ContextCalculateSharedValue>()
                    .LastOrDefault(c => c.ValueType == value.ValueShared);
                if (shared?.Value == null)
                    return value;

                var formula = shared.Value;
                var dice = AdjustDurationValue(formula.DiceCountValue, context, bonus, adjustedShared);
                var flat = AdjustDurationValue(formula.BonusValue, context, bonus, adjustedShared);
                if (ReferenceEquals(dice, formula.DiceCountValue) && ReferenceEquals(flat, formula.BonusValue))
                    return value;

                int adjusted = (int)(ContextValueHelper.CalculateDiceValue(formula.DiceType, dice, flat, context) * shared.Modifier);
                adjustedShared[value.ValueShared] = adjusted;
                return adjusted;
            }
        }
    }
}
