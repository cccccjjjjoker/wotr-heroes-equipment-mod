using System.Linq;
using Kingmaker.ElementsSystem;
using Kingmaker.UnitLogic.Mechanics;
using HarmonyLib;
using HeroesEquipmentMod;
using Main = HeroesEquipmentMod.Main;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Selection;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Designers;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.Items;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using Unit = Kingmaker.EntitySystem.Entities.UnitEntityData;
using Energy = Kingmaker.Enums.Damage.DamageEnergyType;
using Mod = Kingmaker.Enums.ModifierDescriptor;
using Form = Kingmaker.Enums.Damage.PhysicalDamageForm;

namespace HeroesEquipmentExpansion;

internal sealed partial class ExpansionMechanics
{
    internal static DiceType Upgrade(DiceType die,bool gold,out int perDie)
    {
        var floor=gold ? DiceType.D10 : DiceType.D8;
        perDie=die>=floor ? 1 : 0;
        return die>=floor ? die : floor;
    }

    private static bool WordDamage(BlueprintAbility b) => b!=null && (Word(b) || (b.SpellDescriptor & AlignmentWords)!=0);
    private static bool Consecrated(BlueprintAbility b, AbilityExecutionContext context) =>
        b!=null && (Word(b) || (b.SpellDescriptor & (SpellDescriptor.Sonic|SpellDescriptor.Divine))!=0 ||
                    SacredArms.Divine(context?.Ability?.Spellbook));

    internal static void CelestialDamage(RulePrepareDamage e)
    {
        var u=e.Initiator;
        if (_inExtraDamage || EquipmentMechanics.InExtraDamage || e.ParentRule.IsFake || u?.IsPlayerFaction!=true ||
            e.Target==null || !u.IsEnemy(e.Target) || e.ParentRule.AttackRoll?.IsFake==true ||
            e.ParentRule.SourceAbility?.Type!=AbilityType.Spell && e.ParentRule.AttackRoll?.Weapon==null) return;
        foreach (var ally in Game.Instance.Player.PartyAndPets)
            if (ally!=null && !ally.State.IsDead && At(ally,3,12) && u.DistanceTo(ally.Position)<=30.Feet().Meters)
            {
                e.Add(Element(4,Energy.Holy));
                break;
            }
    }

    // Run after prepare, before immunity, reduction and dice rolls. Retain
    // native metamagic, critical, save, source and existing dice modifiers.
    [HarmonyPatch(typeof(RuleCalculateDamage),nameof(RuleCalculateDamage.OnTrigger))]
    private static class RollDamage
    {
        [HarmonyPriority(Priority.Last)]
        static void Prefix(RuleCalculateDamage __instance)
        {
            var e=__instance;
            var hit=e.ParentRule;
            var u=e.Initiator;
            var t=e.Target;
            if (!Main.Enabled || hit.IsFake || hit.AttackRoll?.IsFake==true || u?.IsPlayerFaction!=true || t==null) return;
            bool secondary=_inExtraDamage || EquipmentMechanics.InExtraDamage;
            var bp=hit.SourceAbility ?? (!secondary && hit.AttackRoll?.Weapon==null ? hit.Reason?.Context?.SourceAbility : null);
            bool spell=bp?.Type==AbilityType.Spell;
            bool weapon=hit.AttackRoll?.Weapon!=null && !spell;
            var ctx=hit.Reason?.Context?.SourceAbilityContext;
            bool dragon=At(u,6,10), gold=At(u,6,12);
            bool sanctum=spell && At(u,8,12) && Consecrated(bp,ctx);
            bool flame=dragon && Gear(u,"HolyFlameBuff");
            bool word=spell && At(u,8,8) && WordDamage(bp);
            bool penetration=weapon && (At(u,4,10) || hit.AttackRoll.Weapon.Blueprint.IsRanged && At(u,7,10));
            int percent=0;
            if (weapon && At(u,5,12) && t.Buffs.GetBuff(GetBuffBp(Mark))!=null) percent+=25;
            if (weapon && Gear(u,"WarCry")) percent+=20;
            if (spell && Gear(t,"ArcaneExposure")) percent+=20;
            bool titan=At(u,9,10);
            if (!dragon && !sanctum && !word && !penetration && !titan && percent==0) return;
            var source=dragon ? TopSource(u,6,gold?12:10) : null;
            var type=sanctum || !IsEvilUnit(u) ? Energy.Holy : Energy.Unholy;
            List<BaseDamage> replace=null;
            foreach (var d in e.DamageBundle)
            {
                bool elemental=d is EnergyDamage elem && (IsStandardElement(elem.EnergyType) || elem.EnergyType==Energy.Sonic);
                if (percent!=0) d.BonusPercent+=percent;
                if (penetration && d is PhysicalDamage) d.IgnoreReduction=true;
                if (titan && d is EnergyDamage { EnergyType:Energy.Electricity })
                {
                    d.IgnoreReduction=true;
                    if (At(u,9,12)) d.IgnoreImmunities=true;
                }
                if (word && elemental) d.IgnoreReduction=d.IgnoreImmunities=true;
                if (dragon && (spell || gold && weapon && elemental) && !d.Precision && !d.Sneak)
                {
                    var dice=d.Dice.ModifiedValue;
                    if (dice.Rolls>0 && (int)dice.Dice>1)
                    {
                        var value=Upgrade(dice.Dice,gold,out int plus);
                        if (plus!=0) d.AddModifier(dice.Rolls,source);
                        else d.Dice.Modify(new DiceFormula(dice.Rolls,value),source);
                    }
                }
                if (!sanctum && !(flame && (spell || elemental))) continue;
                d.IgnoreReduction=d.IgnoreImmunities=true;
                d.ResetDecline();
                if (d is EnergyDamage energy) energy.ReplaceEnergy(type);
                else (replace ??= new()).Add(d);
            }
            if (replace==null) return;
            foreach (var d in replace)
            {
                var holy=new EnergyDamage(d.Dice,0,type){SourceFact=d.SourceFact};
                holy.CopyFrom(d);
                e.Remove(x=>ReferenceEquals(x,d));
                e.AddUnsafe(holy);
            }
        }
    }

    internal static void Exposure(RuleSavingThrow save)
    {
        var ctx=save.Reason?.Context;
        var u=ctx?.MaybeCaster;
        if (!save.Success && ctx?.SourceAbility?.Type==AbilityType.Spell && At(u,2,12) && u.IsEnemy(save.Initiator))
            Timed(u,save.Initiator,"ArcaneExposure");
    }

    // Cast completion can precede projectile impacts. Sum only the root spell's
    // direct hits, rounding once after the final ray, then drop the record.
    private sealed class Echo
    {
        internal Unit Primary;
        internal int Damage;
        internal bool Pending;
    }
    private static readonly ConditionalWeakTable<AbilityExecutionContext,Echo> echoes = new();
    internal static int EchoDamage(int total) => Math.Max(0,total / 2);

    [HarmonyPatch(typeof(Kingmaker.Controllers.AbilityExecutionProcess), "Tick")]
    private static class FinishEcho
    {
        static void Postfix(Kingmaker.Controllers.AbilityExecutionProcess __instance)
        {
            if (Main.Enabled && __instance.IsEnded) CompleteEcho(__instance.Context);
        }
    }

    private static void CompleteEcho(AbilityExecutionContext ctx)
    {
        if (!echoes.TryGetValue(ctx, out var echo) || !echo.Pending) return;
        echoes.Remove(ctx);
        var u = ctx.MaybeCaster;
        var t = echo.Primary;
        if (u == null || t == null || t.State.IsDead || !u.IsEnemy(t)) return;
        int amount = EchoDamage(echo.Damage);
        if (amount > 0)
            Strike(u,t,new ForceDamage(new ModifiableDiceFormula(DiceFormula.Zero), amount));
        else if (echo.Damage == 0 && !ctx.AbilityBlueprint.ElementsArray.Any(x => x is Kingmaker.UnitLogic.Mechanics.Actions.ContextActionDealDamage))
        {
            // Control spells have no damage packet. Use half a d6 per caster level.
            var force = Force(Math.Max(1,ctx.Params.CasterLevel));
            force.Half.Set(true,TopSource(u,2,10));
            Strike(u,t,force);
        }
    }

    private static void SpellAftermath(RuleDealDamage e,Unit u,Unit t,BlueprintAbility b)
    {
        if (At(u,2,12)) Timed(u,t,"ArcaneExposure");
        var ctx=e.Reason?.Context?.SourceAbilityContext;
        if (ctx != null && echoes.TryGetValue(ctx,out var echo) && echo.Primary == t && ctx.AbilityBlueprint == b)
            echo.Damage += e.Result;
        if (!At(u,8,12) || !Consecrated(b,ctx) || e.Result<2) return;
        using var allies=Allies(u);
        var fact=TopSource(u,8,12);
        foreach (var ally in allies.Items)
        {
            int amount=e.Result/2;
            int excess=amount-Math.Max(0,ally.MaxHP-ally.HPLeft);
            GameHelper.HealDamage(u,ally,amount,fact);
            if (excess>0) GrantTempHp(ally,excess,"Sanctum");
        }
    }

    private static readonly UnitCondition[] Purified = {UnitCondition.Paralyzed,UnitCondition.Stunned,
        UnitCondition.Confusion,UnitCondition.Frightened,UnitCondition.Shaken,UnitCondition.Blindness};
    private const SpellDescriptor Cleanse = SpellDescriptor.Paralysis | SpellDescriptor.Stun | SpellDescriptor.Confusion |
        SpellDescriptor.Fear | SpellDescriptor.Frightened | SpellDescriptor.Shaken | SpellDescriptor.Blindness;

    [HarmonyPatch(typeof(RuleHealDamage),nameof(RuleHealDamage.OnTrigger))]
    private static class SanctumCleanse
    {
        static void Prefix(RuleHealDamage __instance, out bool __state)
        {
            var e=__instance;
            __state=Main.Enabled && !e.IsFake && !e.Interrupted && e.SourceFact==null && At(e.Initiator,8,12) &&
                e.Reason?.Context?.SourceAbility?.Type==AbilityType.Spell && !e.Initiator.IsEnemy(e.Target);
            if (__state) e.CalculationType.Set(DamageCalculationType.Maximized,TopSource(e.Initiator,8,12));
        }
        static void Postfix(RuleHealDamage __instance, bool __state)
        {
            if (!__state || __instance.Interrupted) return;
            var t=__instance.Target;
            foreach (var buff in t.Buffs.Enumerable.ToArray())
                if (buff.Blueprint.Harmful && (((buff.Context?.SpellDescriptor ?? 0) & Cleanse)!=0 ||
                    buff.Blueprint.GetComponents<AddCondition>().Any(c=>Purified.Contains(c.Condition)))) buff.Remove();
            foreach (var condition in Purified) t.State.RemoveConditionAll(condition);
            foreach (var stat in Abilities) if (t.Stats.GetAttribute(stat).Damage>0) t.Stats.GetAttribute(stat).Damage=0;
        }
    }

    [HarmonyPatch(typeof(Kingmaker.UnitLogic.Mechanics.Conditions.ContextConditionAlignment),"CheckCondition")]
    private static class WordAlignment
    {
        static void Postfix(Kingmaker.UnitLogic.Mechanics.Conditions.ContextConditionAlignment __instance,ref bool __result)
        {
            if (!Main.Enabled || __instance.CheckCaster) return;
            var current=ContextData<Kingmaker.UnitLogic.Mechanics.MechanicsContext.Data>.Current;
            var ctx=current?.Context;
            var u=ctx?.MaybeCaster;
            if (ctx?.SourceAbility?.Type==AbilityType.Spell && WordDamage(ctx.SourceAbility) && At(u,8,8) &&
                current.CurrentTarget?.Unit is { } t && u.IsEnemy(t) && !u.IsAlly(t)) __result=!__instance.Not;
        }
    }

    private static readonly ConditionalWeakTable<AbilityExecutionContext,HashSet<Unit>> judged = new();
    [HarmonyPatch(typeof(Kingmaker.UnitLogic.Abilities.Components.AbilityEffectRunAction),"Apply")]
    private static class WordJudgment
    {
        static void Prefix(AbilityExecutionContext __0, TargetWrapper __1)
        {
            var u=__0?.MaybeCaster;
            var t=__1?.Unit;
            if (!Main.Enabled || t==null || !At(u,8,8) || __0.SourceAbility?.Type!=AbilityType.Spell ||
                !WordDamage(__0.SourceAbility) || !u.IsEnemy(t) || u.IsAlly(t) || t.State.IsDead) return;
            const SpellDescriptor descriptors=SpellDescriptor.MindAffecting|SpellDescriptor.Blindness|SpellDescriptor.Paralysis;
            bool immune=t.State.HasConditionImmunity(UnitCondition.Blindness) || t.State.HasConditionImmunity(UnitCondition.Paralyzed) ||
                t.Get<UnitPartSpellResistance>()?.Immunities.Any(x=>(x.SpellDescriptor & descriptors)!=0)==true ||
                t.Facts.List.Any(f=>f.IsActive && f.Blueprint.name.IndexOf("Deaf",StringComparison.OrdinalIgnoreCase)>=0 &&
                    f.Blueprint.name.IndexOf("Immun",StringComparison.OrdinalIgnoreCase)>=0);
            if (!immune || !judged.GetOrCreateValue(__0).Add(t)) return;
            Timed(u,t,"Judgment");
            Strike(u,t,Element(Math.Max(1,__0.Params.CasterLevel),Energy.Holy,true));
        }
    }
}

