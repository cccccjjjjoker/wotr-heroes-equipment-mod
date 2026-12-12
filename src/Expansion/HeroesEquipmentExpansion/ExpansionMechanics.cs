using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items.Equipment;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Controllers;
using Kingmaker.Designers;
using Kingmaker.ElementsSystem;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.Items;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.UnitLogic.Mechanics.Components;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using TurnBased.Controllers;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

internal sealed class ExpansionMechanics : IUnitLifeStateChanged, IGlobalSubscriber, ISubscriber, IGlobalRulebookHandler<RuleCalculateAbilityParams>, IRulebookHandler<RuleCalculateAbilityParams>, IGlobalRulebookSubscriber, IGlobalRulebookHandler<RuleRollD20>, IRulebookHandler<RuleRollD20>, IGlobalRulebookHandler<RuleSpellResistanceCheck>, IRulebookHandler<RuleSpellResistanceCheck>, IGlobalRulebookHandler<RuleSavingThrow>, IRulebookHandler<RuleSavingThrow>, IGlobalRulebookHandler<RuleCastSpell>, IRulebookHandler<RuleCastSpell>, IGlobalRulebookHandler<RuleCalculateAttacksCount>, IRulebookHandler<RuleCalculateAttacksCount>, IGlobalRulebookHandler<RuleCalculateAttackBonus>, IRulebookHandler<RuleCalculateAttackBonus>, IGlobalRulebookHandler<RuleCalculateWeaponStats>, IRulebookHandler<RuleCalculateWeaponStats>, IGlobalRulebookHandler<RuleAttackWithWeapon>, IRulebookHandler<RuleAttackWithWeapon>, IGlobalRulebookHandler<RuleCalculateAC>, IRulebookHandler<RuleCalculateAC>, IGlobalRulebookHandler<RuleAttackRoll>, IRulebookHandler<RuleAttackRoll>, IGlobalRulebookHandler<RulePrepareDamage>, IRulebookHandler<RulePrepareDamage>, IGlobalRulebookHandler<RuleCalculateDamage>, IRulebookHandler<RuleCalculateDamage>, IGlobalRulebookHandler<RuleDealDamage>, IRulebookHandler<RuleDealDamage>, IGlobalRulebookHandler<RuleHealDamage>, IRulebookHandler<RuleHealDamage>, IUnitBuffHandler, IPartyCombatHandler, ITurnBasedModeHandler, IUnitRestHandler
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

    [HarmonyPatch(typeof(UnitPartMirrorImage), "TryAbsorbHit")]
    private static class AshMirrorImagePatch
    {
        private static bool Prefix(ref int __result)
        {
            if (!(Rulebook.CurrentContext?.CurrentEvent is RuleAttackRoll ruleAttackRoll) || !HasAshAuraProtectionBypass(ruleAttackRoll.Initiator, ruleAttackRoll.Target))
            {
                return true;
            }
            __result = 0;
            return false;
        }
    }

    [HarmonyPatch(typeof(ContextActionKill), "RunAction")]
    private static class TuidhanaDirectKillPatch
    {
        private static void Prefix(out (UnitEntityData caster, UnitEntityData target) __state)
        {
            __state = default((UnitEntityData, UnitEntityData));
            if (Main.Enabled)
            {
                MechanicsContext.Data current = ContextData<MechanicsContext.Data>.Current;
                UnitEntityData unitEntityData = current?.Context?.MaybeCaster;
                UnitEntityData unitEntityData2 = current?.CurrentTarget?.Unit;
                if ((object)unitEntityData != null && unitEntityData.IsPlayerFaction && unitEntityData2 != null && !unitEntityData2.State.IsDead && !unitEntityData2.State.MarkedForDeath && unitEntityData.IsEnemy(unitEntityData2) && !unitEntityData.IsAlly(unitEntityData2) && !IsEchoContext(current.Context))
                {
                    __state = (caster: unitEntityData, target: unitEntityData2);
                }
            }
        }

        private static void Postfix((UnitEntityData caster, UnitEntityData target) __state)
        {
            UnitEntityData item = __state.target;
            if ((object)item != null && item.State.MarkedForDeath)
            {
                RecordTuidhanaDamageKill(__state.caster, __state.target);
            }
        }
    }

    [HarmonyPatch(typeof(AbilityData), "Cast", new Type[] { typeof(AbilityExecutionContext) })]
    private static class AcceptedSpellCastPatch
    {
        private static void Postfix(AbilityExecutionContext context, AbilityExecutionProcess __result)
        {
            if (!Main.Enabled || __result == null || IsEchoContext(context) || !(Rulebook.CurrentContext?.CurrentEvent is RuleCastSpell { Success: not false } ruleCastSpell) || ruleCastSpell.Context != context || ruleCastSpell.IsCutscene)
            {
                return;
            }
            UnitEntityData initiator = ruleCastSpell.Initiator;
            if ((object)initiator == null || !initiator.IsPlayerFaction)
            {
                return;
            }
            AbilityData spell = ruleCastSpell.Spell;
            BlueprintItemEquipmentUsable sourceItemUsableBlueprint = (spell.StickyTouch ?? spell).SourceItemUsableBlueprint;
            if (sourceItemUsableBlueprint != null && sourceItemUsableBlueprint.Type == UsableItemType.Scroll)
            {
                return;
            }
            UnitEntityData initiator2 = ruleCastSpell.Initiator;
            if (spell.StickyTouch != null)
            {
                Ability ability = initiator2.Get<UnitPartTouch>()?.Ability;
                if (ability != null && TouchSpellOrigins.TryGetValue(ability, out var value))
                {
                    if (AcceptedHighSpells.TryGetValue(value, out var value2))
                    {
                        value2.Delivery = context;
                        AcceptedHighSpells.Add(context, value2);
                        ClaimFirstHighSpell(initiator2, value2);
                    }
                    context.ForceIgnoreSpellResist |= value.ForceIgnoreSpellResist;
                }
            }
            else
            {
                if (spell.Blueprint.Type != 0)
                {
                    return;
                }
                Buff buff = FindSpellBuff(initiator2, "necro_control_kill_temp_hp_pierce");
                if (buff != null && buff.IsActive)
                {
                    context.ForceIgnoreSpellResist = true;
                    buff.Remove();
                }
                if (!FirstHighSpellCtxByCaster.ContainsKey(initiator2))
                {
                    MechanicDef bestActiveMech = GetBestActiveMech(initiator2, "first_high_spell_save_penalty");
                    if (bestActiveMech != null && spell.SpellLevel >= bestActiveMech.Int("min_spell_level", 6))
                    {
                        FirstHighSpell firstHighSpell = new FirstHighSpell
                        {
                            Cast = context,
                            Fact = GetUnitFact(initiator2, bestActiveMech.FeatureGuid),
                            Penalty = Math.Abs(bestActiveMech.Int("save_penalty", 3)),
                            AcceptedCombatId = _combatId,
                            AcceptedInCombat = (initiator2.IsInCombat || Game.Instance.Player.IsInCombat)
                        };
                        AcceptedHighSpells.Add(context, firstHighSpell);
                        ClaimFirstHighSpell(initiator2, firstHighSpell);
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(OffensiveActionsController), "OnTryToApplyAbilityEffect")]
    private static class OpeningHighSpellPatch
    {
        private static void Postfix(AbilityExecutionContext context, TargetWrapper target)
        {
            if (Main.Enabled && target?.Unit != null && context?.MaybeCaster != null && AcceptedHighSpells.TryGetValue(context, out var value))
            {
                ClaimFirstHighSpell(context.MaybeCaster, value);
            }
        }
    }

    [HarmonyPatch(typeof(UnitPartTouch), "Init")]
    private static class TouchSpellOriginPatch
    {
        private static void Postfix(UnitPartTouch __instance, AbilityData source, AbilityExecutionContext context)
        {
            Ability ability = __instance.Ability;
            if (ability != null)
            {
                TouchSpellOrigins.Remove(ability);
                if (Main.Enabled && context != null && ((object)source == null || (source.SourceItemUsableBlueprint?.Type).GetValueOrDefault() != UsableItemType.Scroll) && (context.ForceIgnoreSpellResist || AcceptedHighSpells.TryGetValue(context, out var _)))
                {
                    TouchSpellOrigins.Add(ability, context);
                }
            }
        }
    }

    [HarmonyPatch(typeof(ContextDurationValue), "Calculate")]
    private static class MagisterDurationPatch
    {
        [CompilerGenerated]
        private sealed class _003CTranspiler_003Ed__1 : IEnumerable<CodeInstruction>, IEnumerable, IEnumerator<CodeInstruction>, IDisposable, IEnumerator
        {
            private int _003C_003E1__state;

            private CodeInstruction _003C_003E2__current;

            private int _003C_003El__initialThreadId;

            private IEnumerable<CodeInstruction> instructions;

            public IEnumerable<CodeInstruction> _003C_003E3__instructions;

            private MethodInfo _003Cnative_003E5__2;

            private MethodInfo _003Cevaluate_003E5__3;

            private IEnumerator<CodeInstruction> _003C_003E7__wrap3;

            CodeInstruction IEnumerator<CodeInstruction>.Current
            {
                [DebuggerHidden]
                get
                {
                    return _003C_003E2__current;
                }
            }

            object IEnumerator.Current
            {
                [DebuggerHidden]
                get
                {
                    return _003C_003E2__current;
                }
            }

            [DebuggerHidden]
            public _003CTranspiler_003Ed__1(int _003C_003E1__state)
            {
                this._003C_003E1__state = _003C_003E1__state;
                _003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
            }

            [DebuggerHidden]
            void IDisposable.Dispose()
            {
                int num = _003C_003E1__state;
                if (num == -3 || num == 1)
                {
                    try
                    {
                    }
                    finally
                    {
                        _003C_003Em__Finally1();
                    }
                }
                _003Cnative_003E5__2 = null;
                _003Cevaluate_003E5__3 = null;
                _003C_003E7__wrap3 = null;
                _003C_003E1__state = -2;
            }

            private bool MoveNext()
            {
                try
                {
                    switch (_003C_003E1__state)
                    {
                        default:
                            return false;
                        case 0:
                            _003C_003E1__state = -1;
                            _003Cnative_003E5__2 = AccessTools.Method(typeof(ContextValueHelper), "CalculateDiceValue");
                            _003Cevaluate_003E5__3 = AccessTools.DeclaredMethod(typeof(MagisterDurationPatch), "CalculateDurationDiceValue");
                            _003C_003E7__wrap3 = instructions.GetEnumerator();
                            _003C_003E1__state = -3;
                            break;
                        case 1:
                            _003C_003E1__state = -3;
                            break;
                    }
                    if (_003C_003E7__wrap3.MoveNext())
                    {
                        CodeInstruction current = _003C_003E7__wrap3.Current;
                        if (current.Calls(_003Cnative_003E5__2))
                        {
                            current.operand = _003Cevaluate_003E5__3;
                        }
                        _003C_003E2__current = current;
                        _003C_003E1__state = 1;
                        return true;
                    }
                    _003C_003Em__Finally1();
                    _003C_003E7__wrap3 = null;
                    return false;
                }
                catch
                {
                    //try-fault
                    ((IDisposable)this).Dispose();
                    throw;
                }
            }

            bool IEnumerator.MoveNext()
            {
                //ILSpy generated this explicit interface implementation from .override directive in MoveNext
                return this.MoveNext();
            }

            private void _003C_003Em__Finally1()
            {
                _003C_003E1__state = -1;
                if (_003C_003E7__wrap3 != null)
                {
                    _003C_003E7__wrap3.Dispose();
                }
            }

            [DebuggerHidden]
            void IEnumerator.Reset()
            {
                throw new NotSupportedException();
            }

            [DebuggerHidden]
            IEnumerator<CodeInstruction> IEnumerable<CodeInstruction>.GetEnumerator()
            {
                _003CTranspiler_003Ed__1 _003CTranspiler_003Ed__;
                if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
                {
                    _003C_003E1__state = 0;
                    _003CTranspiler_003Ed__ = this;
                }
                else
                {
                    _003CTranspiler_003Ed__ = new _003CTranspiler_003Ed__1(0);
                }
                _003CTranspiler_003Ed__.instructions = _003C_003E3__instructions;
                return _003CTranspiler_003Ed__;
            }

            [DebuggerHidden]
            IEnumerator IEnumerable.GetEnumerator()
            {
                return ((IEnumerable<CodeInstruction>)this).GetEnumerator();
            }
        }

        private static readonly AccessTools.FieldRef<ContextRankConfig, ContextRankBaseValueType> RankBase = AccessTools.FieldRefAccess<ContextRankConfig, ContextRankBaseValueType>("m_BaseValueType");

        [IteratorStateMachine(typeof(_003CTranspiler_003Ed__1))]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            //yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
            return new _003CTranspiler_003Ed__1(-2)
            {
                _003C_003E3__instructions = instructions
            };
        }

        private static int CalculateDurationDiceValue(DiceType diceType, ContextValue diceCount, ContextValue flatBonus, MechanicsContext context)
        {
            if (Main.Enabled && context != null && context.SourceAbility?.Type == AbilityType.Spell && (!diceCount.IsValueSimple || !flatBonus.IsValueSimple))
            {
                int num = GetBestActiveMech(context.MaybeCaster, "spell_duration_cl_bonus")?.Int("cl_bonus", 4) ?? 0;
                if (num > 0)
                {
                    Dictionary<AbilitySharedValue, int?> adjustedShared = new Dictionary<AbilitySharedValue, int?>();
                    diceCount = AdjustDurationValue(diceCount, context, num, adjustedShared);
                    flatBonus = AdjustDurationValue(flatBonus, context, num, adjustedShared);
                }
            }
            return ContextValueHelper.CalculateDiceValue(diceType, diceCount, flatBonus, context);
        }

        private static ContextValue AdjustDurationValue(ContextValue value, MechanicsContext context, int bonus, Dictionary<AbilitySharedValue, int?> adjustedShared)
        {
            if (value.IsValueRank)
            {
                ContextRankConfig contextRankConfig = context.AssociatedBlueprint.GetComponents<ContextRankConfig>().LastOrDefault((ContextRankConfig c) => c.Type == value.ValueRank);
                if (contextRankConfig == null || RankBase(contextRankConfig) != 0)
                {
                    return value;
                }
                (ContextRankConfig, MechanicsContext, int) durationRank = _durationRank;
                _durationRank = (rank: contextRankConfig, context: context, bonus: bonus);
                try
                {
                    int value2 = contextRankConfig.GetValue(context);
                    return (value2 == context[value.ValueRank]) ? value : ((ContextValue)value2);
                }
                finally
                {
                    _durationRank = durationRank;
                }
            }
            if (!value.IsValueShared)
            {
                return value;
            }
            if (adjustedShared.TryGetValue(value.ValueShared, out var value3))
            {
                if (!value3.HasValue)
                {
                    return value;
                }
                return value3.Value;
            }
            adjustedShared.Add(value.ValueShared, null);
            ContextCalculateSharedValue contextCalculateSharedValue = context.AssociatedBlueprint.GetComponents<ContextCalculateSharedValue>().LastOrDefault((ContextCalculateSharedValue c) => c.ValueType == value.ValueShared);
            if (contextCalculateSharedValue?.Value == null)
            {
                return value;
            }
            ContextDiceValue value4 = contextCalculateSharedValue.Value;
            ContextValue contextValue = AdjustDurationValue(value4.DiceCountValue, context, bonus, adjustedShared);
            ContextValue contextValue2 = AdjustDurationValue(value4.BonusValue, context, bonus, adjustedShared);
            if (contextValue == value4.DiceCountValue && contextValue2 == value4.BonusValue)
            {
                return value;
            }
            int num = (int)((double)ContextValueHelper.CalculateDiceValue(value4.DiceType, contextValue, contextValue2, context) * contextCalculateSharedValue.Modifier);
            adjustedShared[value.ValueShared] = num;
            return num;
        }
    }

    private sealed class UnitMechCache
    {
        public readonly Dictionary<string, MechanicDef> BestByKind = new Dictionary<string, MechanicDef>(StringComparer.Ordinal);

        public readonly Dictionary<string, List<MechanicDef>> ActiveByKind = new Dictionary<string, List<MechanicDef>>(StringComparer.Ordinal);

        public readonly Dictionary<BlueprintGuid, EntityFact> FactByGuid = new Dictionary<BlueprintGuid, EntityFact>();

        public bool Dirty = true;

        public void Clear()
        {
            BestByKind.Clear();
            foreach (KeyValuePair<string, List<MechanicDef>> item in ActiveByKind)
            {
                item.Value.Clear();
            }
            FactByGuid.Clear();
            Dirty = true;
        }
    }

    private sealed class PartyAuraIndex
    {
        public bool Dirty = true;

        public bool HasAnyPartyBreathOfLife;

        public bool HasAnyRound1Invis;

        public void Reset()
        {
            HasAnyPartyBreathOfLife = false;
            HasAnyRound1Invis = false;
        }
    }

    private sealed class TrackedModifier
    {
        public ModifiableValue Stat;

        public ModifiableValue.Modifier Mod;

        public DateTime? ExpireGameTime;

        public string Tag;
    }

    private sealed class DamageOutcome
    {
        public int HPBefore;

        public bool WasDoomed;

        public MechanicDef Rescue;

        public UnitEntityData Saviour;
    }

    [HarmonyPatch(typeof(ModifiableValue), "PersistentModifierList", MethodType.Getter)]
    private static class RuntimeModifierSavePatch
    {
        private static void Postfix(List<ModifiableValue.Modifier> __result)
        {
            __result?.RemoveAll((ModifiableValue.Modifier m) => m != null && (m.SourceComponent?.StartsWith("HeroesEquipmentExpansion.runtime.", StringComparison.Ordinal)).GetValueOrDefault());
        }
    }

    [HarmonyPatch(typeof(RuleAttackWithWeaponResolve), "OnTrigger", new Type[] { typeof(RulebookEventContext) })]
    private static class RiposteResolvePatch
    {
        private static void Postfix(RuleAttackWithWeaponResolve __instance)
        {
            RuleAttackWithWeapon ruleAttackWithWeapon = __instance.AttackRoll?.RuleAttackWithWeapon;
            if (ruleAttackWithWeapon == null || !PendingRipostes.TryGetValue(ruleAttackWithWeapon, out (UnitEntityData, MechanicDef) value))
            {
                return;
            }
            PendingRipostes.Remove(ruleAttackWithWeapon);
            UnitEntityData item = value.Item1;
            UnitEntityData initiator = __instance.Initiator;
            if (Main.Enabled && __instance.AttackRoll.IsHit && !_inExtraAttack && item.State.IsConscious && (object)initiator != null && !initiator.State.IsDead && item.IsEnemy(initiator))
            {
                ItemEntityWeapon itemEntityWeapon = item.Body?.PrimaryHand?.MaybeWeapon;
                if (itemEntityWeapon != null && (itemEntityWeapon.Blueprint?.IsMelee).GetValueOrDefault() && initiator.IsUnitInRange(item.Position, item.Descriptor.GetWeaponRange(itemEntityWeapon.Blueprint).Meters + item.Corpulence) && (!value.Item2.Bool("per_round") || ConsumePerRoundFlag(item, "riposte")))
                {
                    TriggerFreeExtraAttack(item, initiator, itemEntityWeapon);
                }
            }
        }
    }

    [HarmonyPatch(typeof(RuleDealDamage), "OnTrigger", new Type[] { typeof(RulebookEventContext) })]
    private static class DamageCommitPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            MethodInfo setter = AccessTools.PropertySetter(typeof(UnitEntityData), "Damage");
            CodeInstruction[] array = list.Where((CodeInstruction op) => op.Calls(setter)).ToArray();
            if (array.Length != 1)
            {
                ModEntry entry = _entry;
                if (entry != null)
                {
                    ModLogger logger = entry.Logger;
                    if (logger != null)
                    {
                        logger.Error("Damage commit hook could not resolve the native HP write.");
                    }
                }
                return list;
            }
            CodeInstruction codeInstruction = array[0];
            int index = list.IndexOf(codeInstruction);
            CodeInstruction codeInstruction2 = new CodeInstruction(OpCodes.Ldarg_0);
            codeInstruction2.labels.AddRange(codeInstruction.labels);
            codeInstruction.labels.Clear();
            list.Insert(index, codeInstruction2);
            codeInstruction.opcode = OpCodes.Call;
            codeInstruction.operand = AccessTools.DeclaredMethod(typeof(DamageCommitPatch), "CommitDamage");
            return list;
        }

        private static void CommitDamage(UnitEntityData target, int damage, RuleDealDamage rule)
        {
            if (!Main.Enabled || damage <= target.Damage)
            {
                target.Damage = damage;
                return;
            }
            UnitState state = target.State;
            DamageOutcome damageOutcome = null;
            if (!state.IsDead && (target.IsPlayerFaction || rule.Initiator.IsPlayerFaction))
            {
                damageOutcome = DamageOutcomes.GetOrCreateValue(rule);
                damageOutcome.HPBefore = target.HPLeft;
                damageOutcome.WasDoomed = WouldDieFromDamage(target, target.Damage);
            }
            if (damageOutcome == null || !target.IsPlayerFaction || damage < target.MaxHP || state.ForceKill)
            {
                target.Damage = damage;
                return;
            }
            TimeSpan timeSpan = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
            if (LastStandActiveUntil.TryGetValue(target, out var value) && timeSpan < value)
            {
                target.Damage = Math.Max(0, target.MaxHP - 1);
                return;
            }
            MechanicDef bestActiveMech = GetBestActiveMech(target, "last_stand_guard");
            (UnitEntityData, string) key = (target, "dragon_last_stand");
            if (bestActiveMech != null && !PerCombatCounts.ContainsKey(key))
            {
                PerCombatCounts[key] = 1;
                LastStandActiveUntil[target] = timeSpan + new Rounds(Math.Max(1, bestActiveMech.Int("rounds", 1))).Seconds;
                damageOutcome.Rescue = bestActiveMech;
                damageOutcome.Saviour = target;
            }
            else if (WouldDieFromDamage(target, damage) && EnsurePartyAuras().HasAnyPartyBreathOfLife && !PerCombatCounts.ContainsKey((null, "party_bol")))
            {
                List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
                if (list != null)
                {
                    foreach (UnitEntityData item in list)
                    {
                        if (item?.State != null && !item.State.IsDead)
                        {
                            MechanicDef bestActiveMech2 = GetBestActiveMech(item, "party_death_breath_of_life");
                            int num = bestActiveMech2?.Int("radius") ?? 0;
                            if (bestActiveMech2 != null && (num <= 0 || !(item.DistanceTo(target.Position) > num.Feet().Meters)))
                            {
                                PerCombatCounts[(null, "party_bol")] = 1;
                                damageOutcome.Rescue = bestActiveMech2;
                                damageOutcome.Saviour = item;
                                break;
                            }
                        }
                    }
                }
            }
            if (damageOutcome.Rescue == null && damageOutcome.HPBefore > 0 && WouldDieFromDamage(target, damage))
            {
                MechanicDef bestActiveMech3 = GetBestActiveMech(target, "low_hp_heal_wave");
                if (bestActiveMech3 != null && !PerCombatCounts.ContainsKey((target, "low_hp_heal")))
                {
                    PerCombatCounts[(target, "low_hp_heal")] = 1;
                    damageOutcome.Rescue = bestActiveMech3;
                    damageOutcome.Saviour = target;
                }
            }
            target.Damage = ((damageOutcome.Rescue != null) ? Math.Max(0, target.MaxHP - 1) : damage);
        }
    }

    [HarmonyPatch(typeof(AbilityData), "ProvokeAttackOfOpportunity", MethodType.Getter)]
    private static class SafeCastingPatch
    {
        private static void Postfix(AbilityData __instance, ref bool __result)
        {
            if ((Main.Enabled & __result) && HasActiveKind(__instance.Caster?.Unit, "cast_no_interrupt"))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(RuleSavingThrow), "OnTrigger", new Type[] { typeof(RulebookEventContext) })]
    private static class EquippedEvasionPatch
    {
        private static void Prefix(RuleSavingThrow __instance)
        {
            if (Main.Enabled && __instance.StatType == StatType.SaveReflex && !__instance.ImprovedEvasion && HasActiveKind(__instance.Initiator, "reflex_evasion_upgrade"))
            {
                if (__instance.Evasion)
                {
                    __instance.ImprovedEvasion = true;
                }
                else
                {
                    __instance.Evasion = true;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Feature), "GetRank", new Type[] { })]
    private static class EquippedWeaponTrainingPatch
    {
        private static void Postfix(Feature __instance, ref int __result)
        {
            if (Main.Enabled && __result > 0 && Enumerable.Contains(__instance.Blueprint.Groups, FeatureGroup.WeaponTraining))
            {
                MechanicDef bestActiveMech = GetBestActiveMech(__instance.Owner?.Unit, "non_fighter_weapon_fallback");
                if (bestActiveMech != null)
                {
                    __result += bestActiveMech.Int("weapon_training_bonus", 2);
                }
            }
        }
    }

    [HarmonyPatch(typeof(ContextRankConfig), "GetBaseValue")]
    private static class GuardiansHelmClassLevelPatch
    {
        private static void Postfix(ContextRankConfig __instance, MechanicsContext context, ref int __result)
        {
            __result = AddDurationCasterLevel(__instance, context, __result);
            if (!Main.Enabled || __instance == null || context?.MaybeCaster == null || __result <= 0 || !__instance.IsBasedOnClassLevel)
            {
                return;
            }
            UnitEntityData maybeCaster = context.MaybeCaster;
            if (!maybeCaster.IsPlayerFaction)
            {
                return;
            }
            MechanicDef bestActiveMech = GetBestActiveMech(maybeCaster, "class_ability_level_bonus");
            if (bestActiveMech == null)
            {
                return;
            }
            BlueprintAbility sourceAbility = context.SourceAbility;
            if (sourceAbility != null)
            {
                bool flag = (sourceAbility.SpellDescriptor & (SpellDescriptor.ChannelPositiveHeal | SpellDescriptor.ChannelNegativeHeal | SpellDescriptor.ChannelPositiveHarm | SpellDescriptor.ChannelNegativeHarm)) != 0;
                if (!flag)
                {
                    string text = sourceAbility.name ?? "";
                    flag = text.IndexOf("LayOnHands", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("SmiteEvil", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Channel", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                if (flag)
                {
                    __result += bestActiveMech.Int("bonus", 4);
                }
            }
        }
    }

    private static readonly Dictionary<UnitEntityData, FirstHighSpell> FirstHighSpellCtxByCaster = new Dictionary<UnitEntityData, FirstHighSpell>();

    private static readonly ConditionalWeakTable<AbilityExecutionContext, FirstHighSpell> AcceptedHighSpells = new ConditionalWeakTable<AbilityExecutionContext, FirstHighSpell>();

    private static readonly ConditionalWeakTable<Ability, AbilityExecutionContext> TouchSpellOrigins = new ConditionalWeakTable<Ability, AbilityExecutionContext>();

    private static readonly Dictionary<UnitEntityData, (UnitEntityData caster, TimeSpan expires)> PendingTuidhanaKills = new Dictionary<UnitEntityData, (UnitEntityData, TimeSpan)>();

    [ThreadStatic]
    private static (ContextRankConfig rank, MechanicsContext context, int bonus) _durationRank;

    private static ExpansionMechanics _instance;

    private static ModData _data;

    private static ModEntry _entry;

    private static bool _subscribed;

    private static readonly BlueprintGuid AlignmentEvilFactGuid = BlueprintGuid.Parse("1f0ca3b59c9f4408b06236e2f90e8e9d");

    private static readonly BlueprintGuid UndeadTypeGuid = BlueprintGuid.Parse("734a29b693e9ec346ba2951b27987e33");

    private static readonly BlueprintGuid WeaponTrainingFactGuid = BlueprintGuid.Parse("e26c4738126f772409f4e9214017309e");

    private static readonly Dictionary<BlueprintGuid, BlueprintUnitFact> FactCache = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private static readonly Dictionary<BlueprintGuid, BlueprintBuff> BuffCache = new Dictionary<BlueprintGuid, BlueprintBuff>();

    private static readonly Dictionary<BlueprintGuid, BlueprintAbility> AbilityCache = new Dictionary<BlueprintGuid, BlueprintAbility>();

    private static readonly Dictionary<BlueprintGuid, BlueprintAbilityResource> ResourceCache = new Dictionary<BlueprintGuid, BlueprintAbilityResource>();

    private static readonly List<BlueprintGuid> AllPerCombatResourceGuids = new List<BlueprintGuid>();

    private static readonly List<BlueprintGuid> AllCooldownBuffGuids = new List<BlueprintGuid>();

    private static readonly HashSet<BlueprintGuid> AshEffectBuffGuids = new HashSet<BlueprintGuid>();

    private static readonly Dictionary<BlueprintGuid, MechanicDef> HolyAuraByBuffGuid = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<BlueprintGuid, MechanicDef> CustomActiveByAbilityGuid = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<BlueprintGuid, MechanicDef> ManaRecallByAbilityGuid = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<UnitEntityData, UnitMechCache> UnitCaches = new Dictionary<UnitEntityData, UnitMechCache>();

    private static readonly PartyAuraIndex PartyAuras = new PartyAuraIndex();

    private static readonly List<MechanicDef> EmptyMechList = new List<MechanicDef>(0);

    private static readonly List<UnitEntityData> StaleUnitsBuffer = new List<UnitEntityData>();

    private static int _combatId = 1;

    private static int _tbmRound;

    private static TimeSpan _combatStartTime;

    private static bool _inExtraAttack;

    private static bool _inExtraDamage;

    private static bool _inAutoSpell;

    private static readonly Dictionary<UnitEntityData, int> RoundTracker = new Dictionary<UnitEntityData, int>();

    private static readonly HashSet<(UnitEntityData unit, string key)> PerRoundFlags = new HashSet<(UnitEntityData, string)>();

    private static readonly Dictionary<(UnitEntityData unit, string key), int> PerCombatCounts = new Dictionary<(UnitEntityData, string), int>();

    private static readonly Dictionary<(UnitEntityData unit, string key), int> DailyCounts = new Dictionary<(UnitEntityData, string), int>();

    private const string ModifierSourcePrefix = "HeroesEquipmentExpansion.runtime.";

    private static readonly Dictionary<UnitEntityData, List<TrackedModifier>> UnitTrackedMods = new Dictionary<UnitEntityData, List<TrackedModifier>>();

    private static readonly Dictionary<UnitEntityData, int> AoOExtraApplied = new Dictionary<UnitEntityData, int>();

    private static readonly HashSet<UnitEntityData> WarlordNextTouchSurge = new HashSet<UnitEntityData>();

    private static readonly ConditionalWeakTable<RuleAttackWithWeapon, object> ActiveWarlordTouchAttacks = new ConditionalWeakTable<RuleAttackWithWeapon, object>();

    private static readonly Dictionary<UnitEntityData, TimeSpan> LastStandActiveUntil = new Dictionary<UnitEntityData, TimeSpan>();

    private static readonly ConditionalWeakTable<RuleDealDamage, DamageOutcome> DamageOutcomes = new ConditionalWeakTable<RuleDealDamage, DamageOutcome>();

    private static readonly ConditionalWeakTable<RuleCastSpell, List<Buff>> ConsumedSpellBuffs = new ConditionalWeakTable<RuleCastSpell, List<Buff>>();

    private static readonly Dictionary<RuleAttackWithWeapon, (UnitEntityData wearer, MechanicDef mech)> PendingRipostes = new Dictionary<RuleAttackWithWeapon, (UnitEntityData, MechanicDef)>();

    private static readonly UnitCondition[] AshaCleanseConditions = new UnitCondition[20]
    {
        UnitCondition.Shaken,
        UnitCondition.Frightened,
        UnitCondition.Cowering,
        UnitCondition.Staggered,
        UnitCondition.Dazed,
        UnitCondition.Stunned,
        UnitCondition.Paralyzed,
        UnitCondition.Blindness,
        UnitCondition.Sickened,
        UnitCondition.Nauseated,
        UnitCondition.Confusion,
        UnitCondition.Slowed,
        UnitCondition.Entangled,
        UnitCondition.Fatigued,
        UnitCondition.Exhausted,
        UnitCondition.Petrified,
        UnitCondition.Sleeping,
        UnitCondition.CantAct,
        UnitCondition.CantMove,
        UnitCondition.Dazzled
    };

    private const SpellDescriptor AshaNegativeDescriptors = SpellDescriptor.MindAffecting | SpellDescriptor.Fear | SpellDescriptor.Compulsion | SpellDescriptor.Poison | SpellDescriptor.Disease | SpellDescriptor.Charm | SpellDescriptor.Daze | SpellDescriptor.Sickened | SpellDescriptor.Shaken | SpellDescriptor.Fatigue | SpellDescriptor.Staggered | SpellDescriptor.Nauseated | SpellDescriptor.Frightened | SpellDescriptor.Exhausted | SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Confusion | SpellDescriptor.Blindness | SpellDescriptor.Curse | SpellDescriptor.Sleep | SpellDescriptor.StatDebuff | SpellDescriptor.Bleed | SpellDescriptor.VilderavnBleed | SpellDescriptor.Petrified | SpellDescriptor.NegativeEmotion | SpellDescriptor.MovementImpairing | SpellDescriptor.NegativeLevel;

    private static readonly ConditionalWeakTable<RuleAttackWithWeapon, MechanicDef> RadiantArrows = new ConditionalWeakTable<RuleAttackWithWeapon, MechanicDef>();

    private static bool HasAshAuraProtectionBypass(UnitEntityData attacker, UnitEntityData target)
    {
        if (!Main.Enabled || attacker == null || target == null || !attacker.IsEnemy(target))
        {
            return false;
        }
        foreach (BlueprintGuid ashEffectBuffGuid in AshEffectBuffGuids)
        {
            BlueprintBuff buffBp = GetBuffBp(ashEffectBuffGuid);
            Buff buff = ((buffBp != null) ? target.Buffs.GetBuff(buffBp) : null);
            if (buff != null && buff.IsActive)
            {
                UnitEntityData unitEntityData = buff.Context?.MaybeCaster;
                if (unitEntityData != null && (unitEntityData == attacker || unitEntityData.IsAlly(attacker)))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static void ApplyAshRoundDamageFlags(RuleCalculateDamage rule)
    {
        if (!((rule.ParentRule?.Reason?.Context ?? rule.Reason?.Context)?.AssociatedBlueprint is BlueprintBuff blueprintBuff) || !AshEffectBuffGuids.Contains(blueprintBuff.AssetGuid))
        {
            return;
        }
        foreach (BaseDamage item in rule.DamageBundle)
        {
            if (item is EnergyDamage { EnergyType: DamageEnergyType.NegativeEnergy } energyDamage)
            {
                energyDamage.IgnoreReduction = true;
                energyDamage.IgnoreImmunities = true;
            }
        }
    }

    private static void TryRewardTuidhanaControlBuff(Buff buff, UnitEntityData caster, UnitEntityData target)
    {
        BlueprintAbility sourceAbility = buff.Context.SourceAbility;
        if ((object)caster == null || !caster.IsPlayerFaction || caster == target || !buff.IsActive || target.State.IsDead || IsEchoContext(buff.Context) || sourceAbility == null || sourceAbility.Type != 0)
        {
            return;
        }
        RuleSavingThrow savingThrow = buff.Context.SavingThrow;
        if ((savingThrow != null && savingThrow.Success) || (sourceAbility.School != SpellSchool.Necromancy && ((sourceAbility.SpellDescriptor | buff.Context.SpellDescriptor) & SpellDescriptor.MindAffecting) == SpellDescriptor.None))
        {
            return;
        }
        if (caster.IsEnemy(target) && !caster.IsAlly(target) && buff.Blueprint.GetComponents<AddCondition>().Any((AddCondition c) => IsTuidhanaControl(c.Condition) && target.State.HasCondition(c.Condition)))
        {
            TryRewardTuidhana(caster);
            return;
        }
        foreach (EntityFactComponent component in buff.Components)
        {
            if (component.SourceBlueprintComponent is ChangeFaction && component.TryGetData<ChangeFaction.ComponentData>(out var outData) && outData.OriginalFaction != null && outData.OriginalFaction != target.Faction)
            {
                List<BlueprintFaction> originalAttackFactions = outData.OriginalAttackFactions;
                if ((originalAttackFactions != null && originalAttackFactions.Contains(caster.Faction)) || caster.AttackFactions.Contains(outData.OriginalFaction))
                {
                    TryRewardTuidhana(caster);
                    break;
                }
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
        MechanicDef bestActiveMech = GetBestActiveMech(caster, "necro_control_kill_temp_hp_pierce");
        if (bestActiveMech != null && ConsumePerRoundFlag(caster, "n2_trigger_" + bestActiveMech.Slug))
        {
            ApplyTuidhanaReward(caster, bestActiveMech);
        }
    }

    private static void RecordTuidhanaDamageKill(UnitEntityData caster, UnitEntityData target)
    {
        if (HasActiveKind(caster, "necro_control_kill_temp_hp_pierce"))
        {
            if (target.State.IsDead)
            {
                TryRewardTuidhana(caster);
            }
            else
            {
                PendingTuidhanaKills[target] = (caster, Game.Instance.TimeController.GameTime + TimeSpan.FromSeconds(6.0));
            }
        }
    }

    public void HandleUnitLifeStateChanged(UnitEntityData unit, UnitLifeState previous)
    {
        if (Main.Enabled && previous != UnitLifeState.Dead && unit.State.IsDead && PendingTuidhanaKills.TryGetValue(unit, out (UnitEntityData, TimeSpan) value))
        {
            PendingTuidhanaKills.Remove(unit);
            if (Game.Instance.TimeController.GameTime <= value.Item2)
            {
                TryRewardTuidhana(value.Item1);
            }
        }
    }

    private static void ClaimFirstHighSpell(UnitEntityData caster, FirstHighSpell first)
    {
        if ((_combatId == first.AcceptedCombatId || (!first.AcceptedInCombat && _combatId == first.AcceptedCombatId + 1)) && (caster.IsInCombat || Game.Instance.Player.IsInCombat) && !FirstHighSpellCtxByCaster.ContainsKey(caster))
        {
            FirstHighSpellCtxByCaster.Add(caster, first);
        }
    }

    private static int AddDurationCasterLevel(ContextRankConfig rank, MechanicsContext context, int baseValue)
    {
        if (_durationRank.rank != rank || _durationRank.context != context)
        {
            return baseValue;
        }
        return baseValue + _durationRank.bonus;
    }

    internal static void Init(ModData data, ModEntry entry)
    {
        _data = data;
        _entry = entry;
        IndexManifestMechanics();
        if (_instance == null)
        {
            _instance = new ExpansionMechanics();
        }
        if (!_subscribed)
        {
            EventBus.Subscribe(_instance);
            _subscribed = true;
        }
    }

    private static void IndexManifestMechanics()
    {
        AllPerCombatResourceGuids.Clear();
        AllCooldownBuffGuids.Clear();
        AshEffectBuffGuids.Clear();
        HolyAuraByBuffGuid.Clear();
        CustomActiveByAbilityGuid.Clear();
        ManaRecallByAbilityGuid.Clear();
        UnitCaches.Clear();
        PartyAuras.Reset();
        PartyAuras.Dirty = true;
        FactCache.Clear();
        BuffCache.Clear();
        AbilityCache.Clear();
        ResourceCache.Clear();
        if (_data?.Mechanics == null)
        {
            return;
        }
        HashSet<BlueprintGuid> hashSet = new HashSet<BlueprintGuid>();
        HashSet<BlueprintGuid> hashSet2 = new HashSet<BlueprintGuid>();
        for (int i = 0; i < _data.Mechanics.Count; i++)
        {
            MechanicDef mechanicDef = _data.Mechanics[i];
            if (mechanicDef.PerCombatResGuid != BlueprintGuid.Empty && hashSet.Add(mechanicDef.PerCombatResGuid))
            {
                AllPerCombatResourceGuids.Add(mechanicDef.PerCombatResGuid);
            }
            if (mechanicDef.Kind == "per_combat_resource")
            {
                BlueprintGuid blueprintGuid = ((mechanicDef.ResourceGuid != BlueprintGuid.Empty) ? mechanicDef.ResourceGuid : mechanicDef.GuidField("res"));
                if (blueprintGuid != BlueprintGuid.Empty && hashSet.Add(blueprintGuid))
                {
                    AllPerCombatResourceGuids.Add(blueprintGuid);
                }
            }
            BlueprintGuid blueprintGuid2 = mechanicDef.GuidField("cd_buff");
            if (blueprintGuid2 != BlueprintGuid.Empty && hashSet2.Add(blueprintGuid2))
            {
                AllCooldownBuffGuids.Add(blueprintGuid2);
            }
            if (mechanicDef.Kind == "mana_recall")
            {
                BlueprintGuid blueprintGuid3 = ((mechanicDef.AbilityGuid != BlueprintGuid.Empty) ? mechanicDef.AbilityGuid : mechanicDef.GuidField("abil"));
                if (blueprintGuid3 != BlueprintGuid.Empty)
                {
                    ManaRecallByAbilityGuid[blueprintGuid3] = mechanicDef;
                }
            }
            else if (mechanicDef.Kind == "aura_holy_vs_evil_undead")
            {
                if (mechanicDef.BuffGuid != BlueprintGuid.Empty)
                {
                    HolyAuraByBuffGuid[mechanicDef.BuffGuid] = mechanicDef;
                }
            }
            else if (mechanicDef.Kind == "custom_active_effect")
            {
                BlueprintGuid blueprintGuid4 = ((mechanicDef.AbilityGuid != BlueprintGuid.Empty) ? mechanicDef.AbilityGuid : mechanicDef.GuidField("abil"));
                if (blueprintGuid4 != BlueprintGuid.Empty)
                {
                    CustomActiveByAbilityGuid[blueprintGuid4] = mechanicDef;
                }
                BlueprintGuid blueprintGuid5 = mechanicDef.GuidField("enemy_buff");
                if (blueprintGuid5 != BlueprintGuid.Empty && string.Equals(mechanicDef.Str("effect"), "tuidhana_ashes_aura", StringComparison.OrdinalIgnoreCase))
                {
                    AshEffectBuffGuids.Add(blueprintGuid5);
                }
            }
        }
    }

    internal static void InvalidateUnit(UnitEntityData unit)
    {
        if (unit != null && UnitCaches.TryGetValue(unit, out var value))
        {
            value.Dirty = true;
        }
        PartyAuras.Dirty = true;
    }

    internal static void InvalidateAllCaches()
    {
        foreach (KeyValuePair<UnitEntityData, UnitMechCache> unitCache in UnitCaches)
        {
            unitCache.Value.Dirty = true;
        }
        PartyAuras.Dirty = true;
    }

    internal static void OnAreaUnload()
    {
        UnitCaches.Clear();
        PartyAuras.Reset();
        PartyAuras.Dirty = true;
        RoundTracker.Clear();
        PerRoundFlags.Clear();
        PerCombatCounts.Clear();
        TrackedModifier[] array = UnitTrackedMods.Values.SelectMany((List<TrackedModifier> mods) => mods).ToArray();
        UnitTrackedMods.Clear();
        TrackedModifier[] array2 = array;
        for (int i = 0; i < array2.Length; i++)
        {
            array2[i].Mod.Remove();
        }
        AoOExtraApplied.Clear();
        FirstHighSpellCtxByCaster.Clear();
        WarlordNextTouchSurge.Clear();
        LastStandActiveUntil.Clear();
        PendingTuidhanaKills.Clear();
        PendingRipostes.Clear();
    }

    private static UnitMechCache GetOrBuildUnitCache(UnitEntityData unit)
    {
        if (unit == null || _data == null || !unit.IsPlayerFaction)
        {
            return null;
        }
        if (UnitCaches.TryGetValue(unit, out var value))
        {
            if (!value.Dirty)
            {
                return value;
            }
            value.Clear();
        }
        else
        {
            value = new UnitMechCache();
            UnitCaches[unit] = value;
        }
        value.Dirty = false;
        List<EntityFact> list = unit.Facts?.List;
        if (list == null || _data.MechanicsByFeatureGuid.Count == 0)
        {
            return value;
        }
        for (int i = 0; i < list.Count; i++)
        {
            EntityFact entityFact = list[i];
            BlueprintFact blueprintFact = entityFact?.Blueprint;
            if (blueprintFact == null || !entityFact.IsActive || entityFact.IsDisposed)
            {
                continue;
            }
            BlueprintGuid assetGuid = blueprintFact.AssetGuid;
            if (!_data.MechanicsByFeatureGuid.TryGetValue(assetGuid, out var value2) || value.FactByGuid.ContainsKey(assetGuid))
            {
                continue;
            }
            value.FactByGuid[assetGuid] = entityFact;
            for (int j = 0; j < value2.Count; j++)
            {
                MechanicDef mechanicDef = value2[j];
                if (!value.ActiveByKind.TryGetValue(mechanicDef.Kind, out var value3))
                {
                    value3 = (value.ActiveByKind[mechanicDef.Kind] = new List<MechanicDef>(2));
                }
                value3.Add(mechanicDef);
                value.BestByKind[mechanicDef.Kind] = mechanicDef;
            }
        }
        return value;
    }

    private static PartyAuraIndex EnsurePartyAuras()
    {
        if (!PartyAuras.Dirty)
        {
            return PartyAuras;
        }
        PartyAuras.Reset();
        PartyAuras.Dirty = false;
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return PartyAuras;
        }
        for (int i = 0; i < list.Count; i++)
        {
            UnitEntityData unitEntityData = list[i];
            if (unitEntityData == null || unitEntityData.Descriptor == null || unitEntityData.Descriptor.State.IsDead)
            {
                continue;
            }
            UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unitEntityData);
            if (orBuildUnitCache != null && orBuildUnitCache.BestByKind.Count != 0)
            {
                if (orBuildUnitCache.BestByKind.ContainsKey("party_death_breath_of_life"))
                {
                    PartyAuras.HasAnyPartyBreathOfLife = true;
                }
                if (orBuildUnitCache.BestByKind.ContainsKey("combat_round1_invis_extra_atk"))
                {
                    PartyAuras.HasAnyRound1Invis = true;
                }
            }
        }
        return PartyAuras;
    }

    internal static void SyncUnit(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null || unit.Descriptor == null || _data == null)
        {
            return;
        }
        InvalidateUnit(unit);
        GetOrBuildUnitCache(unit);
        int num = 0;
        List<MechanicDef> activeMechs = GetActiveMechs(unit, "melee_hit_free_riposte");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            num = Math.Max(num, activeMechs[i].Int("extra_aoo"));
        }
        AoOExtraApplied.TryGetValue(unit, out var value);
        if (value != num)
        {
            RemoveTrackedByTag(unit, "AoOExtra");
            if (num > 0)
            {
                ModifiableValue.Modifier mod = AddTrackedStatModifier(unit.Stats.AttackOfOpportunityCount, num, "AoOExtra");
                RecordTrackedMod(unit, unit.Stats.AttackOfOpportunityCount, mod, "AoOExtra", null);
            }
            AoOExtraApplied[unit] = num;
        }
        CleanupExpiredTrackedMods(unit);
    }

    internal static void TickTrackedModifiers()
    {
        UnitEntityData[] array = UnitTrackedMods.Keys.ToArray();
        for (int i = 0; i < array.Length; i++)
        {
            CleanupExpiredTrackedMods(array[i]);
        }
    }

    internal static void SyncPartyWide()
    {
        if (!Main.Enabled || _data == null)
        {
            return;
        }
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return;
        }
        if (UnitCaches.Count > list.Count + 4)
        {
            StaleUnitsBuffer.Clear();
            foreach (UnitEntityData key in UnitCaches.Keys)
            {
                if (!(key == null) && key.IsInGame)
                {
                    if (list.Contains(key))
                    {
                        continue;
                    }
                    UnitDescriptor descriptor = key.Descriptor;
                    if (descriptor == null || !(descriptor.State?.IsDead).GetValueOrDefault())
                    {
                        continue;
                    }
                }
                StaleUnitsBuffer.Add(key);
            }
            for (int i = 0; i < StaleUnitsBuffer.Count; i++)
            {
                UnitCaches.Remove(StaleUnitsBuffer[i]);
            }
        }
        if (DailyCounts.Count <= 0)
        {
            return;
        }
        List<(UnitEntityData, string)> list2 = null;
        foreach (var key2 in DailyCounts.Keys)
        {
            if (key2.unit == null || !list.Contains(key2.unit))
            {
                if (list2 == null)
                {
                    list2 = new List<(UnitEntityData, string)>();
                }
                list2.Add(key2);
            }
        }
        if (list2 != null)
        {
            for (int j = 0; j < list2.Count; j++)
            {
                DailyCounts.Remove(list2[j]);
            }
        }
    }

    private static BlueprintUnitFact GetFactBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (FactCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(g);
        if (value != null)
        {
            FactCache[g] = value;
        }
        return value;
    }

    private static EntityFact GetUnitFact(UnitEntityData unit, BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty || unit == null)
        {
            return null;
        }
        UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unit);
        if (orBuildUnitCache != null && orBuildUnitCache.FactByGuid.TryGetValue(g, out var value))
        {
            return value;
        }
        List<EntityFact> list = unit.Facts?.List;
        if (list == null)
        {
            return null;
        }
        for (int i = 0; i < list.Count; i++)
        {
            BlueprintFact blueprint = list[i].Blueprint;
            if (blueprint != null && blueprint.AssetGuid == g)
            {
                return list[i];
            }
        }
        return null;
    }

    private static BlueprintBuff GetBuffBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (BuffCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(g);
        if (value != null)
        {
            BuffCache[g] = value;
        }
        return value;
    }

    private static BlueprintAbility GetAbilityBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (AbilityCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(g);
        if (value != null)
        {
            AbilityCache[g] = value;
        }
        return value;
    }

    private static BlueprintAbilityResource GetResourceBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (ResourceCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(g);
        if (value != null)
        {
            ResourceCache[g] = value;
        }
        return value;
    }

    private static bool HasActiveKind(UnitEntityData unit, string kind)
    {
        return GetOrBuildUnitCache(unit)?.BestByKind.ContainsKey(kind) ?? false;
    }

    private static List<MechanicDef> GetActiveMechs(UnitEntityData unit, string kind)
    {
        UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unit);
        if (orBuildUnitCache != null && orBuildUnitCache.ActiveByKind.TryGetValue(kind, out var value) && value.Count > 0)
        {
            return value;
        }
        return EmptyMechList;
    }

    private static MechanicDef GetBestActiveMech(UnitEntityData unit, string kind)
    {
        UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unit);
        if (orBuildUnitCache != null && orBuildUnitCache.BestByKind.TryGetValue(kind, out var value))
        {
            return value;
        }
        return null;
    }

    private static int CurrentRound(UnitEntityData unit)
    {
        if (CombatController.IsInTurnBasedCombat())
        {
            return _tbmRound;
        }
        TimeSpan timeSpan = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
        double num = Math.Max(0.0, (timeSpan - _combatStartTime).TotalSeconds);
        return 1 + (int)(num / 6.0);
    }

    private static void CheckRoundRollover(UnitEntityData unit)
    {
        int num = CurrentRound(unit);
        if (RoundTracker.TryGetValue(unit, out var value) && value == num)
        {
            return;
        }
        RoundTracker[unit] = num;
        if (PerRoundFlags.Count > 0)
        {
            PerRoundFlags.RemoveWhere(((UnitEntityData unit, string key) x) => x.unit == unit);
        }
        WarlordNextTouchSurge.Remove(unit);
    }

    private static bool ConsumePerRoundFlag(UnitEntityData unit, string key)
    {
        CheckRoundRollover(unit);
        (UnitEntityData, string) item = (unit, key);
        if (PerRoundFlags.Contains(item))
        {
            return false;
        }
        PerRoundFlags.Add(item);
        return true;
    }

    private static bool IsFirstRound(UnitEntityData unit)
    {
        if (unit == null || !unit.IsInCombat)
        {
            return false;
        }
        if (CombatController.IsInTurnBasedCombat())
        {
            return _tbmRound <= 1;
        }
        return ((Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero) - _combatStartTime).TotalSeconds < 6.0;
    }

    private static StatType GetBestMentalStat(UnitEntityData unit)
    {
        if (unit?.Stats == null)
        {
            return StatType.Charisma;
        }
        int num = unit.Stats.Intelligence;
        int num2 = unit.Stats.Wisdom;
        int num3 = unit.Stats.Charisma;
        if (num3 >= num && num3 >= num2)
        {
            return StatType.Charisma;
        }
        if (num2 < num)
        {
            return StatType.Intelligence;
        }
        return StatType.Wisdom;
    }

    private static StatType GetBestCombatOrMentalStat(UnitEntityData unit)
    {
        if (unit?.Stats == null)
        {
            return StatType.Strength;
        }
        int bestVal = unit.Stats.Strength;
        StatType bestStat = StatType.Strength;
        Check(StatType.Dexterity, unit.Stats.Dexterity);
        Check(StatType.Constitution, unit.Stats.Constitution);
        Check(StatType.Intelligence, unit.Stats.Intelligence);
        Check(StatType.Wisdom, unit.Stats.Wisdom);
        Check(StatType.Charisma, unit.Stats.Charisma);
        return bestStat;
        void Check(StatType st, int v)
        {
            if (v > bestVal)
            {
                bestVal = v;
                bestStat = st;
            }
        }
    }

    private static int GetDynamicSaveDc(UnitEntityData caster, MechanicDef m)
    {
        int num = m.Int("dc_bonus");
        if (string.Equals(m.Str("dc_mode", "dyn"), "fixed", StringComparison.OrdinalIgnoreCase) && m.Int("dc") > 0)
        {
            return m.Int("dc", 30);
        }
        int valueOrDefault = (caster?.Descriptor?.Progression?.CharacterLevel).GetValueOrDefault(20);
        StatType type = (string.Equals(m.Str("dc_stat", "best"), "mental", StringComparison.OrdinalIgnoreCase) ? GetBestMentalStat(caster) : GetBestCombatOrMentalStat(caster));
        int valueOrDefault2 = (caster?.Stats?.GetStat<ModifiableValueAttributeStat>(type)?.Bonus).GetValueOrDefault();
        return 10 + valueOrDefault / 2 + Math.Max(0, valueOrDefault2) + num;
    }

    private static bool IsEvilUnit(UnitEntityData unit)
    {
        if (unit?.Descriptor == null)
        {
            return false;
        }
        try
        {
            return unit.Descriptor.Alignment.ValueRaw.HasComponent(AlignmentComponent.Evil);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static Buff ApplyTimedBuff(UnitEntityData target, UnitEntityData caster, BlueprintGuid buffGuid, int rounds)
    {
        if (target?.Descriptor == null || buffGuid == BlueprintGuid.Empty)
        {
            return null;
        }
        BlueprintBuff buffBp = GetBuffBp(buffGuid);
        if (buffBp == null)
        {
            return null;
        }
        TimeSpan? duration = ((rounds > 0) ? new TimeSpan?(new Rounds(rounds).Seconds) : null);
        return target.Descriptor.AddBuff(buffBp, caster ?? target, duration);
    }

    private static Buff ApplyOrStackBuff(UnitEntityData target, UnitEntityData caster, BlueprintGuid buffGuid, int maxRanks, int rounds)
    {
        if (target?.Descriptor == null || buffGuid == BlueprintGuid.Empty)
        {
            return null;
        }
        BlueprintBuff buffBp = GetBuffBp(buffGuid);
        if (buffBp == null)
        {
            return null;
        }
        Buff buff = target.Buffs.GetBuff(buffBp);
        if (buff != null)
        {
            if (buff.Rank < maxRanks)
            {
                buff.AddRank();
            }
            if (rounds > 0)
            {
                buff.SetDuration(new Rounds(rounds).Seconds);
            }
            return buff;
        }
        TimeSpan? duration = ((rounds > 0) ? new TimeSpan?(new Rounds(rounds).Seconds) : null);
        return target.Descriptor.AddBuff(buffBp, caster ?? target, duration);
    }

    private static ModifiableValue.Modifier AddTrackedStatModifier(ModifiableValue stat, int amount, string tag)
    {
        return stat.AddModifier(new ModifiableValue.Modifier
        {
            ModValue = amount,
            ModDescriptor = ModifierDescriptor.UntypedStackable,
            SourceComponent = "HeroesEquipmentExpansion.runtime." + tag
        });
    }

    private static void RecordTrackedMod(UnitEntityData unit, ModifiableValue stat, ModifiableValue.Modifier mod, string tag, TimeSpan? dur)
    {
        if (!(unit == null) && stat != null && mod != null)
        {
            if (!UnitTrackedMods.TryGetValue(unit, out var value))
            {
                value = (UnitTrackedMods[unit] = new List<TrackedModifier>());
            }
            DateTime? expireGameTime = (dur.HasValue ? new DateTime?(new DateTime(((Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero) + dur.Value).Ticks)) : null);
            value.Add(new TrackedModifier
            {
                Stat = stat,
                Mod = mod,
                ExpireGameTime = expireGameTime,
                Tag = tag
            });
        }
    }

    private static void RemoveTrackedByTag(UnitEntityData unit, string tag)
    {
        if (unit == null || !UnitTrackedMods.TryGetValue(unit, out var value))
        {
            return;
        }
        for (int num = value.Count - 1; num >= 0; num--)
        {
            if (value[num].Tag == tag)
            {
                try
                {
                    value[num].Stat?.RemoveModifier(value[num].Mod);
                }
                catch
                {
                }
                value.RemoveAt(num);
            }
        }
    }

    private static void CleanupExpiredTrackedMods(UnitEntityData unit)
    {
        if (unit == null || !UnitTrackedMods.TryGetValue(unit, out var value))
        {
            return;
        }
        long ticks = (Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero).Ticks;
        for (int num = value.Count - 1; num >= 0; num--)
        {
            if (value[num].Mod.AppliedTo == null || (value[num].ExpireGameTime.HasValue && ticks >= value[num].ExpireGameTime.Value.Ticks))
            {
                try
                {
                    value[num].Stat?.RemoveModifier(value[num].Mod);
                }
                catch
                {
                }
                value.RemoveAt(num);
            }
        }
    }

    private static void GrantTempHp(UnitEntityData unit, int amount, string tag, int rounds = 10)
    {
        if (unit?.Stats == null || amount <= 0)
        {
            return;
        }
        CleanupExpiredTrackedMods(unit);
        if ((int)unit.Stats.TemporaryHitPoints >= amount && UnitTrackedMods.TryGetValue(unit, out var value))
        {
            for (int i = 0; i < value.Count; i++)
            {
                if (value[i].Tag == tag && value[i].Mod.ModValue >= amount)
                {
                    return;
                }
            }
        }
        RemoveTrackedByTag(unit, tag);
        ModifiableValue.Modifier mod = AddTrackedStatModifier(unit.Stats.TemporaryHitPoints, amount, tag);
        RecordTrackedMod(unit, unit.Stats.TemporaryHitPoints, mod, tag, new Rounds(600).Seconds);
    }

    private static void RestoreAllPerCombatResources()
    {
        if (_data == null || AllPerCombatResourceGuids.Count == 0)
        {
            return;
        }
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return;
        }
        for (int i = 0; i < AllPerCombatResourceGuids.Count; i++)
        {
            BlueprintAbilityResource resourceBp = GetResourceBp(AllPerCombatResourceGuids[i]);
            if (resourceBp == null)
            {
                continue;
            }
            for (int j = 0; j < list.Count; j++)
            {
                UnitEntityData unitEntityData = list[j];
                if (unitEntityData?.Resources != null && unitEntityData.Resources.ContainsResource(resourceBp))
                {
                    unitEntityData.Resources.Restore(resourceBp);
                }
            }
        }
    }

    private static void RemoveCooldownBuffs()
    {
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null || AllCooldownBuffGuids.Count == 0)
        {
            return;
        }
        for (int i = 0; i < list.Count; i++)
        {
            UnitEntityData unitEntityData = list[i];
            if (unitEntityData?.Buffs == null)
            {
                continue;
            }
            for (int j = 0; j < AllCooldownBuffGuids.Count; j++)
            {
                BlueprintBuff buffBp = GetBuffBp(AllCooldownBuffGuids[j]);
                if (buffBp != null && unitEntityData.Buffs.GetBuff(buffBp) != null)
                {
                    GameHelper.RemoveBuff(unitEntityData, buffBp);
                }
            }
        }
    }

    private static bool TrySpendResourceOrCounter(UnitEntityData unit, MechanicDef m, string scopeTag)
    {
        int num = m.Int("max_per_day");
        int num2 = m.Int("max_per_combat");
        (UnitEntityData, string) key = (unit, scopeTag + "_day_" + m.Slug);
        (UnitEntityData, string) key2 = (unit, scopeTag + "_combat_" + m.Slug);
        DailyCounts.TryGetValue(key, out var value);
        PerCombatCounts.TryGetValue(key2, out var value2);
        if ((num > 0 && value >= num) || (num2 > 0 && value2 >= num2))
        {
            return false;
        }
        BlueprintGuid blueprintGuid = ((m.ResourceGuid != BlueprintGuid.Empty) ? m.ResourceGuid : m.GuidField("res"));
        if (blueprintGuid == BlueprintGuid.Empty)
        {
            blueprintGuid = m.PerCombatResGuid;
        }
        if (blueprintGuid != BlueprintGuid.Empty)
        {
            BlueprintAbilityResource resourceBp = GetResourceBp(blueprintGuid);
            if (resourceBp != null)
            {
                UnitAbilityResourceCollection resources = unit.Resources;
                if (resources != null && resources.HasEnoughResource(resourceBp, 1))
                {
                    unit.Resources.Spend(resourceBp, 1);
                    goto IL_00fe;
                }
            }
            return false;
        }
        goto IL_00fe;
    IL_00fe:
        if (num > 0)
        {
            DailyCounts[key] = value + 1;
        }
        if (num2 > 0)
        {
            PerCombatCounts[key2] = value2 + 1;
        }
        return true;
    }

    private static void ApplyRound1CombatInvis()
    {
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return;
        }
        for (int i = 0; i < list.Count; i++)
        {
            UnitEntityData unitEntityData = list[i];
            if (unitEntityData == null || unitEntityData.Descriptor == null || unitEntityData.Descriptor.State.IsDead)
            {
                continue;
            }
            List<MechanicDef> activeMechs = GetActiveMechs(unitEntityData, "combat_round1_invis_extra_atk");
            if (activeMechs.Count == 0)
            {
                continue;
            }
            for (int j = 0; j < activeMechs.Count; j++)
            {
                MechanicDef mechanicDef = activeMechs[j];
                (UnitEntityData, string) key = (unitEntityData, "r1_invis_" + mechanicDef.Slug);
                if (!PerCombatCounts.TryGetValue(key, out var value) || value <= 0)
                {
                    PerCombatCounts[key] = 1;
                    BlueprintGuid blueprintGuid = ((mechanicDef.BuffGuid != BlueprintGuid.Empty) ? mechanicDef.BuffGuid : mechanicDef.GuidField("invis_buff"));
                    if (blueprintGuid != BlueprintGuid.Empty)
                    {
                        ApplyTimedBuff(unitEntityData, unitEntityData, blueprintGuid, mechanicDef.Int("rounds", 1));
                    }
                }
            }
        }
    }

    public void HandlePartyCombatStateChanged(bool inCombat)
    {
        if (Main.Enabled)
        {
            _combatId++;
            ScarfReady.Clear(); Breath.Clear(); Rally.Clear();
            _tbmRound = (CombatController.IsInTurnBasedCombat() ? 1 : 0);
            _combatStartTime = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
            RoundTracker.Clear();
            PerRoundFlags.Clear();
            PerCombatCounts.Clear();
            FirstHighSpellCtxByCaster.Clear();
            WarlordNextTouchSurge.Clear();
            LastStandActiveUntil.Clear();
            PendingRipostes.Clear();
            if (!inCombat)
            {
                RestoreAllPerCombatResources();
                RemoveCooldownBuffs();
            }
            else if (EnsurePartyAuras().HasAnyRound1Invis)
            {
                ApplyRound1CombatInvis();
            }
        }
    }

    public void HandleSurpriseRoundStarted()
    {
        _tbmRound = 0;
    }

    public void HandleRoundStarted(int round)
    {
        _tbmRound = round;
    }

    public void HandleTurnStarted(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null)
        {
            return;
        }
        if (unit.IsPlayerFaction)
        {
            CheckRoundRollover(unit);
            if (IsFirstRound(unit) && HasActiveKind(unit, "combat_round1_invis_extra_atk"))
            {
                List<MechanicDef> activeMechs = GetActiveMechs(unit, "combat_round1_invis_extra_atk");
                for (int i = 0; i < activeMechs.Count; i++)
                {
                    MechanicDef mechanicDef = activeMechs[i];
                    (UnitEntityData, string) key = (unit, "r1_invis_" + mechanicDef.Slug);
                    if (!PerCombatCounts.ContainsKey(key))
                    {
                        PerCombatCounts[key] = 1;
                        BlueprintGuid blueprintGuid = ((mechanicDef.BuffGuid != BlueprintGuid.Empty) ? mechanicDef.BuffGuid : mechanicDef.GuidField("invis_buff"));
                        if (blueprintGuid != BlueprintGuid.Empty)
                        {
                            ApplyTimedBuff(unit, unit, blueprintGuid, mechanicDef.Int("rounds", 1));
                        }
                    }
                }
            }
        }
        CleanupExpiredTrackedMods(unit);
    }

    public void HandleUnitControlChanged(UnitEntityData unit)
    {
    }

    public void HandleUnitNotSurprised(UnitEntityData unit, RuleSkillCheck perceptionCheck)
    {
    }

    public void HandleUnitRest(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null)
        {
            return;
        }
        if (DailyCounts.Count > 0)
        {
            List<(UnitEntityData, string)> list = null;
            foreach (var key in DailyCounts.Keys)
            {
                if (key.unit == unit)
                {
                    if (list == null)
                    {
                        list = new List<(UnitEntityData, string)>();
                    }
                    list.Add(key);
                }
            }
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DailyCounts.Remove(list[i]);
                }
            }
        }
        RestoreAllPerCombatResources();
        RemoveCooldownBuffs();
    }

    public void HandleBuffDidAdded(Buff buff)
    {
        if (!Main.Enabled || buff?.Owner?.Unit == null || buff.Context == null || buff.IsDisposed)
        {
            return;
        }
        UnitEntityData unit = buff.Owner.Unit;
        UnitEntityData maybeCaster = buff.Context.MaybeCaster;
        if (unit.IsPlayerFaction && (maybeCaster == null || (unit.IsEnemy(maybeCaster) && !unit.IsAlly(maybeCaster))) && IsStrongControlBuff(buff))
        {
            List<MechanicDef> activeMechs = GetActiveMechs(unit, "cc_downgrade");
            for (int i = 0; i < activeMechs.Count; i++)
            {
                MechanicDef mechanicDef = activeMechs[i];
                int num = mechanicDef.Int("max_per_combat", 2);
                (UnitEntityData, string) key = (unit, "cc_down_" + mechanicDef.Slug);
                PerCombatCounts.TryGetValue(key, out var value);
                if (value >= num)
                {
                    continue;
                }
                BlueprintGuid blueprintGuid = mechanicDef.GuidField("staggered_buff");
                if (blueprintGuid == BlueprintGuid.Empty)
                {
                    blueprintGuid = mechanicDef.BuffGuid;
                }
                if (!(blueprintGuid == buff.Blueprint.AssetGuid) && GetBuffBp(blueprintGuid) != null)
                {
                    PerCombatCounts[key] = value + 1;
                    buff.Remove();
                    if (blueprintGuid != BlueprintGuid.Empty)
                    {
                        ApplyTimedBuff(unit, unit, blueprintGuid, mechanicDef.Int("rounds", 1));
                    }
                    return;
                }
            }
        }
        TryRewardTuidhanaControlBuff(buff, maybeCaster, unit);
    }

    public void HandleBuffDidRemoved(Buff buff)
    {
    }

    private static bool IsStrongControlBuff(Buff buff)
    {
        if (((buff.Context?.SpellDescriptor ?? SpellDescriptor.None) & (SpellDescriptor.Fear | SpellDescriptor.Compulsion | SpellDescriptor.Daze | SpellDescriptor.Frightened | SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Confusion | SpellDescriptor.Petrified)) != SpellDescriptor.None)
        {
            return true;
        }
        string text = buff.Blueprint?.name ?? "";
        if (text.IndexOf("Stun", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Paraly", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Daze", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Dominate", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Confus", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text.IndexOf("Hold", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return true;
    }

    public void OnEventAboutToTrigger(RuleCalculateAbilityParams evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || _inAutoSpell)
        {
            return;
        }
        AbilityData abilityData = evt.AbilityData;
        if (abilityData?.Spellbook != null && abilityData.SourceItem == null && abilityData.Blueprint.Type == AbilityType.Spell && (abilityData.Blueprint.AvailableMetamagic & Metamagic.Empower) != 0)
        {
            MetamagicData metamagicData = abilityData.MetamagicData;
            if ((metamagicData == null || !metamagicData.Has(Metamagic.Empower)) && FindSpellBuff(evt.Initiator, "sr_feedback_empower") != null && !evt.HasMetamagic(Metamagic.Empower))
            {
                evt.AddMetamagic(Metamagic.Empower);
            }
        }
        DynamicAbilityDef dynamicAbilityDef = ResolveDynamicAbility(evt);
        if (dynamicAbilityDef == null)
        {
            return;
        }
        if (dynamicAbilityDef.ClMode == "dyn")
        {
            evt.ReplaceCasterLevel = Math.Max(1, evt.Initiator.Descriptor.Progression.CharacterLevel + dynamicAbilityDef.ClBonus);
        }
        else if (dynamicAbilityDef.ClMode == "fixed" && dynamicAbilityDef.ClValue > 0)
        {
            evt.ReplaceCasterLevel = dynamicAbilityDef.ClValue;
        }
        if (dynamicAbilityDef.DcMode == "fixed" && dynamicAbilityDef.DcValue > 0)
        {
            evt.ReplaceDC = dynamicAbilityDef.DcValue;
        }
        else if (dynamicAbilityDef.DcMode == "dyn")
        {
            evt.ReplaceDC = null;
            evt.ReplaceStat = GetBestMentalStat(evt.Initiator);
            if (dynamicAbilityDef.DcBonus != 0)
            {
                evt.AddBonusDC(dynamicAbilityDef.DcBonus);
            }
            if (dynamicAbilityDef.SpellLevel >= 0)
            {
                evt.ReplaceSpellLevel = dynamicAbilityDef.SpellLevel;
            }
        }
    }

    public void OnEventDidTrigger(RuleCalculateAbilityParams evt)
    {
    }

    private static DynamicAbilityDef ResolveDynamicAbility(RuleCalculateAbilityParams evt)
    {
        if (_data?.DynamicAbilitiesByGuid == null || _data.DynamicAbilitiesByGuid.Count == 0)
        {
            return null;
        }
        if (evt.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(evt.Blueprint.AssetGuid, out var value))
        {
            return value;
        }
        AbilityData abilityData = evt.AbilityData;
        int num = 0;
        while (abilityData != null && num++ < 6)
        {
            if (abilityData.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(abilityData.Blueprint.AssetGuid, out var value2))
            {
                return value2;
            }
            if (abilityData.Fact?.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(abilityData.Fact.Blueprint.AssetGuid, out var value3))
            {
                return value3;
            }
            abilityData = abilityData.ConvertedFrom;
        }
        return null;
    }

    public void OnEventAboutToTrigger(RuleRollD20 evt)
    {
        if (Main.Enabled && evt != null && Rulebook.CurrentContext?.PreviousEvent is RuleSavingThrow save &&
            save.Reason?.Context?.SourceAbilityContext is AbilityExecutionContext echo && OwnEcho.TryGetValue(echo, out _))
        {
            var u = save.Reason?.Caster ?? save.Reason?.Context?.MaybeCaster;
            if (u != null && u.IsEnemy(save.Initiator) && Has(u, 15) && Once(u, "foresight"))
                evt.AddReroll(1, false, Source(u, 15));
        }
        if (!Main.Enabled || evt?.Initiator == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        RulebookEvent rulebookEvent = Rulebook.CurrentContext?.PreviousEvent;
        if (rulebookEvent == null)
        {
            return;
        }
        if (rulebookEvent is RuleSpellResistanceCheck || rulebookEvent is RuleDispelMagic)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "spell_reroll_pen_dispel");
            if (bestActiveMech != null)
            {
                evt.AddReroll(1, takeBest: true, GetUnitFact(initiator, bestActiveMech.FeatureGuid));
            }
        }
        else if (rulebookEvent is RuleInitiativeRoll)
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "combat_round1_flatfooted");
            if (bestActiveMech2 != null)
            {
                evt.AddReroll(1, takeBest: true, GetUnitFact(initiator, bestActiveMech2.FeatureGuid));
            }
        }
    }

    public void OnEventDidTrigger(RuleRollD20 evt)
    {
    }

    public void OnEventAboutToTrigger(RuleSpellResistanceCheck evt)
    {
    }

    public void OnEventDidTrigger(RuleSpellResistanceCheck evt)
    {
        if (!Main.Enabled || evt?.Target == null || evt.Initiator == null)
        {
            return;
        }
        UnitEntityData target = evt.Target;
        UnitEntityData initiator = evt.Initiator;
        if (!target.IsPlayerFaction || initiator == target || initiator.IsPlayerFaction || !target.IsEnemy(initiator) || !evt.IsSpellResisted || evt.TargetIsImmune || evt.Roll == null || evt.Ability == null || evt.Ability.Type != 0)
        {
            return;
        }
        MechanicDef bestActiveMech = GetBestActiveMech(target, "sr_feedback_empower");
        if (bestActiveMech == null || GetBuffBp(bestActiveMech.BuffGuid) == null)
        {
            return;
        }
        int num = Math.Max(0, bestActiveMech.Int("per_round", 1));
        for (int i = 0; i < num; i++)
        {
            if (ConsumePerRoundFlag(target, "sr_feedback_" + i))
            {
                ApplyTimedBuff(target, target, bestActiveMech.BuffGuid, bestActiveMech.Int("rounds", 3));
                break;
            }
        }
    }

    public void OnEventAboutToTrigger(RuleSavingThrow evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null) && !_inExtraDamage && !IsEchoContext(evt.Reason?.Context))
        {
            UnitEntityData initiator = evt.Initiator;
            UnitEntityData unitEntityData = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
            AbilityExecutionContext abilityExecutionContext = evt.Reason?.Context?.SourceAbilityContext;
            if (unitEntityData != null && unitEntityData.IsEnemy(initiator) && abilityExecutionContext != null && FirstHighSpellCtxByCaster.TryGetValue(unitEntityData, out var value) && (value.Cast == abilityExecutionContext || value.Delivery == abilityExecutionContext))
            {
                evt.AddModifier(-value.Penalty, value.Fact, ModifierDescriptor.UntypedStackable);
            }
        }
    }

    public void OnEventDidTrigger(RuleSavingThrow evt)
    {
        if (!Main.Enabled || evt == null || evt.Success || evt.Type != SavingThrowType.Will || evt.Initiator == null) return;
        var u = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
        if (u != null && u.IsPlayerFaction && u.IsEnemy(evt.Initiator) && (evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility)?.Type == AbilityType.Spell &&
           Resonance.Live(u, RingId) && ConsumePerRoundFlag(u, "skullRing")) ApplyTimedBuff(evt.Initiator, u, WillDown, 2);
    }

    private static void ApplyTuidhanaReward(UnitEntityData caster, MechanicDef n2)
    {
        int num = n2.Int("temp_hp", 30);
        if (num > 0)
        {
            GrantTempHp(caster, num, "TuidhanaTempHP");
        }
        BlueprintGuid blueprintGuid = n2.GuidField("pierce_sr_buff");
        if (blueprintGuid == BlueprintGuid.Empty)
        {
            blueprintGuid = n2.BuffGuid;
        }
        if (blueprintGuid != BlueprintGuid.Empty)
        {
            ApplyTimedBuff(caster, caster, blueprintGuid, n2.Int("rounds", 2));
        }
    }

    private static bool IsEchoContext(MechanicsContext context)
    {
        if (!_inAutoSpell)
        {
            if (context == null)
            {
                return false;
            }
            return (context.SourceAbilityContext?.IsDuplicateSpellApplied).GetValueOrDefault();
        }
        return true;
    }

    private static Buff FindSpellBuff(UnitEntityData caster, string kind)
    {
        foreach (MechanicDef activeMech in GetActiveMechs(caster, kind))
        {
            BlueprintGuid blueprintGuid = activeMech.GuidField("pierce_sr_buff");
            if (blueprintGuid == BlueprintGuid.Empty)
            {
                blueprintGuid = activeMech.BuffGuid;
            }
            BlueprintBuff buffBp = GetBuffBp(blueprintGuid);
            Buff buff = ((buffBp != null) ? caster.Buffs.GetBuff(buffBp) : null);
            if (buff != null)
            {
                return buff;
            }
        }
        return null;
    }

    public void OnEventAboutToTrigger(RuleCastSpell evt)
    {
        if (!Main.Enabled || evt == null || evt.Spell?.Blueprint?.Type != AbilityType.Spell || evt.IsDuplicateSpellApplied || _inAutoSpell || !evt.Initiator.IsPlayerFaction || evt.Spell.Spellbook == null || evt.Spell.SourceItem != null)
        {
            return;
        }
        MetamagicData metamagicData = evt.Spell.MetamagicData;
        if ((metamagicData == null || !metamagicData.Has(Metamagic.Empower)) && (evt.Context.Params.Metamagic & Metamagic.Empower) != 0)
        {
            Buff buff = FindSpellBuff(evt.Initiator, "sr_feedback_empower");
            if (buff != null)
            {
                ConsumedSpellBuffs.GetOrCreateValue(evt).Add(buff);
            }
        }
    }

    public void OnEventDidTrigger(RuleCastSpell evt)
    {
        if (evt == null)
        {
            return;
        }
        ConsumedSpellBuffs.TryGetValue(evt, out var value);
        ConsumedSpellBuffs.Remove(evt);
        if (!Main.Enabled || !evt.Success)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if ((object)initiator == null || !initiator.IsPlayerFaction || evt.Spell?.Blueprint == null || evt.IsDuplicateSpellApplied || IsEchoContext(evt.Context))
        {
            return;
        }
        if (value != null)
        {
            foreach (Buff item in value)
            {
                if (!item.IsDisposed && item.IsActive)
                {
                    item.Remove();
                }
            }
        }
        UnitEntityData caster = evt.Initiator;
        BlueprintAbility blueprint = evt.Spell.Blueprint;
        BlueprintAbility blueprintAbility = evt.Spell.ConvertedFrom?.Blueprint ?? blueprint;
        if ((blueprint.AssetGuid == Thunder || blueprint.AssetGuid == Nether) && Has(caster, 31) && Once(caster, "awaken"))
            Breath[caster] = (CurrentRound(caster) + 3, blueprint.AssetGuid == Thunder ? DamageEnergyType.Electricity : DamageEnergyType.NegativeEnergy);
        if (ManaRecallByAbilityGuid.TryGetValue(blueprint.AssetGuid, out var value2) || ManaRecallByAbilityGuid.TryGetValue(blueprintAbility.AssetGuid, out value2))
        {
            int maxLevel = value2.Int("max_level", 9);
            RestoreHighestExpendedSpellSlot(caster, maxLevel);
            return;
        }
        if (CustomActiveByAbilityGuid.TryGetValue(blueprint.AssetGuid, out var value3) || CustomActiveByAbilityGuid.TryGetValue(blueprintAbility.AssetGuid, out value3))
        {
            ExecuteCustomActiveEffect(caster, evt, value3);
            return;
        }
        if (blueprint.Type == AbilityType.Spell && evt.Spell.SourceItem == null && IsSingleTargetOffensiveSpell(blueprint) && (evt.Context.Params.Metamagic & Metamagic.Bolstered) == 0)
        {
            UnitEntityData targetUnit = evt.SpellTarget?.Unit;
            if (targetUnit != null && targetUnit != caster && caster.IsEnemy(targetUnit) && !caster.IsAlly(targetUnit))
            {
                MechanicDef bestActiveMech = GetBestActiveMech(caster, "arcane_echo_bounce");
                if (bestActiveMech != null)
                {
                    float radiusM = bestActiveMech.Int("radius", 30).Feet().Meters;
                    IOrderedEnumerable<UnitEntityData> candidates = from u in GameHelper.GetTargetsAround(targetUnit.Position, radiusM, checkLOS: false)
                                                                    where u != null && u != targetUnit && u != caster && !u.Descriptor.State.IsDead && caster.IsEnemy(u) && !caster.IsAlly(u)
                                                                    where u.DistanceTo(targetUnit.Position) <= radiusM
                                                                    orderby u.DistanceTo(targetUnit.Position)
                                                                    select u;
                    TriggerSafeAutoSpell(evt, candidates);
                }
            }
        }
        if (blueprint.Type != 0)
        {
            return;
        }
        List<MechanicDef> activeMechs = GetActiveMechs(caster, "aoe_burst_trigger");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            MechanicDef mechanicDef = activeMechs[i];
            int num = mechanicDef.Int("spell_min_level", mechanicDef.Int("min_spell_level"));
            if (num > 0 && evt.Spell.SpellLevel >= num && IsDivineOrHolySpell(blueprint, evt.Spell, mechanicDef))
            {
                Vector3 center = evt.SpellTarget?.Point ?? caster.Position;
                TryExecuteAoeBurst(caster, evt.SpellTarget?.Unit, center, mechanicDef);
            }
        }
    }

    private static bool IsSingleTargetOffensiveSpell(BlueprintAbility bp)
    {
        if (bp == null || bp.Type != 0)
        {
            return false;
        }
        if (bp.IsAoEDamage || bp.CanTargetPoint || !bp.CanTargetEnemies || bp.Range == AbilityRange.Personal || bp.NotOffensive || bp.HasVariants)
        {
            return false;
        }
        if (bp.ComponentsArray.Any((BlueprintComponent c) => c is AbilitySelectTarget || c is IAbilityAoERadiusProvider || c is AbilityDeliverChain))
        {
            return false;
        }
        return bp.EffectOnEnemy == AbilityEffectOnUnit.Harmful;
    }

    private static bool IsDivineOrHolySpell(BlueprintAbility bp, AbilityData ad, MechanicDef m)
    {
        if (bp == null)
        {
            return false;
        }
        if (m.Bool("holy_or_divine_only", fallback: true))
        {
            if ((bp.SpellDescriptor & (SpellDescriptor.Good | SpellDescriptor.Cure | SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal | SpellDescriptor.Divine)) != SpellDescriptor.None)
            {
                return true;
            }
            BlueprintSpellbook blueprintSpellbook = ad?.SpellbookBlueprint;
            if (blueprintSpellbook != null && !blueprintSpellbook.IsArcane)
            {
                return true;
            }
            return false;
        }
        return true;
    }

    private static bool RestoreHighestExpendedSpellSlot(UnitEntityData unit, int maxLevel)
    {
        if (unit?.Descriptor?.Spellbooks == null)
        {
            return false;
        }
        for (int num = Math.Min(10, maxLevel); num >= 1; num--)
        {
            foreach (Spellbook spellbook in unit.Descriptor.Spellbooks)
            {
                BlueprintSpellbook blueprintSpellbook = spellbook?.Blueprint;
                if (blueprintSpellbook == null || num > spellbook.MaxSpellLevel)
                {
                    continue;
                }
                if (blueprintSpellbook.Spontaneous)
                {
                    if (spellbook.GetSpontaneousSlots(num) < spellbook.GetSpellsPerDay(num))
                    {
                        spellbook.RestoreSpontaneousSlots(num, 1);
                        return true;
                    }
                }
                else
                {
                    if (!blueprintSpellbook.MemorizeSpells)
                    {
                        continue;
                    }
                    SpellSlot spellSlot = spellbook.GetMemorizedSpellSlots(num).FirstOrDefault((SpellSlot x) => x?.SpellShell != null && x.IsMainSlot && !x.Available);
                    if (spellSlot == null)
                    {
                        continue;
                    }
                    spellSlot.Available = true;
                    if (spellSlot.LinkedSlots != null && spellSlot.IsOpposition)
                    {
                        SpellSlot[] linkedSlots = spellSlot.LinkedSlots;
                        foreach (SpellSlot spellSlot2 in linkedSlots)
                        {
                            if (spellSlot2 != null)
                            {
                                spellSlot2.Available = true;
                            }
                        }
                    }
                    return true;
                }
            }
        }
        return false;
    }

    private static void TriggerSafeAutoSpell(RuleCastSpell original, IEnumerable<UnitEntityData> candidates)
    {
        UnitEntityData initiator = original.Initiator;
        _inAutoSpell = true;
        try
        {
            AbilityParams @params = original.Context.Params;
            AbilityData abilityData = new AbilityData(original.Spell.Blueprint, initiator.Descriptor)
            {
                OverrideCasterLevel = @params.CasterLevel,
                OverrideDC = @params.DC,
                OverrideSpellLevel = @params.SpellLevel,
                IsChildSpell = true
            };
            foreach (UnitEntityData candidate in candidates)
            {
                if (abilityData.CanTarget(candidate))
                {
                    if (ConsumePerRoundFlag(initiator, "arcane_echo"))
                    {
                        RuleCastSpell ruleCastSpell = new RuleCastSpell(abilityData, candidate);
                        ruleCastSpell.IsDuplicateSpellApplied = true;
                        OwnEcho.GetOrCreateValue(ruleCastSpell.Context);
                        ruleCastSpell.Context.Params.CasterLevel = @params.CasterLevel;
                        ruleCastSpell.Context.Params.DC = @params.DC;
                        ruleCastSpell.Context.Params.SpellLevel = @params.SpellLevel;
                        ruleCastSpell.Context.Params.Metamagic = @params.Metamagic;
                        Rulebook.Trigger(ruleCastSpell);
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            ModEntry entry = _entry;
            if (entry != null)
            {
                ModLogger logger = entry.Logger;
                if (logger != null)
                {
                    logger.Warning("arcane echo auto spell error: " + ex.Message);
                }
            }
        }
        finally
        {
            _inAutoSpell = false;
        }
    }

    private static void ExecuteCustomActiveEffect(UnitEntityData caster, RuleCastSpell evt, MechanicDef m)
    {
        string a = m.Str("effect", "");
        if (m.Bool("handled_in_bp"))
        {
            return;
        }
        UnitEntityData[] array;
        if (string.Equals(a, "thunder_dragon_breath", StringComparison.OrdinalIgnoreCase))
        {
            BlueprintGuid blueprintGuid = m.GuidField("self_buff");
            if (blueprintGuid != BlueprintGuid.Empty)
            {
                ApplyTimedBuff(caster, caster, blueprintGuid, m.Int("rounds", 3));
            }
            if (_inExtraDamage || m.Int("dice") <= 0)
            {
                return;
            }
            int dynamicSaveDc = GetDynamicSaveDc(caster, m);
            int rollsCount = m.Int("dice", 25);
            float meters = m.Int("radius", 30).Feet().Meters;
            Vector3 orientationDirection = caster.OrientationDirection;
            Vector3 b = evt.SpellTarget?.Point ?? caster.Position;
            _inExtraDamage = true;
            try
            {
                array = GameHelper.GetTargetsAround(caster.Position, meters, checkLOS: false).ToArray();
                foreach (UnitEntityData unitEntityData in array)
                {
                    if (!(unitEntityData == null) && !unitEntityData.Descriptor.State.IsDead && caster.IsEnemy(unitEntityData) && !caster.IsAlly(unitEntityData) && (!(unitEntityData.DistanceTo(caster.Position) > 6.Feet().Meters) || !(Vector3.Dot((unitEntityData.Position - caster.Position).normalized, orientationDirection) < 0.25f) || !(Vector3.Distance(unitEntityData.Position, b) > 15.Feet().Meters)))
                    {
                        RuleSavingThrow ruleSavingThrow = Rulebook.Trigger(new RuleSavingThrow(unitEntityData, SavingThrowType.Reflex, dynamicSaveDc));
                        EnergyDamage damage = new EnergyDamage(new DiceFormula(rollsCount, DiceType.D6), 0, DamageEnergyType.Electricity)
                        {
                            IgnoreReduction = true,
                            IgnoreImmunities = true
                        };
                        Rulebook.Trigger(new RuleDealDamage(caster, unitEntityData, damage)
                        {
                            HalfBecauseSavingThrow = ruleSavingThrow.Success
                        });
                    }
                }
                return;
            }
            finally
            {
                _inExtraDamage = false;
            }
        }
        if (string.Equals(a, "nether_dragon_breath", StringComparison.OrdinalIgnoreCase))
        {
            if (_inExtraDamage)
            {
                return;
            }
            int dynamicSaveDc2 = GetDynamicSaveDc(caster, m);
            int num = m.Int("dice", 20);
            int num2 = m.Int("neg_levels", 2);
            float meters2 = m.Int("radius", 40).Feet().Meters;
            Vector3 orientationDirection2 = caster.OrientationDirection;
            _inExtraDamage = true;
            try
            {
                array = GameHelper.GetTargetsAround(caster.Position, meters2, checkLOS: false).ToArray();
                foreach (UnitEntityData unitEntityData2 in array)
                {
                    if (!(unitEntityData2 == null) && !unitEntityData2.Descriptor.State.IsDead && caster.IsEnemy(unitEntityData2) && !caster.IsAlly(unitEntityData2) && (!(unitEntityData2.DistanceTo(caster.Position) > 6.Feet().Meters) || !(Vector3.Dot((unitEntityData2.Position - caster.Position).normalized, orientationDirection2) < 0.35f)))
                    {
                        RuleSavingThrow ruleSavingThrow2 = Rulebook.Trigger(new RuleSavingThrow(unitEntityData2, SavingThrowType.Reflex, dynamicSaveDc2));
                        if (num > 0)
                        {
                            EnergyDamage damage2 = new EnergyDamage(new DiceFormula(num, DiceType.D6), 0, DamageEnergyType.NegativeEnergy)
                            {
                                IgnoreReduction = true,
                                IgnoreImmunities = false
                            };
                            Rulebook.Trigger(new RuleDealDamage(caster, unitEntityData2, damage2)
                            {
                                HalfBecauseSavingThrow = ruleSavingThrow2.Success
                            });
                        }
                        if (!ruleSavingThrow2.Success && num2 > 0)
                        {
                            Rulebook.Trigger(new RuleDrainEnergy(caster, unitEntityData2, EnergyDrainType.Temporary, TimeSpan.FromMinutes(10.0), DiceFormula.Zero, num2));
                        }
                    }
                }
                return;
            }
            finally
            {
                _inExtraDamage = false;
            }
        }
        if (!string.Equals(a, "asha_blessing", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        float meters3 = m.Int("radius", 30).Feet().Meters;
        int num3 = m.Int("heal", 150);
        int num4 = m.Int("temp_hp", 120);
        int num5 = m.Int("max_spell_level", 8);
        EntityFact unitFact = GetUnitFact(caster, m.FeatureGuid);
        array = GameHelper.GetTargetsAround(caster.Position, meters3, checkLOS: false).ToArray();
        foreach (UnitEntityData unitEntityData3 in array)
        {
            if (!(unitEntityData3 == null) && unitEntityData3.Descriptor != null && !unitEntityData3.Descriptor.State.IsDead && caster.IsAlly(unitEntityData3) && unitEntityData3.IsPlayerFaction)
            {
                CleanseAllNegativeEffects(unitEntityData3, caster);
                if (num3 > 0)
                {
                    GameHelper.HealDamage(caster, unitEntityData3, num3, unitFact);
                }
                if (num4 > 0)
                {
                    GrantTempHp(unitEntityData3, num4, "AshaBlessingTempHp");
                }
            }
        }
        if (num5 > 0)
        {
            RestoreHighestExpendedSpellSlot(caster, num5);
        }
    }

    private static void CleanseAllNegativeEffects(UnitEntityData unit, UnitEntityData cleanser)
    {
        if (unit?.Descriptor?.State == null)
        {
            return;
        }
        for (int i = 0; i < AshaCleanseConditions.Length; i++)
        {
            unit.Descriptor.State.RemoveConditionAll(AshaCleanseConditions[i]);
        }
        if (unit.Buffs == null)
        {
            return;
        }
        List<Buff> list = new List<Buff>();
        foreach (Buff item in unit.Buffs.Enumerable)
        {
            if (item?.Blueprint != null && !item.IsPermanent && !item.HiddenInInspector)
            {
                UnitEntityData unitEntityData = item.Context?.MaybeCaster;
                bool num = unitEntityData != null && cleanser != null && cleanser.IsEnemy(unitEntityData);
                bool flag = ((item.Context?.SpellDescriptor ?? SpellDescriptor.None) & (SpellDescriptor.MindAffecting | SpellDescriptor.Fear | SpellDescriptor.Compulsion | SpellDescriptor.Poison | SpellDescriptor.Disease | SpellDescriptor.Charm | SpellDescriptor.Daze | SpellDescriptor.Sickened | SpellDescriptor.Shaken | SpellDescriptor.Fatigue | SpellDescriptor.Staggered | SpellDescriptor.Nauseated | SpellDescriptor.Frightened | SpellDescriptor.Exhausted | SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Confusion | SpellDescriptor.Blindness | SpellDescriptor.Curse | SpellDescriptor.Sleep | SpellDescriptor.StatDebuff | SpellDescriptor.Bleed | SpellDescriptor.VilderavnBleed | SpellDescriptor.Petrified | SpellDescriptor.NegativeEmotion | SpellDescriptor.MovementImpairing | SpellDescriptor.NegativeLevel)) != 0;
                bool flag2 = item.Context?.SourceAbility != null && item.Context.SourceAbility.EffectOnAlly != AbilityEffectOnUnit.Helpful && !item.Context.SourceAbility.NotOffensive;
                if (num || (flag && (flag2 || unitEntityData == null || !unit.IsAlly(unitEntityData))))
                {
                    list.Add(item);
                }
            }
        }
        for (int j = 0; j < list.Count; j++)
        {
            try
            {
                list[j].Remove();
            }
            catch
            {
            }
        }
    }

    public void OnEventAboutToTrigger(RuleCalculateAttacksCount evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if (IsFirstRound(initiator) && HasActiveKind(initiator, "combat_round1_invis_extra_atk"))
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "combat_round1_invis_extra_atk");
            if (bestActiveMech != null && bestActiveMech.Int("extra_atk", 1) > 0)
            {
                evt.Result.PrimaryHand.AdditionalAttacks += bestActiveMech.Int("extra_atk", 1);
            }
        }
    }

    public void OnEventDidTrigger(RuleCalculateAttacksCount evt)
    {
    }

    public void OnEventAboutToTrigger(RuleCalculateAttackBonus evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon weapon = evt.Weapon;
        if (weapon != null && weapon.Blueprint.IsMelee)
        {
            if (Has(initiator, 7)) evt.AddModifier(2, Source(initiator, 7), ModifierDescriptor.UntypedStackable);
            if (Has(initiator, 9)) evt.AddModifier(4, Source(initiator, 9), ModifierDescriptor.UntypedStackable);
        }
        if (IsCurrentAttackCharge())
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "charge_bonus_extra_attack");
            if (bestActiveMech != null && bestActiveMech.Int("charge_atk", 4) > 0)
            {
                evt.AddModifier(bestActiveMech.Int("charge_atk", 4), GetUnitFact(initiator, bestActiveMech.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "non_fighter_weapon_fallback");
        if (bestActiveMech2 != null && !HasWeaponTraining(initiator))
        {
            int num = bestActiveMech2.Int("atk_bonus", bestActiveMech2.Int("atk", 2));
            if (num != 0)
            {
                evt.AddModifier(num, GetUnitFact(initiator, bestActiveMech2.FeatureGuid), ModifierDescriptor.Insight);
            }
        }
        if (IsUnitFlatFooted(initiator, target))
        {
            MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "flatfooted_atk_crit_bonus");
            if (bestActiveMech3 != null && bestActiveMech3.Int("atk_bonus", 4) > 0)
            {
                evt.AddModifier(bestActiveMech3.Int("atk_bonus", 4), GetUnitFact(initiator, bestActiveMech3.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }
        if (weapon == null)
        {
            return;
        }
        List<MechanicDef> activeMechs = GetActiveMechs(initiator, "weapon_category_bonus");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            MechanicDef mechanicDef = activeMechs[i];
            if (MatchesWeaponCategory(weapon, mechanicDef) && mechanicDef.Int("atk_bonus") != 0)
            {
                ModifierDescriptor descriptor = ParseModifierDescriptor(mechanicDef.Str("descriptor"), ModifierDescriptor.UntypedStackable);
                evt.AddModifier(mechanicDef.Int("atk_bonus"), GetUnitFact(initiator, mechanicDef.FeatureGuid), descriptor);
            }
        }
    }

    public void OnEventDidTrigger(RuleCalculateAttackBonus evt)
    {
    }

    public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        ItemEntityWeapon weapon = evt.Weapon;
        if (weapon != null && weapon.Blueprint.IsMelee)
        {
            if (Has(initiator, 8)) evt.AddDamageModifier(6, Source(initiator, 8), ModifierDescriptor.UntypedStackable);
            if (Has(initiator, 10)) evt.CriticalEdgeBonus++;
        }
        MechanicDef bestActiveMech = GetBestActiveMech(initiator, "non_fighter_weapon_fallback");
        if (bestActiveMech != null && !HasWeaponTraining(initiator))
        {
            int num = bestActiveMech.Int("dmg_bonus", bestActiveMech.Int("dmg", 4));
            if (num != 0)
            {
                evt.AddDamageModifier(num, GetUnitFact(initiator, bestActiveMech.FeatureGuid), ModifierDescriptor.Insight);
            }
        }
        UnitEntityData unitEntityData = evt.AttackWithWeapon?.Target;
        if (unitEntityData != null && IsUnitFlatFooted(initiator, unitEntityData))
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "flatfooted_atk_crit_bonus");
            if (bestActiveMech2 != null && bestActiveMech2.Int("crit_range", 1) > 0)
            {
                evt.CriticalEdgeBonus += bestActiveMech2.Int("crit_range", 1);
            }
        }
        if (weapon == null)
        {
            return;
        }
        List<MechanicDef> activeMechs = GetActiveMechs(initiator, "weapon_category_bonus");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            MechanicDef mechanicDef = activeMechs[i];
            if (MatchesWeaponCategory(weapon, mechanicDef) && mechanicDef.Int("dmg_bonus") != 0)
            {
                ModifierDescriptor descriptor = ParseModifierDescriptor(mechanicDef.Str("descriptor"), ModifierDescriptor.UntypedStackable);
                evt.AddDamageModifier(mechanicDef.Int("dmg_bonus"), GetUnitFact(initiator, mechanicDef.FeatureGuid), descriptor);
            }
        }
    }

    public void OnEventDidTrigger(RuleCalculateWeaponStats evt)
    {
    }

    public void OnEventAboutToTrigger(RuleAttackWithWeapon evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null) && evt.Weapon != null && evt.Initiator.IsPlayerFaction)
        {
            UnitEntityData initiator = evt.Initiator;
            CheckRoundRollover(initiator);
            if (evt.Weapon.Blueprint.IsMelee && WarlordNextTouchSurge.Remove(initiator) && HasActiveKind(initiator, "crit_heal_next_touch_surge"))
            {
                evt.ReplaceAttackType = true;
                evt.AttackTypeReplacement = AttackType.Touch;
                ActiveWarlordTouchAttacks.GetOrCreateValue(evt);
            }
        }
    }

    public void OnEventDidTrigger(RuleAttackWithWeapon evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || evt.Weapon == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon weapon = evt.Weapon;
        RuleAttackRoll attackRoll = evt.AttackRoll;
        if (!_inExtraAttack && !evt.ExtraAttack && attackRoll != null && !attackRoll.IsFake && attackRoll.IsHit && !target.State.IsDead && initiator.IsEnemy(target))
        {
            if (evt.IsCharge && Has(initiator, 22) && ConsumePerRoundFlag(initiator, "breach")) ApplyTimedBuff(target, initiator, Breach, 2);
            if (weapon.Blueprint.IsMelee && Has(initiator, 10) && target.DistanceTo(initiator.Position) <= 30.Feet().Meters && ConsumePerRoundFlag(initiator, "deathKnight"))
                TriggerFreeExtraAttack(initiator, target, weapon);
        }
        if (!_inExtraAttack && attackRoll != null && !attackRoll.IsFake && weapon.Blueprint.IsRanged && initiator.IsPlayerFaction && initiator.IsEnemy(target) && !target.State.IsDead)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "first_shot_extra_arrow");
            if (bestActiveMech != null && MatchesWeaponFilter(weapon, bestActiveMech) && !RadiantArrows.TryGetValue(evt, out var _) && ConsumePerRoundFlag(initiator, "radiant_arrow_" + bestActiveMech.Slug))
            {
                TriggerFreeExtraAttack(initiator, target, weapon, bestActiveMech);
            }
        }
        if (initiator.IsPlayerFaction && attackRoll != null && attackRoll.IsHit && evt.IsCharge && !_inExtraAttack)
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "charge_bonus_extra_attack");
            if (bestActiveMech2 != null && ConsumePerRoundFlag(initiator, "jaguar_charge_extra_" + bestActiveMech2.Slug))
            {
                TriggerFreeExtraAttack(initiator, target, weapon);
            }
        }
    }

    public void OnEventAboutToTrigger(RuleCalculateAC evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null) && !(evt.Target == null))
        {
            UnitEntityData initiator = evt.Initiator;
            _ = evt.Target;
            if (initiator.IsPlayerFaction && IsFirstRound(initiator) && HasActiveKind(initiator, "combat_round1_flatfooted"))
            {
                evt.ForceFlatFooted = true;
            }
        }
    }

    public void OnEventDidTrigger(RuleCalculateAC evt)
    {
    }

    public void OnEventAboutToTrigger(RuleAttackRoll evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if (HasAshAuraProtectionBypass(initiator, evt.Target))
        {
            evt.IgnoreConcealment = true;
        }
        if (!initiator.IsPlayerFaction || evt.Weapon == null || evt.IgnoreConcealment)
        {
            return;
        }
        foreach (MechanicDef activeMech in GetActiveMechs(initiator, "ignore_concealment"))
        {
            if (activeMech.Bool("partial_only"))
            {
                if (UnitPartConcealment.Calculate(initiator, evt.Target, attack: true) != Concealment.Partial)
                {
                    continue;
                }
            }
            else if (!MatchesWeaponFilter(evt.Weapon, activeMech))
            {
                continue;
            }
            evt.IgnoreConcealment = true;
            break;
        }
    }

    public void OnEventDidTrigger(RuleAttackRoll evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        if (target.IsPlayerFaction && evt.IsHit && initiator.IsEnemy(target))
        {
            List<MechanicDef> activeMechs = GetActiveMechs(target, "on_being_hit_retaliate");
            for (int i = 0; i < activeMechs.Count; i++)
            {
                MechanicDef mechanicDef = activeMechs[i];
                if (mechanicDef.Bool("melee_only") && !evt.AttackType.IsMelee())
                {
                    continue;
                }
                BlueprintGuid blueprintGuid = mechanicDef.GuidField("attacker_buff");
                if (blueprintGuid == BlueprintGuid.Empty)
                {
                    blueprintGuid = mechanicDef.BuffGuid;
                }
                if (blueprintGuid != BlueprintGuid.Empty && !initiator.Descriptor.State.IsDead)
                {
                    ApplyTimedBuff(initiator, target, blueprintGuid, mechanicDef.Int("rounds", 2));
                }
                int num = mechanicDef.Int("radius");
                int num2 = mechanicDef.Int("dice");
                if (num <= 0 || num2 <= 0 || _inExtraDamage)
                {
                    continue;
                }
                bool flag = mechanicDef.Bool("evil_only");
                DamageEnergyType energyType = ParseEnergyType(mechanicDef.Str("damage_type", "Holy"), DamageEnergyType.Holy);
                _inExtraDamage = true;
                try
                {
                    UnitEntityData[] array = GameHelper.GetTargetsAround(target.Position, num.Feet().Meters, checkLOS: false).ToArray();
                    foreach (UnitEntityData unitEntityData in array)
                    {
                        if (!(unitEntityData == null) && !unitEntityData.Descriptor.State.IsDead && target.IsEnemy(unitEntityData) && !target.IsAlly(unitEntityData) && (!flag || IsEvilUnit(unitEntityData)))
                        {
                            EnergyDamage damage = new EnergyDamage(new DiceFormula(num2, DiceType.D6), 0, energyType)
                            {
                                IgnoreReduction = mechanicDef.Bool("ignore_res"),
                                IgnoreImmunities = mechanicDef.Bool("ignore_imm")
                            };
                            Rulebook.Trigger(new RuleDealDamage(target, unitEntityData, damage));
                        }
                    }
                }
                finally
                {
                    _inExtraDamage = false;
                }
            }
            if (evt.AttackType.IsMelee() && !_inExtraAttack)
            {
                RuleAttackWithWeapon ruleAttackWithWeapon = evt.RuleAttackWithWeapon;
                if (ruleAttackWithWeapon != null)
                {
                    MechanicDef bestActiveMech = GetBestActiveMech(target, "melee_hit_free_riposte");
                    if (bestActiveMech != null)
                    {
                        PendingRipostes[ruleAttackWithWeapon] = (target, bestActiveMech);
                    }
                }
            }
        }
        if (!initiator.IsPlayerFaction || !evt.IsHit || !initiator.IsEnemy(target) || initiator.IsAlly(target) || !evt.IsCriticalConfirmed)
        {
            return;
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "crit_heal_next_touch_surge");
        if (bestActiveMech2 != null)
        {
            int num3 = bestActiveMech2.Int("heal", 40);
            if (num3 > 0)
            {
                GameHelper.HealDamage(initiator, initiator, num3, GetUnitFact(initiator, bestActiveMech2.FeatureGuid));
            }
            CheckRoundRollover(initiator);
            WarlordNextTouchSurge.Add(initiator);
        }
        List<MechanicDef> activeMechs2 = GetActiveMechs(initiator, "aoe_burst_trigger");
        for (int k = 0; k < activeMechs2.Count; k++)
        {
            MechanicDef mechanicDef2 = activeMechs2[k];
            if (mechanicDef2.Bool("on_crit") || string.Equals(mechanicDef2.Str("trigger"), "crit", StringComparison.OrdinalIgnoreCase) || string.Equals(mechanicDef2.Str("trigger"), "crit_or_kill", StringComparison.OrdinalIgnoreCase) || string.Equals(mechanicDef2.Str("trigger"), "crit_or_divine_spell", StringComparison.OrdinalIgnoreCase) || string.Equals(mechanicDef2.Str("trigger"), "crit_or_poison_max", StringComparison.OrdinalIgnoreCase))
            {
                TryExecuteAoeBurst(initiator, target, target.Position, mechanicDef2);
            }
        }
    }

    private static void TriggerFreeExtraAttack(UnitEntityData attacker, UnitEntityData target, ItemEntityWeapon weapon, MechanicDef radiantArrow = null)
    {
        if (attacker == null || target == null || weapon == null || target.Descriptor.State.IsDead || _inExtraAttack)
        {
            return;
        }
        _inExtraAttack = true;
        try
        {
            RuleAttackWithWeapon ruleAttackWithWeapon = new RuleAttackWithWeapon(attacker, target, weapon, 0)
            {
                ExtraAttack = true,
                IsFirstAttack = false,
                IsFullAttack = false
            };
            if (radiantArrow != null)
            {
                RadiantArrows.Add(ruleAttackWithWeapon, radiantArrow);
            }
            Rulebook.Trigger(ruleAttackWithWeapon);
        }
        catch (Exception ex)
        {
            ModEntry entry = _entry;
            if (entry != null)
            {
                ModLogger logger = entry.Logger;
                if (logger != null)
                {
                    logger.Warning("extra attack error: " + ex.Message);
                }
            }
        }
        finally
        {
            _inExtraAttack = false;
        }
    }

    public void OnEventAboutToTrigger(RulePrepareDamage evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || _inExtraDamage)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        if (!initiator.IsPlayerFaction || !initiator.IsEnemy(target) || initiator.IsAlly(target))
        {
            return;
        }
        RuleAttackRoll ruleAttackRoll = evt.ParentRule?.AttackRoll;
        ItemEntityWeapon itemEntityWeapon = ruleAttackRoll?.WeaponStats?.Weapon ?? ruleAttackRoll?.RuleAttackWithWeapon?.Weapon;
        BlueprintAbility blueprintAbility = evt.ParentRule?.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        bool flag = blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell;
        bool flag2 = itemEntityWeapon != null && (ruleAttackRoll?.IsHit ?? false);
        NewDamage(evt, initiator, target, ruleAttackRoll, itemEntityWeapon, flag);
        if (flag)
        {
            BaseDamage[] array = evt.DamageBundle.ToArray();
            List<MechanicDef> activeMechs = GetActiveMechs(initiator, "all_spell_die_bonus");
            for (int i = 0; i < activeMechs.Count; i++)
            {
                MechanicDef mechanicDef = activeMechs[i];
                int num = mechanicDef.Int("per_die", mechanicDef.Int("bonus", 2));
                if (num <= 0)
                {
                    continue;
                }
                HashSet<string> hashSet = mechanicDef.StrSetField("elements");
                BaseDamage[] array2;
                if (hashSet != null && hashSet.Count > 0)
                {
                    EntityFact unitFact = GetUnitFact(initiator, mechanicDef.FeatureGuid);
                    if (unitFact == null)
                    {
                        continue;
                    }
                    array2 = array;
                    foreach (BaseDamage baseDamage in array2)
                    {
                        if (baseDamage is EnergyDamage energyDamage && hashSet.Contains(energyDamage.EnergyType.ToString()))
                        {
                            int rolls = baseDamage.Dice.ModifiedValue.Rolls;
                            if (rolls > 0)
                            {
                                energyDamage.AddModifier(rolls * num, unitFact);
                            }
                        }
                    }
                    continue;
                }
                int num2 = 0;
                array2 = array;
                foreach (BaseDamage baseDamage2 in array2)
                {
                    num2 += baseDamage2.Dice.ModifiedValue.Rolls;
                }
                if (num2 > 0)
                {
                    string text = mechanicDef.Str("damage_type", "Force");
                    if (string.Equals(text, "Force", StringComparison.OrdinalIgnoreCase))
                    {
                        evt.Add(new ForceDamage(new ModifiableDiceFormula(DiceFormula.Zero), num2 * num));
                    }
                    else
                    {
                        evt.Add(new EnergyDamage(DiceFormula.Zero, num2 * num, ParseEnergyType(text, DamageEnergyType.Holy)));
                    }
                }
            }
        }
        List<MechanicDef> activeMechs2 = GetActiveMechs(initiator, "on_hit_extra_damage");
        for (int k = 0; k < activeMechs2.Count; k++)
        {
            MechanicDef mechanicDef2 = activeMechs2[k];
            string a = mechanicDef2.Str("scope", "weapon");
            bool flag3 = false;
            if (string.Equals(a, "weapon", StringComparison.OrdinalIgnoreCase))
            {
                flag3 = flag2 && MatchesWeaponFilter(itemEntityWeapon, mechanicDef2);
            }
            else if (string.Equals(a, "spell", StringComparison.OrdinalIgnoreCase))
            {
                flag3 = flag;
            }
            else if (string.Equals(a, "weapon_or_spell", StringComparison.OrdinalIgnoreCase))
            {
                flag3 = flag2 || flag;
            }
            if (flag3 && (!mechanicDef2.Bool("per_round") || ConsumePerRoundFlag(initiator, "extra_dmg_" + mechanicDef2.Slug)))
            {
                int num3 = mechanicDef2.Int("dice");
                if (num3 > 0)
                {
                    DiceType dt = ReadDiceType(mechanicDef2);
                    AddConfiguredDamage(evt, num3, dt, mechanicDef2.Str("damage_type", "Force"), mechanicDef2.Bool("ignore_res", fallback: true), mechanicDef2.Bool("ignore_imm"));
                }
            }
        }
        if (!flag2)
        {
            return;
        }
        if (ruleAttackRoll.RuleAttackWithWeapon != null && RadiantArrows.TryGetValue(ruleAttackRoll.RuleAttackWithWeapon, out var value))
        {
            AddConfiguredDamage(evt, value.Int("dice", 3), ReadDiceType(value), value.Str("damage_type", "Force"), igRes: true, igImm: true);
        }
        if (HolyAuraByBuffGuid.Count > 0 && initiator.IsEnemy(target) && (IsEvilUnit(target) || IsUndeadUnit(target)))
        {
            int num4 = 0;
            foreach (KeyValuePair<BlueprintGuid, MechanicDef> item in HolyAuraByBuffGuid)
            {
                BlueprintBuff buffBp = GetBuffBp(item.Key);
                if (buffBp != null && initiator.Buffs.GetBuff(buffBp) != null)
                {
                    num4 = Math.Max(num4, item.Value.Int("dice", 2));
                }
            }
            if (num4 == 0)
            {
                MechanicDef bestActiveMech = GetBestActiveMech(initiator, "aura_holy_vs_evil_undead");
                if (bestActiveMech != null)
                {
                    num4 = bestActiveMech.Int("dice", 2);
                }
            }
            if (num4 > 0)
            {
                evt.Add(new EnergyDamage(new DiceFormula(num4, DiceType.D6), 0, DamageEnergyType.Holy));
            }
        }
        RuleAttackWithWeapon ruleAttackWithWeapon = ruleAttackRoll.RuleAttackWithWeapon;
        if (ruleAttackWithWeapon != null && ruleAttackWithWeapon.IsCharge)
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "charge_bonus_extra_attack");
            int num5 = bestActiveMech2?.Int("charge_dice", 3) ?? 0;
            if (num5 > 0 && Enum.TryParse<PhysicalDamageForm>(bestActiveMech2.Str("damage_type", "Slashing"), ignoreCase: true, out var result))
            {
                evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(num5, DiceType.D6)), 0, result));
            }
        }
        MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "corrosive_poison_stack");
        if (bestActiveMech3 != null && bestActiveMech3.Int("hit_dice", 3) > 0)
        {
            evt.Add(new DirectDamage(new DiceFormula(bestActiveMech3.Int("hit_dice", 3), DiceType.D6)));
        }
        if (ruleAttackRoll.RuleAttackWithWeapon != null && ActiveWarlordTouchAttacks.TryGetValue(ruleAttackRoll.RuleAttackWithWeapon, out var _))
        {
            int num6 = GetBestActiveMech(initiator, "crit_heal_next_touch_surge")?.Int("dmg_pct", 35) ?? 35;
            foreach (BaseDamage item2 in evt.DamageBundle)
            {
                if (item2 is PhysicalDamage)
                {
                    item2.BonusPercent += num6;
                }
            }
        }
        if (target.MaxHP <= 0)
        {
            return;
        }
        MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "execute_damage_bonus");
        if (bestActiveMech4 == null || (long)target.HPLeft * 100L >= (long)target.MaxHP * (long)bestActiveMech4.Int("hp_threshold_pct", 50))
        {
            return;
        }
        int num7 = bestActiveMech4.Int("dmg_pct", 30);
        foreach (BaseDamage item3 in evt.DamageBundle)
        {
            item3.BonusPercent += num7;
        }
    }

    public void OnEventDidTrigger(RulePrepareDamage evt)
    {
    }

    public void OnEventAboutToTrigger(RuleCalculateDamage evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        BlueprintAbility blueprintAbility = evt.ParentRule?.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        ApplyAshRoundDamageFlags(evt);
        if (!_inExtraDamage && initiator.IsPlayerFaction && blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell)
        {
            List<MechanicDef> activeMechs = GetActiveMechs(initiator, "spell_damage_pct_buff");
            for (int i = 0; i < activeMechs.Count; i++)
            {
                MechanicDef mechanicDef = activeMechs[i];
                BlueprintBuff buffBp = GetBuffBp(mechanicDef.BuffGuid);
                if (buffBp == null || initiator.Buffs.GetBuff(buffBp) == null)
                {
                    continue;
                }
                int num = mechanicDef.Int("dmg_pct", 35);
                foreach (BaseDamage item in evt.DamageBundle)
                {
                    item.BonusPercent += num;
                }
            }
            if (IsHolyDamageSpell(blueprintAbility, evt))
            {
                int num2 = GetActiveMechs(initiator, "spell_heal_holy_pct").Sum((MechanicDef m) => Math.Max(0, m.Int("holy_pct")));
                if (num2 > 0)
                {
                    foreach (BaseDamage item2 in evt.DamageBundle)
                    {
                        item2.BonusPercent += num2;
                    }
                }
            }
        }
        if (!initiator.IsPlayerFaction || !initiator.IsEnemy(target) || initiator.IsAlly(target) || !HasActiveKind(initiator, "ignore_elemental_resistance"))
        {
            return;
        }
        foreach (BaseDamage item3 in evt.DamageBundle)
        {
            if (item3 is EnergyDamage energyDamage && IsStandardElement(energyDamage.EnergyType))
            {
                energyDamage.IgnoreReduction = true;
            }
        }
    }

    public void OnEventDidTrigger(RuleCalculateDamage evt)
    {
        if (!Main.Enabled || evt?.Target == null || evt.ParentRule == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if (!(initiator != null) || !initiator.IsPlayerFaction || evt.ParentRule.AttackRoll == null || !evt.ParentRule.AttackRoll.AttackType.IsMelee())
        {
            return;
        }
        MechanicDef bestActiveMech = GetBestActiveMech(initiator, "ignore_physical_dr");
        int num = Math.Max(bestActiveMech?.Int("amount", 10) ?? 0, Has(initiator, 11) ? 20 : 0);
        for (int i = 0; i < evt.CalculatedDamage.Count; i++)
        {
            if (num <= 0)
            {
                break;
            }
            DamageValue damageValue = evt.CalculatedDamage[i];
            if (damageValue.Source is PhysicalDamage { Immune: false } physicalDamage && damageValue.ValueWithoutReduction > 0 && damageValue.Reduction > 0)
            {
                int val = Math.Max(0, Mathf.RoundToInt((float)((int)physicalDamage.ReductionBecauseResistance - (int)physicalDamage.ReductionPenalty) * damageValue.TacticalCombatDRModifier));
                int num2 = Math.Min(num, val);
                num -= num2;
                evt.CalculatedDamage[i] = new DamageValue(damageValue.Source, damageValue.ValueWithoutReduction + num2, damageValue.RollAndBonusValue, damageValue.RollResult, damageValue.TacticalCombatDRModifier);
            }
        }
    }

    private static bool WouldDieFromDamage(UnitEntityData unit, int damage)
    {
        UnitState state = unit.State;
        if (state.IsRegenerating || (bool)state.Features.Infallible)
        {
            return false;
        }
        int num = unit.MaxHP + (int)unit.Stats.Constitution * ((!state.Features.MythicHardToKill) ? 1 : 2);
        bool flag = (bool)state.Features.AllowDyingCondition && (!unit.IsPet || (bool)unit.Master?.State?.Features.AllowDyingCondition);
        if (damage < num)
        {
            if (!flag)
            {
                return damage + unit.Descriptor.DamageNonLethal >= unit.MaxHP;
            }
            return false;
        }
        return true;
    }

    public void OnEventAboutToTrigger(RuleDealDamage evt)
    {
    }

    public void OnEventDidTrigger(RuleDealDamage evt)
    {
        if (evt == null)
        {
            return;
        }
        DamageOutcomes.TryGetValue(evt, out var value);
        DamageOutcomes.Remove(evt);
        if (!Main.Enabled || evt.Target == null || evt.IsFake || evt.Result <= 0)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon itemEntityWeapon = evt.AttackRoll?.WeaponStats?.Weapon ?? evt.AttackRoll?.RuleAttackWithWeapon?.Weapon;
        BlueprintAbility blueprintAbility = evt.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (value?.Rescue != null && !target.State.IsDead)
        {
            MechanicDef rescue = value.Rescue;
            UnitEntityData saviour = value.Saviour;
            if (rescue.Kind == "low_hp_heal_wave")
            {
                ExecuteLowHealthWave(target, rescue);
            }
            else
            {
                int num = rescue.Int("heal");
                if (rescue.Kind == "last_stand_guard")
                {
                    if (rescue.BuffGuid != BlueprintGuid.Empty)
                    {
                        ApplyTimedBuff(target, target, rescue.BuffGuid, rescue.Int("rounds", 1));
                    }
                    if (num <= 0)
                    {
                        num = 120;
                    }
                }
                if (rescue.Kind == "party_death_breath_of_life")
                {
                    Destiny(saviour);
                    Rulebook.Trigger(new RuleHealDamage(saviour, target, new DiceFormula(rescue.Int("heal_dice", 9), DiceType.D8), rescue.Int("heal_flat", 45))
                    {
                        SourceFact = GetUnitFact(saviour, rescue.FeatureGuid)
                    });
                }
                else if (num > 0)
                {
                    GameHelper.HealDamage(saviour, target, num, GetUnitFact(saviour, rescue.FeatureGuid));
                }
            }
        }
        if (target.IsPlayerFaction && !target.Descriptor.State.IsDead && evt.ResultList != null)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(target, "element_absorb_temp_hp");
            if (bestActiveMech != null)
            {
                int num2 = 0;
                float num3 = 0f;
                float num4 = Math.Max(0f, evt.DifficultyModifier);
                foreach (DamageValue result in evt.ResultList)
                {
                    num3 += ((result.Source is DirectDamage) ? ((float)result.FinalValue) : ((float)result.FinalValue * num4));
                    if (result.Source is EnergyDamage energyDamage && IsStandardElement(energyDamage.EnergyType))
                    {
                        num2 += result.FinalValue;
                    }
                }
                int num5 = Math.Min(100, Math.Max(0, bestActiveMech.Int("pct", 30)));
                int num6 = ((num3 > 0f) ? ((int)((float)evt.Result * ((float)num2 * num4 / num3) * (float)num5 / 100f)) : 0);
                if (num6 > 0)
                {
                    GrantTempHp(target, num6, "ShalassaAbsorb");
                }
            }
        }
        if (value != null && target.IsPlayerFaction && !target.State.IsDead && target.MaxHP > 0)
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(target, "low_hp_heal_wave");
            (UnitEntityData, string) key = (target, "low_hp_heal");
            long num7 = (long)target.MaxHP * (long)(bestActiveMech2?.Int("threshold_pct", 25) ?? 0);
            if (bestActiveMech2 != null && (long)value.HPBefore * 100L > num7 && (long)target.HPLeft * 100L <= num7 && !PerCombatCounts.ContainsKey(key))
            {
                PerCombatCounts[key] = 1;
                ExecuteLowHealthWave(target, bestActiveMech2);
            }
        }
        if ((object)initiator == null || !initiator.IsPlayerFaction || !initiator.IsEnemy(target) || initiator.IsAlly(target))
        {
            return;
        }
        bool flag = value != null && !value.WasDoomed && (target.State.IsDead || WouldDieFromDamage(target, target.Damage));
        if (flag && !IsEchoContext(evt.Reason?.Context))
        {
            RecordTuidhanaDamageKill(initiator, target);
        }
        if (flag && initiator.IsInCombat)
        {
            RechargeOnKill(initiator);
        }
        if (_inExtraDamage || IsEchoContext(evt.Reason?.Context))
        {
            return;
        }
        RuleAttackRoll attackRoll = evt.AttackRoll;
        NewAfterDamage(evt, initiator, target, flag, blueprintAbility, itemEntityWeapon);
        bool flag2 = attackRoll != null && attackRoll.IsHit && itemEntityWeapon != null;
        bool flag3 = blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell;
        if (flag2 && !flag && !target.State.IsDead && initiator.IsEnemy(target))
        {
            MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "corrosive_poison_stack");
            if (bestActiveMech3 != null && bestActiveMech3.BuffGuid != BlueprintGuid.Empty)
            {
                int num8 = Math.Min(5, Math.Max(1, bestActiveMech3.Int("max_stacks", 5)));
                BlueprintBuff buffBp = GetBuffBp(bestActiveMech3.BuffGuid);
                if (buffBp != null && buffBp.Ranks < num8 && Registrar.RegisteredModGuids.Contains(buffBp.AssetGuid))
                {
                    buffBp.Ranks = num8;
                }
                int num9 = ((buffBp != null) ? (target.Buffs.GetBuff(buffBp)?.Rank ?? 0) : 0);
                Buff buff = ApplyOrStackBuff(target, initiator, bestActiveMech3.BuffGuid, num8, bestActiveMech3.Int("rounds", 3));
                if (buff != null && num9 < num8 && buff.Rank >= num8)
                {
                    List<MechanicDef> activeMechs = GetActiveMechs(initiator, "aoe_burst_trigger");
                    for (int i = 0; i < activeMechs.Count; i++)
                    {
                        if (activeMechs[i].Bool("on_poison_max") || string.Equals(activeMechs[i].Str("trigger"), "crit_or_poison_max", StringComparison.OrdinalIgnoreCase) || string.Equals(activeMechs[i].Str("slug"), bestActiveMech3.Slug, StringComparison.OrdinalIgnoreCase))
                        {
                            TryExecuteAoeBurst(initiator, target, target.Position, activeMechs[i]);
                        }
                    }
                }
            }
        }
        if (!_inExtraDamage && initiator.IsEnemy(target) && ((flag2 && evt.AttackRoll.AttackType.IsMelee()) || (flag3 && blueprintAbility.BlueprintNameIsDivineOrHoly(evt.Reason?.Ability?.SpellbookBlueprint))))
        {
            MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "first_hit_holy_shockwave");
            if (bestActiveMech4 != null && ConsumePerRoundFlag(initiator, "holy_shockwave_" + bestActiveMech4.Slug))
            {
                ExecuteHolyShockwave(initiator, target.Position, bestActiveMech4);
            }
        }
        if (flag)
        {
            List<MechanicDef> activeMechs2 = GetActiveMechs(initiator, "aoe_burst_trigger");
            for (int j = 0; j < activeMechs2.Count; j++)
            {
                MechanicDef mechanicDef = activeMechs2[j];
                string a = mechanicDef.Str("trigger");
                if ((!string.Equals(a, "necro_dmg_or_kill", StringComparison.OrdinalIgnoreCase) || (flag3 && blueprintAbility.School == SpellSchool.Necromancy)) && (mechanicDef.Bool("on_kill") || string.Equals(a, "crit_or_kill", StringComparison.OrdinalIgnoreCase)))
                {
                    TryExecuteAoeBurst(initiator, target, target.Position, mechanicDef);
                }
            }
        }
        if (!flag3 || blueprintAbility.School != SpellSchool.Necromancy || !initiator.IsEnemy(target))
        {
            return;
        }
        List<MechanicDef> activeMechs3 = GetActiveMechs(initiator, "aoe_burst_trigger");
        for (int k = 0; k < activeMechs3.Count; k++)
        {
            MechanicDef mechanicDef2 = activeMechs3[k];
            if (mechanicDef2.Bool("on_necro_damage") || string.Equals(mechanicDef2.Str("trigger"), "necro_dmg_or_kill", StringComparison.OrdinalIgnoreCase))
            {
                TryExecuteAoeBurst(initiator, target, target.Position, mechanicDef2);
            }
        }
    }

    private static void RechargeOnKill(UnitEntityData attacker)
    {
        foreach (MechanicDef activeMech in GetActiveMechs(attacker, "kill_recharge_resource"))
        {
            (UnitEntityData, string) key = (attacker, "kill_rec_" + activeMech.Slug);
            PerCombatCounts.TryGetValue(key, out var value);
            if (value < Math.Min(2, activeMech.Int("max_per_combat", 2)))
            {
                BlueprintAbilityResource resourceBp = GetResourceBp((activeMech.ResourceGuid != BlueprintGuid.Empty) ? activeMech.ResourceGuid : activeMech.GuidField("res"));
                int num = activeMech.Int("amount", 1);
                if (num > 0 && resourceBp != null && attacker.Resources.ContainsResource(resourceBp) && !attacker.Resources.HasMaxAmount(resourceBp))
                {
                    PerCombatCounts[key] = value + 1;
                    attacker.Resources.Restore(resourceBp, num);
                }
            }
        }
    }

    private static void ExecuteLowHealthWave(UnitEntityData caster, MechanicDef wave)
    {
        int num = wave.Int("flat", 20);
        for (int i = 0; i < Math.Min(100, wave.Int("dice", 10)); i++)
        {
            num += UnityEngine.Random.Range(1, 7);
        }
        int amount = Math.Max(1, num * 3 / 2);
        EntityFact unitFact = GetUnitFact(caster, wave.FeatureGuid);
        UnitEntityData[] array = GameHelper.GetTargetsAround(caster.Position, wave.Int("radius", 30).Feet(), checkLOS: false).ToArray();
        foreach (UnitEntityData unitEntityData in array)
        {
            if (unitEntityData != caster && unitEntityData.IsPlayerFaction && caster.IsAlly(unitEntityData) && !caster.IsEnemy(unitEntityData))
            {
                GameHelper.HealDamage(caster, unitEntityData, amount, unitFact);
            }
        }
        GameHelper.HealDamage(caster, caster, amount, unitFact);
    }

    private static void ExecuteHolyShockwave(UnitEntityData caster, Vector3 center, MechanicDef sw)
    {
        if (caster == null || _inExtraDamage)
        {
            return;
        }
        float meters = sw.Int("radius", 15).Feet().Meters;
        int num = sw.Int("dice", 6);
        int num2 = sw.Int("heal", 30);
        EntityFact unitFact = GetUnitFact(caster, sw.FeatureGuid);
        _inExtraDamage = true;
        try
        {
            UnitEntityData[] array = GameHelper.GetTargetsAround(center, meters, checkLOS: false).ToArray();
            foreach (UnitEntityData unitEntityData in array)
            {
                if (unitEntityData == null || unitEntityData.Descriptor.State.IsDead)
                {
                    continue;
                }
                if ((unitEntityData == caster || caster.IsAlly(unitEntityData)) && !caster.IsEnemy(unitEntityData) && unitEntityData.IsPlayerFaction)
                {
                    if (num2 > 0)
                    {
                        GameHelper.HealDamage(caster, unitEntityData, num2, unitFact);
                    }
                }
                else if (caster.IsEnemy(unitEntityData) && !caster.IsAlly(unitEntityData) && num > 0)
                {
                    EnergyDamage damage = new EnergyDamage(new DiceFormula(num, DiceType.D6), 0, DamageEnergyType.Holy);
                    Rulebook.Trigger(new RuleDealDamage(caster, unitEntityData, damage));
                }
            }
        }
        finally
        {
            _inExtraDamage = false;
        }
    }

    private static void TryExecuteAoeBurst(UnitEntityData caster, UnitEntityData primaryTarget, Vector3 center, MechanicDef b)
    {
        if (caster == null || _inExtraDamage || _inAutoSpell || !caster.State.IsConscious)
        {
            return;
        }
        float meters = b.Int("radius", 20).Feet().Meters;
        int num = b.Int("dice", 12);
        DiceType dt = ReadDiceType(b);
        string dmgType = b.Str("damage_type", "Force");
        bool igRes = b.Bool("ignore_res");
        bool igImm = b.Bool("ignore_imm");
        bool evilOnly = b.Bool("evil_only");
        int num2 = b.Int("max_targets");
        int dynamicSaveDc = GetDynamicSaveDc(caster, b);
        string s = b.Str("save_type", "None");
        bool flag = b.Bool("half_on_save", fallback: true);
        BlueprintGuid blueprintGuid = b.GuidField("enemy_buff");
        int rounds = b.Int("enemy_rounds", b.Int("rounds", 2));
        bool flag2 = b.Bool("prone_on_fail");
        BlueprintGuid blueprintGuid2 = b.GuidField("ally_buff");
        int rounds2 = b.Int("ally_rounds", 2);
        SavingThrowType? savingThrowType = ParseSaveType(s);
        _inExtraDamage = true;
        try
        {
            List<UnitEntityData> list = GameHelper.GetTargetsAround(center, meters, checkLOS: false).Distinct().ToList();
            List<UnitEntityData> list2 = list.Where((UnitEntityData u) => caster.IsEnemy(u) && !caster.IsAlly(u) && (!evilOnly || IsEvilUnit(u))).ToList();
            if (num2 > 0)
            {
                list2 = (from u in list2
                         orderby (!(u == primaryTarget)) ? 1 : 0, u.DistanceTo(center)
                         select u).Take(num2).ToList();
            }
            if (list2.Count == 0 && blueprintGuid2 == BlueprintGuid.Empty)
            {
                return;
            }
            string item = "burst_" + b.Slug;
            bool flag3 = b.Bool("per_round", fallback: true);
            if (flag3)
            {
                CheckRoundRollover(caster);
                if (PerRoundFlags.Contains((caster, item)))
                {
                    return;
                }
            }
            if (!TrySpendResourceOrCounter(caster, b, "burst"))
            {
                return;
            }
            if (flag3)
            {
                PerRoundFlags.Add((caster, item));
            }
            if (blueprintGuid2 != BlueprintGuid.Empty)
            {
                foreach (UnitEntityData item2 in list)
                {
                    if (item2.IsPlayerFaction && (item2 == caster || caster.IsAlly(item2)) && !caster.IsEnemy(item2))
                    {
                        ApplyTimedBuff(item2, caster, blueprintGuid2, rounds2);
                    }
                }
            }
            for (int i = 0; i < list2.Count; i++)
            {
                UnitEntityData enemy = list2[i];
                if (enemy.State.IsDead || !caster.IsEnemy(enemy) || caster.IsAlly(enemy))
                {
                    continue;
                }
                bool flag4 = false;
                if (savingThrowType.HasValue)
                {
                    flag4 = Rulebook.Trigger(new RuleSavingThrow(enemy, savingThrowType.Value, dynamicSaveDc)).Success;
                }
                if (num > 0)
                {
                    BaseDamage damage = CreateBaseDamage(num, dt, dmgType, igRes, igImm);
                    Rulebook.Trigger(new RuleDealDamage(caster, enemy, damage)
                    {
                        HalfBecauseSavingThrow = (flag4 && flag)
                    });
                }
                if (!flag4)
                {
                    if (blueprintGuid != BlueprintGuid.Empty && !enemy.Descriptor.State.IsDead)
                    {
                        ApplyTimedBuff(enemy, caster, blueprintGuid, rounds);
                    }
                    if (flag2 && !enemy.State.Prone.ShouldBeActive && enemy.CanBeKnockedOff())
                    {
                        enemy.State.Prone.ShouldBeActive = true;
                        EventBus.RaiseEvent(delegate (IKnockOffHandler h)
                        {
                            h.HandleKnockOff(caster, enemy);
                        });
                    }
                }
                else if (b.Bool("debuff_even_on_save") && blueprintGuid != BlueprintGuid.Empty && !enemy.Descriptor.State.IsDead)
                {
                    ApplyTimedBuff(enemy, caster, blueprintGuid, rounds);
                }
            }
        }
        finally
        {
            _inExtraDamage = false;
        }
    }

    public void OnEventAboutToTrigger(RuleHealDamage evt)
    {
        if (!Main.Enabled || evt?.Initiator == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if (!initiator.IsPlayerFaction)
        {
            return;
        }
        BlueprintAbility blueprintAbility = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (blueprintAbility == null || (blueprintAbility.Type != 0 && (blueprintAbility.SpellDescriptor & (SpellDescriptor.Cure | SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal)) == 0))
        {
            return;
        }
        List<MechanicDef> activeMechs = GetActiveMechs(initiator, "spell_heal_holy_pct");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            MechanicDef mechanicDef = activeMechs[i];
            int num = mechanicDef.Int("pct", 30);
            if (num > 0)
            {
                evt.AddModifierBonus((float)num / 100f, GetUnitFact(initiator, mechanicDef.FeatureGuid));
            }
        }
    }

    public void OnEventDidTrigger(RuleHealDamage evt)
    {
    }

    private static bool HasWeaponTraining(UnitEntityData unit)
    {
        BlueprintUnitFact factBp = GetFactBp(WeaponTrainingFactGuid);
        if (factBp != null && unit.HasFact(factBp))
        {
            return true;
        }
        List<EntityFact> list = unit.Facts?.List;
        if (list != null)
        {
            for (int i = 0; i < list.Count; i++)
            {
                string text = list[i]?.Blueprint?.name;
                if (text != null && text.IndexOf("WeaponTraining", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool IsCurrentAttackCharge()
    {
        IEnumerable<RulebookEvent> enumerable = Rulebook.CurrentContext?.EventStack;
        if (enumerable == null)
        {
            return false;
        }
        foreach (RulebookEvent item in enumerable)
        {
            if (item is RuleAttackWithWeapon ruleAttackWithWeapon)
            {
                return ruleAttackWithWeapon.IsCharge;
            }
        }
        return false;
    }

    private static bool IsUnitFlatFooted(UnitEntityData attacker, UnitEntityData target)
    {
        if (target?.Descriptor?.State == null)
        {
            return false;
        }
        if (target.Descriptor.State.HasCondition(UnitCondition.LoseDexterityToAC))
        {
            return true;
        }
        if (IsFirstRound(attacker) && HasActiveKind(attacker, "combat_round1_flatfooted"))
        {
            return true;
        }
        if (!target.CombatState.IsEngage(attacker))
        {
            return !target.CombatState.IsEngaged;
        }
        return false;
    }

    private static bool MatchesWeaponFilter(ItemEntityWeapon wpn, MechanicDef m)
    {
        if (wpn?.Blueprint == null)
        {
            return false;
        }
        if (m.WeaponGuid != BlueprintGuid.Empty && wpn.Blueprint.AssetGuid != m.WeaponGuid)
        {
            return false;
        }
        return MatchesWeaponCategory(wpn, m);
    }

    private static bool MatchesWeaponCategory(ItemEntityWeapon wpn, MechanicDef m)
    {
        if (m.Bool("finesse_or_ranged"))
        {
            BlueprintItemWeapon blueprint = wpn.Blueprint;
            if (blueprint.IsRanged || blueprint.IsLight)
            {
                return true;
            }
            switch (blueprint.Category)
            {
                case WeaponCategory.UnarmedStrike:
                case WeaponCategory.Dagger:
                case WeaponCategory.PunchingDagger:
                case WeaponCategory.Kukri:
                case WeaponCategory.Shortsword:
                case WeaponCategory.Starknife:
                case WeaponCategory.Rapier:
                case WeaponCategory.DuelingSword:
                case WeaponCategory.Estoc:
                case WeaponCategory.ElvenCurvedBlade:
                case WeaponCategory.Touch:
                case WeaponCategory.Ray:
                case WeaponCategory.KineticBlast:
                case WeaponCategory.SawtoothSabre:
                    return true;
                default:
                    return false;
            }
        }
        string value = m.Str("weapon_category");
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }
        if (Enum.TryParse<WeaponCategory>(value, ignoreCase: true, out var result))
        {
            return wpn.Blueprint.Category == result;
        }
        return true;
    }

    private static bool IsUndeadUnit(UnitEntityData unit)
    {
        if (unit?.Descriptor == null)
        {
            return false;
        }
        BlueprintUnitFact factBp = GetFactBp(UndeadTypeGuid);
        if (factBp != null && unit.Descriptor.HasFact(factBp))
        {
            return true;
        }
        string text = unit.Blueprint?.name ?? "";
        if (text.IndexOf("Undead", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Skeleton", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Zombie", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Lich", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Vampire", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Ghoul", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Wight", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text.IndexOf("Ravener", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return true;
    }

    private static bool IsHolyDamageSpell(BlueprintAbility srcAbil, RuleCalculateDamage evt)
    {
        if ((srcAbil.SpellDescriptor & (SpellDescriptor.Good | SpellDescriptor.Cure | SpellDescriptor.ChannelPositiveHarm | SpellDescriptor.Divine)) != SpellDescriptor.None)
        {
            return true;
        }
        foreach (BaseDamage item in evt.DamageBundle)
        {
            if (item is EnergyDamage energyDamage && (energyDamage.EnergyType == DamageEnergyType.Holy || energyDamage.EnergyType == DamageEnergyType.PositiveEnergy))
            {
                return true;
            }
        }
        return false;
    }

    private static ModifierDescriptor ParseModifierDescriptor(string s, ModifierDescriptor fallback)
    {
        if (!string.IsNullOrEmpty(s) && Enum.TryParse<ModifierDescriptor>(s, ignoreCase: true, out var result))
        {
            return result;
        }
        return fallback;
    }

    private static bool IsStandardElement(DamageEnergyType et)
    {
        if (et != 0 && et != DamageEnergyType.Cold && et != DamageEnergyType.Electricity && et != DamageEnergyType.Acid)
        {
            return et == DamageEnergyType.Sonic;
        }
        return true;
    }

    private static DamageEnergyType ParseEnergyType(string s, DamageEnergyType fallback)
    {
        if (!string.IsNullOrEmpty(s) && Enum.TryParse<DamageEnergyType>(s, ignoreCase: true, out var result))
        {
            return result;
        }
        return fallback;
    }

    private static SavingThrowType? ParseSaveType(string s)
    {
        if (string.IsNullOrEmpty(s) || string.Equals(s, "None", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        if (Enum.TryParse<SavingThrowType>(s, ignoreCase: true, out var result))
        {
            return result;
        }
        return null;
    }

    private static DiceType ReadDiceType(MechanicDef mechanic)
    {
        if (!Enum.TryParse<DiceType>("D" + mechanic.Int("sides", 6), out var result))
        {
            return DiceType.D6;
        }
        return result;
    }

    private static BaseDamage CreateBaseDamage(int dice, DiceType dt, string dmgType, bool igRes, bool igImm)
    {
        if (string.Equals(dmgType, "Force", StringComparison.OrdinalIgnoreCase) || string.Equals(dmgType, "Sonic/Force", StringComparison.OrdinalIgnoreCase) || string.Equals(dmgType, "SonicOrForce", StringComparison.OrdinalIgnoreCase))
        {
            return new ForceDamage(new ModifiableDiceFormula(new DiceFormula(dice, dt)), 0);
        }
        if (string.Equals(dmgType, "Direct", StringComparison.OrdinalIgnoreCase) || string.Equals(dmgType, "Poison", StringComparison.OrdinalIgnoreCase))
        {
            return new DirectDamage(new DiceFormula(dice, dt));
        }
        if (string.Equals(dmgType, "Elemental", StringComparison.OrdinalIgnoreCase))
        {
            DamageEnergyType[] array = new DamageEnergyType[4]
            {
                DamageEnergyType.Fire,
                DamageEnergyType.Cold,
                DamageEnergyType.Electricity,
                DamageEnergyType.Acid
            };
            DamageEnergyType energyType = array[UnityEngine.Random.Range(0, array.Length)];
            return new EnergyDamage(new DiceFormula(dice, dt), 0, energyType)
            {
                IgnoreReduction = igRes,
                IgnoreImmunities = igImm
            };
        }
        DamageEnergyType energyType2 = ParseEnergyType(dmgType, DamageEnergyType.Holy);
        return new EnergyDamage(new DiceFormula(dice, dt), 0, energyType2)
        {
            IgnoreReduction = igRes,
            IgnoreImmunities = igImm
        };
    }

    private static void AddConfiguredDamage(RulePrepareDamage evt, int dice, DiceType dt, string dmgType, bool igRes, bool igImm)
    {
        evt.Add(CreateBaseDamage(dice, dt, dmgType, igRes, igImm));
    }
    // Resolved from the loaded blueprints; active facts, never expected scores, gate combat effects.
    private static readonly BlueprintGuid RingId = BlueprintGuid.Parse("1120cf806232531f869925e7aa12b082");
    private static readonly BlueprintGuid ScarfId = BlueprintGuid.Parse("f1b125751eb55c52a952a6cc19cea8b5");
    private static readonly BlueprintGuid FateId = BlueprintGuid.Parse("08eba577806847ac9a814694013f7783");
    private static readonly BlueprintGuid WillDown = BlueprintGuid.Parse("4de0f169a52148b690214acfbed79400");
    private static readonly BlueprintGuid Breach = BlueprintGuid.Parse("4de0f169a52148b690214acfbed79401");
    private static readonly BlueprintGuid Mark = BlueprintGuid.Parse("4de0f169a52148b690214acfbed79402");
    private static readonly ConditionalWeakTable<AbilityExecutionContext, object> OwnEcho = new();
    private static readonly BlueprintGuid Thunder = BlueprintGuid.Parse("65ceb930a2a7546a9e502bf966110f58");
    private static readonly BlueprintGuid Nether = BlueprintGuid.Parse("7a4d83b55409517c8a77c94741897991");
    private static readonly Dictionary<UnitEntityData, (int stop, DamageEnergyType type)> Breath = new();
    private static readonly Dictionary<UnitEntityData, int> Rally = new();
    private static readonly HashSet<UnitEntityData> ScarfReady = new();
    private static bool Has(UnitEntityData u, int index) => Resonance.Has(u, index);
    private static EntityFact Source(UnitEntityData u, int index) => GetUnitFact(u, Resonance.Tiers[index].guid);
    private static bool Once(UnitEntityData u, string tag)
    {
        if (PerCombatCounts.ContainsKey((u, tag))) return false;
        PerCombatCounts[(u, tag)] = 1;
        return true;
    }
    private static IEnumerable<UnitEntityData> Allies(UnitEntityData u)
    {
        return GameHelper.GetTargetsAround(u.Position, 30.Feet().Meters, false).Where(t => t != null && !t.State.IsDead && t.IsPlayerFaction && !u.IsEnemy(t) && (u == t || u.IsAlly(t))).Append(u).Distinct().ToArray();
    }
    internal static void ShareShield(UnitEntityData u, int hp)
    {
        var friend = Allies(u).Where(t => t != u && HeroesEquipmentMod.EquipmentMechanics.IsUndeadUnit(t)).OrderBy(t => t.DistanceTo(u.Position)).FirstOrDefault();
        if (friend != null && ConsumePerRoundFlag(u, "sharedCloak")) HeroesEquipmentMod.EquipmentMechanics.GrantTempHp(friend, hp, "SharedCloak");
    }
    private static void Destiny(UnitEntityData u)
    {
        if (!Has(u, 19) || !Once(u, "destiny")) return;
        var bp = GetBuffBp(FateId); if (bp == null) return;
        foreach (var t in Allies(u)) if (t.Buffs.GetBuff(bp) == null) ApplyTimedBuff(t, t, FateId, 100);
    }
    private static void Burst(UnitEntityData u, UnitEntityData center, int feet, int dice, DamageEnergyType type)
    {
        if (_inExtraDamage) return;
        _inExtraDamage = true;
        try
        {
            foreach (var t in GameHelper.GetTargetsAround(center.Position, feet.Feet().Meters, false).ToArray())
                if (t != null && !t.State.IsDead && u.IsEnemy(t) && !u.IsAlly(t))
                    Rulebook.Trigger(new RuleDealDamage(u, t, new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, type)));
        }
        finally { _inExtraDamage = false; }
    }
    private static void NewDamage(RulePrepareDamage evt, UnitEntityData u, UnitEntityData t, RuleAttackRoll roll, ItemEntityWeapon weapon, bool spell)
    {
        bool hit = weapon != null && roll != null && roll.IsHit && !roll.IsFake;
        if (hit && weapon.Blueprint.IsMelee)
        {
            if (ScarfReady.Remove(u) && Resonance.Live(u, ScarfId)) AddConfiguredDamage(evt, 3, DiceType.D6, "Unholy", false, false);
            if (roll.IsCriticalConfirmed && Has(u, 10)) AddConfiguredDamage(evt, 8, DiceType.D6, "Unholy", false, false);
        }
        if (hit && Rally.TryGetValue(u, out int end) && Rally.Remove(u) && CurrentRound(u) < end)
            evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(6, DiceType.D6)), 0, PhysicalDamageForm.Slashing));
        if (hit && t.HPLeft * 2 < t.MaxHP && Has(u, 27) && t.Buffs.GetBuff(GetBuffBp(Mark)) != null && ConsumePerRoundFlag(u, "execution"))
            AddConfiguredDamage(evt, 10, DiceType.D6, "Force", false, false);
        if ((hit || spell) && Breath.TryGetValue(u, out var b) && CurrentRound(u) < b.stop && Has(u, 31) && ConsumePerRoundFlag(u, "dragonBoon"))
            evt.Add(new EnergyDamage(new DiceFormula(10, DiceType.D6), 0, b.type));
    }
    private static void NewAfterDamage(RuleDealDamage evt, UnitEntityData u, UnitEntityData t, bool kill, BlueprintAbility spell, ItemEntityWeapon weapon)
    {
        if (kill && !t.IsSummoned())
        {
            if (Has(u, 6) && Once(u, "eternal"))
            {
                RestoreHighestExpendedSpellSlot(u, 9);
                foreach (var ally in Allies(u)) if (HeroesEquipmentMod.EquipmentMechanics.IsUndeadUnit(ally)) GameHelper.HealDamage(u, ally, 80, Source(u, 6));
            }
            if (Has(u, 23) && ConsumePerRoundFlag(u, "rally"))
                foreach (var ally in Allies(u)) Rally[ally] = CurrentRound(ally) + 1;
        }
        if (spell != null && spell.Type == AbilityType.Spell && spell.School == SpellSchool.Necromancy && Resonance.Live(u, ScarfId) && ConsumePerRoundFlag(u, "scarf"))
            ScarfReady.Add(u);
        if (weapon != null && evt.AttackRoll != null && evt.AttackRoll.IsHit && !evt.AttackRoll.IsFake)
        {
            if (!kill && evt.AttackRoll.IsTargetFlatFooted && Has(u, 26) && ConsumePerRoundFlag(u, "shadowMark")) ApplyTimedBuff(t, u, Mark, 2);
            if (weapon.Blueprint.IsMelee && (kill || evt.AttackRoll.IsCriticalConfirmed) && Has(u, 11) && ConsumePerRoundFlag(u, "terror"))
            {
                GameHelper.HealDamage(u, u, 40, Source(u, 11)); Burst(u, u, 15, 8, DamageEnergyType.NegativeEnergy);
            }
        }
        if (evt.ResultList == null || !Has(u, 30)) return;
        foreach (var hit in evt.ResultList) if (hit.FinalValue > 0 && hit.Source is EnergyDamage energy && IsStandardElement(energy.EnergyType))
            {
                if (ConsumePerRoundFlag(u, "elementEcho")) Burst(u, t, 10, 6, energy.EnergyType);
                break;
            }
    }

}
