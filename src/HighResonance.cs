using System.Linq;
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
    private static bool At(Unit u,int s,int n) => Resonance.At(u,s,n);
    private static EntityFact TopSource(Unit u,int s,int n) => Resonance.LiveFact(u,Resonance.SetTiers(s)[n/2-1].guid);

    internal static int Archery(WeaponCategory category) => category switch
    {
        WeaponCategory.Longbow or WeaponCategory.Shortbow => 1,
        WeaponCategory.HeavyCrossbow or WeaponCategory.LightCrossbow => 2,
        _ => 0
    };

    private static int MainHand(Unit u) => u.Body.PrimaryHand.MaybeWeapon is { } weapon ? Archery(weapon.Blueprint.Category) : 0;

    internal static void ExtraAttacks(RuleCalculateAttacksCount e)
    {
        var u = e.Initiator;
        if (u?.IsPlayerFaction != true) return;
        if (At(u,5,12))
        {
            e.Result.PrimaryHand.AdditionalAttacks++;
            if (Dual(u)) e.Result.SecondaryHand.AdditionalAttacks++;
        }
        if (At(u,7,12) && MainHand(u)==1) e.Result.PrimaryHand.AdditionalAttacks += 2;
    }

    [HarmonyPatch(typeof(Kingmaker.Controllers.Combat.UnitCombatState),"CanAttackOfOpportunity",MethodType.Getter)]
    private static class Rout
    {
        static void Postfix(Kingmaker.Controllers.Combat.UnitCombatState __instance, ref bool __result)
        {
            if (Main.Enabled && __result && Gear(__instance.Unit,"Rout")) __result = false;
        }
    }

    [HarmonyPatch(typeof(UnitPartConcealment),nameof(UnitPartConcealment.Calculate),
        new Type[]{typeof(Unit),typeof(Unit),typeof(bool)})]
    private static class Shadows
    {
        static void Postfix(Unit __0, Unit __1, bool __2, ref Concealment __result)
        {
            if (Main.Enabled && __2 && __0 != null && At(__1,5,12) && __0.IsEnemy(__1) &&
                !__0.State.HasConditionAndItWorksOnTarget(UnitCondition.TrueSeeing,__1))
                __result = Concealment.Total;
        }
    }

    [HarmonyPatch(typeof(RuleAttackRoll), nameof(RuleAttackRoll.OnTrigger))]
    private static class Precision
    {
        static void Prefix(RuleAttackRoll __instance)
        {
            if (Main.Enabled && At(__instance.Initiator,5,10)) __instance.ImmuneToSneakAttack = false;
        }
    }

    [HarmonyPatch(typeof(AddImmunityToPrecisionDamage),nameof(AddImmunityToPrecisionDamage.OnEventAboutToTrigger),
        new Type[]{typeof(RuleCalculateDamage)})]
    private static class PiercePrecision
    {
        static bool Prefix(RuleCalculateDamage __0) => !Main.Enabled || !At(__0.Initiator,5,10);
    }

    private static void WeaponExtras(RulePrepareDamage e,RuleAttackRoll r,ItemEntityWeapon w)
    {
        var u = e.Initiator;
        var t = e.Target;
        bool ranged = w.Blueprint.IsRanged;
        bool hat = ranged && MainHand(u)==2 && Gear(u,"captains-hat") && u.DistanceTo(t.Position)<=60.Feet().Meters;
        bool gloves = ranged && Gear(u,"snatching-gloves");
        bool shadow = At(u,5,10);
        if ((shadow || gloves || hat) && !r.IsSneakAttackUsed && !r.FortificationNegatesSneakAttack &&
            (r.IsSneakAttack || !r.ImmuneToSneakAttack && (r.IsTargetFlatFooted || t.CombatState.IsFlanked)
            && (hat || gloves && u.DistanceTo(t.Position)<=30.Feet().Meters || shadow && !ranged)))
        {
            int dice = (shadow?4:0)+(gloves?2:0);
            if (!r.IsSneakAttack && hat) dice += u.Stats.SneakAttack;
            if (dice>0)
            {
                var sneak = Physical(dice,Form.Piercing);
                sneak.Precision = sneak.Sneak = true;
                e.Add(sneak);
            }
        }
        if (w.Blueprint.IsMelee && At(u,9,10))
        {
            int amount = 2*Stack(u,"Charge",20);
            if (amount>0)
            {
                e.Add(new EnergyDamage(default(DiceFormula),amount,Energy.Electricity){IgnoreReduction=true,IgnoreImmunities=At(u,9,12)});
                e.Add(new ForceDamage(new ModifiableDiceFormula(default(DiceFormula)),amount));
            }
        }
        if (!ranged || Archery(w.Blueprint.Category)==0) return;
        if (Gear(u,"treeborn-quiver"))
        {
            e.Add(Physical(0,Form.Piercing,bonus:4));
            e.Add(Element(2,Energy.Acid));
        }
        if (!At(u,7,12)) return;
        if (MainHand(u)==1 && !Crossbow(w))
        {
            int bonus = 8*Turn(u).arrows++;
            if (bonus == 0) return;
            e.Add(Physical(0,Form.Piercing,true,bonus:bonus));
            e.Add(new ForceDamage(new ModifiableDiceFormula(default(DiceFormula)),bonus));
        }
        else if (MainHand(u)==2 && Crossbow(w))
        {
            int amount = Rulebook.Trigger(new RuleRollDice(u,new DiceFormula(4,DiceType.D6))).Result;
            e.Add(Physical(0,Form.Piercing,true,bonus:amount));
            Around(u,t,15,x => Strike(u,x,Physical(0,Form.Piercing,true,bonus:amount)),int.MaxValue,true);
        }
    }

    private static void MeleeFinish(Unit u,Unit t,ItemEntityWeapon w,bool kill,bool critical)
    {
        if (_inExtraAttack) return;
        bool death = (kill || critical) && At(u,1,12) && First(u,"evernight");
        bool cleave = kill && At(u,4,12) && First(u,"warGod");
        if (!death && !cleave) return;
        if (death) GrantTempHp(u,80,"Evernight");
        if (cleave)
        {
            using var allies = Allies(u);
            foreach (var ally in allies.Items) Timed(u,ally,"WarCry",1);
        }
        float reach = u.Descriptor.GetWeaponRange(w.Blueprint).Meters;
        using var enemies = CombatBuffer<Unit>.CopyDistinct(GameHelper.GetTargetsAround(u.Position,Math.Max(reach,15.Feet().Meters),false));
        foreach (var x in enemies.Items.OrderBy(x => x == null ? float.MaxValue : x.DistanceTo(u.Position)))
        {
            if (x == null || x.State.IsDead || x.State.MarkedForDeath || !u.IsEnemy(x) || u.IsAlly(x)) continue;
            if (death && x.DistanceTo(u.Position)<=15.Feet().Meters)
            {
                death=false;
                TriggerFreeExtraAttack(u,x,w);
            }
            if (cleave && x!=t && !x.State.IsDead && u.IsUnitInRange(x.Position,reach+x.Corpulence))
            {
                cleave=false;
                TriggerFreeExtraAttack(u,x,w);
            }
            if (!death && !cleave) break;
        }
    }

    private static void BestRoll(RuleRollD20 e)
    {
        var u=e.Initiator;
        if (u?.IsPlayerFaction != true || e.IsFake || e.Rerolls?.Count>0) return;
        var parent=Rulebook.CurrentContext?.PreviousEvent;
        if (parent is RuleSavingThrow && At(u,3,10)) e.AddReroll(1,true,TopSource(u,3,10));
        if (parent is RuleInitiativeRoll && At(u,8,10)) e.AddReroll(1,true,TopSource(u,8,10));
        if (parent is RuleSpellResistanceCheck check && check.Context?.SourceAbilityContext is { } context &&
            casts.TryGetValue(context,out var state) && state.divine) e.AddReroll(1,true,TopSource(u,8,10));
    }

    private static readonly StatType[] Abilities = {StatType.Strength,StatType.Dexterity,StatType.Constitution,
        StatType.Intelligence,StatType.Wisdom,StatType.Charisma};

    private static void SyncDragon(Unit u)
    {
        bool enabled=At(u,6,12);
        StatType highest=StatType.Strength;
        int score=int.MinValue;
        foreach (var stat in Abilities)
        {
            int value=u.Stats.GetAttribute(stat);
            if (Gear(u,"Dragon"+stat)) value-=6;
            if (value>score) { highest=stat; score=value; }
        }
        foreach (var stat in Abilities) Sustain(u,"Dragon"+stat,enabled && highest==stat);
    }
}
