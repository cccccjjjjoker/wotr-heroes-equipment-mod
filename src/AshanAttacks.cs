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
    private static bool Judged(Unit t) => IsEvilUnit(t) || Chaotic(t);
    private static bool Chaotic(Unit t) => t.Descriptor.Alignment.ValueRaw.HasComponent(AlignmentComponent.Chaotic);
    private static bool DexBlade(Unit u, ItemEntityWeapon weapon) =>
        weapon?.Blueprint.Category == WeaponCategory.Scimitar && Has(u, 24) && u.Stats.Dexterity.Bonus > u.Stats.Strength.Bonus;
    private static bool Crossbow(ItemEntityWeapon w) => w.Blueprint.Category is WeaponCategory.LightCrossbow or WeaponCategory.HeavyCrossbow;

    internal static void AshanBefore(RuleCalculateAttackBonusWithoutTarget e)
    {
        if (e.Initiator?.IsPlayerFaction == true && DexBlade(e.Initiator, e.Weapon)) e.AttackBonusStat = StatType.Dexterity;
    }

    internal static void AshanBefore(RuleCalculateWeaponStats e)
    {
        var w = e.Weapon;
        var u = e.Initiator;
        if (w == null || u?.IsPlayerFaction != true) return;
        if (DexBlade(u, w)) e.OverrideDamageBonusStat(StatType.Dexterity);
        if (w.Blueprint.IsRanged && Has(u, 34)) e.CriticalEdgeBonus++;
        if (W(w, "dwarven-shield")) e.IncreaseWeaponSize(1);
        if (W(w, "hollow-reaper-scythe") || W(w, "crimson-scythe")) e.CriticalEdgeBonus += 2;
        if (W(w, "blackshard-dead-knight") || W(w, "axe-of-mountain-lords") || W(w, "emerald-yumi-bow")) e.CriticalEdgeBonus++;
        if (W(w, "avatar-of-war-glaive"))
        {
            e.CriticalEdgeBonus++;
            e.AdditionalCriticalMultiplier.Add(Mod.UntypedStackable, -1);
        }
        if (w.Blueprint.IsRanged)
        {
            if (Has(u, 32)) e.AddDamageModifier(4, Source(u, 32), Mod.UntypedStackable);
            if (Gear(u, "ring-of-swiftness")) e.AddDamageModifier(4, Origin(u, "ring-of-swiftness"), Mod.Circumstance);
            if (Crossbow(w) && Gear(u, "winterwind-bracers"))
                e.AddDamageModifier(u.Stats.Dexterity.Bonus, Origin(u, "winterwind-bracers"), Mod.UntypedStackable);
        }
        if (w.Blueprint.IsMelee)
        {
            if (Gear(u, "gauntlets-of-giant-slayer")) e.AddDamageModifier(4, Origin(u, "gauntlets-of-giant-slayer"), Mod.Circumstance);
            if (Gear(u, "gauntlets-of-the-minotaur")) e.AddDamageModifier(3, Origin(u, "gauntlets-of-the-minotaur"), Mod.Competence);
        }
    }

    internal static void AshanBefore(RuleCalculateAttackBonus e)
    {
        var u = e.Initiator;
        var w = e.Weapon;
        if (w == null || u?.IsPlayerFaction != true) return;
        void Bonus(string key, int amount, Mod desc)
        {
            if (Gear(u, key)) e.AddModifier(amount, Origin(u, key), desc);
        }
        if (w.Blueprint.IsRanged)
        {
            if (W(w, "emerald-yumi-bow") || W(w, "ideal-crossbow") && Turn(u).firstShot)
                e.IgnoreRangedPenalty = true;
            if (Has(u, 32)) e.AddModifier(2, Source(u, 32), Mod.UntypedStackable);
            Bonus("cloak-of-sylanna", 2, Mod.Circumstance);
            Bonus("winterwind-bracers", 3, Mod.Luck);
            Bonus("ideal-crossbow-aura", 3, Mod.Competence);
            int lockOn = Gear(u, "centaurs-bow") ? Stack(u, "Lock", 4) : 0;
            if (lockOn > 0) e.AddModifier(lockOn, Origin(u, ranks["Lock"][lockOn]), Mod.Competence);
        }
        if (w.Blueprint.IsMelee)
        {
            Bonus("gauntlets-of-giant-slayer", 2, Mod.Circumstance);
            if (Dual(u)) Bonus("gauntlets-of-giant-slayer", 2, Mod.UntypedStackable);
            if (Shield(u)) Bonus("titans-gladius", 2, Mod.UntypedStackable);
            if (IsCurrentAttackCharge()) Bonus("knights-honor-lance", 4, Mod.Insight);
            if (W(w, "axe-of-mountain-lords") && Turn(u).mountain) Bonus("axe-of-mountain-lords", 8, Mod.Insight);
            if (W(w, "sword-of-judgement") && e.Target != null && Judged(e.Target)) Bonus("sword-of-judgement", 2, Mod.Sacred);
            if (W(w, "crimson-scythe")) Bonus("crimson-scythe", 2, Mod.Competence);
            if (Gear(u, "bone-boots"))
            {
                if (IsCurrentAttackCharge()) Turn(u).moved = true;
                if (Turn(u).moved) Bonus("bone-boots", 2, Mod.Circumstance);
            }
        }
    }

    internal static void AshanBefore(RuleCalculateAC e)
    {
        var u = e.Target;
        if (u?.IsPlayerFaction != true) return;
        if (e.AttackType.IsTouch())
        {
            if (Has(u, 42)) e.AddModifier(5, Source(u, 42), Mod.UntypedStackable);
            if (Gear(u, "pauldrons-of-the-protector")) e.AddModifier(4, Origin(u, "pauldrons-of-the-protector"), Mod.UntypedStackable);
        }
        if (Shield(u) && Gear(u, "titans-gladius")) e.AddModifier(3, Origin(u, "titans-gladius"), Mod.UntypedStackable);
    }

    internal static void AshanBefore(RuleAttackWithWeapon e)
    {
        var u = e.Initiator;
        if (u?.IsPlayerFaction != true || e.Weapon == null || e.Target == null) return;
        if (e.Weapon.Blueprint.IsRanged && Has(u, 35) && Turn(u).shots++ < 2)
        {
            e.ReplaceAttackType = true;
            e.AttackTypeReplacement = AttackType.RangedTouch;
        }
    }

    internal static void AshanBefore(RuleAttackRoll e)
    {
        if (e.IsFake || e.Target == null || e.Initiator == null) return;
        var w = e.Weapon;
        var u = e.Initiator;
        var t = e.Target;
        bool ranged = e.AttackType is AttackType.Ranged or AttackType.RangedTouch;
        if (t.IsPlayerFaction)
        {
            if (Gear(t, "cloak-of-malassa")) e.SetMissChance(30);
            else if (ranged && Gear(t, "cloak-of-sylanna")) e.SetMissChance(25);
        }
        if (!u.IsPlayerFaction || w == null) return;
        if (W(w, "axe-of-mountain-lords")) Turn(u).mountain = First(u, "mountain");
        int insight = Gear(u, "thunderblades-helmet") || ranged && Gear(u, "all-seeing-crown") ? 4 : 0;
        e.CriticalConfirmationBonus += insight;
        if (Gear(u, "golden-horseshoe")) e.CriticalConfirmationBonus += 3;
        if (w.HoldInTwoHands && Gear(u, "gauntlets-of-the-minotaur")) e.CriticalConfirmationBonus += 3;
        if (ranged && Has(u, 32) && AlreadyTrained(u)) e.CriticalConfirmationBonus += 4;
        if (W(w, "ideal-crossbow")) Turn(u).firstShot = First(u, "ideal");
        if (W(w, "shroomwood-bow")) e.IgnoreConcealment = true;
        else
        {
            bool partial = W(w, "emerald-yumi-bow") || W(w, "moonblade") && !Used(u, "moon") ||
                           W(w, "ideal-crossbow") && Turn(u).firstShot;
            if ((partial || Gear(u, "sextant-of-the-sea-elves-aura")) &&
                UnitPartConcealment.Calculate(u, t, true) == Concealment.Partial && (partial || !MagicalConcealment(t)))
                e.IgnoreConcealment = true;
        }
    }

    private static bool MagicalConcealment(Unit t)
    {
        foreach (var buff in t.Buffs.Enumerable)
            if (buff.Context?.SourceAbility?.Type == AbilityType.Spell &&
                buff.Blueprint.GetComponent<AddConcealment>() != null) return true;
        return false;
    }

    private static bool AlreadyTrained(Unit u)
    {
        var source = Source(u, 32);
        foreach (var component in source.Components)
            if (component.TryGetData<AddParametrizedFeaturesData>(out var data) && data.AppliedFeatures?.Count > 0) return false;
        return true;
    }

    internal static void AshanAfter(RuleAttackRoll e)
    {
        var u = e.Initiator;
        var t = e.Target;
        if (e.IsFake || t?.IsPlayerFaction != true || u == null || !t.IsEnemy(u)) return;
        if (e.IsHit && (e.RuleAttackWithWeapon?.IsAttackOfOpportunity == true || e.AttackType == AttackType.Ranged) &&
            Gear(t, "pauldrons-of-the-protector") && First(t, "parry")) e.AutoMiss = true;
        if (!e.IsHit && Gear(t, "pirate-armour")) Timed(t, t, "Riposte");
        if (!e.AttackType.IsMelee()) return;
        if (Has(t, 41) && First(t, "shock"))
            Around(t, t, 15, x => { Strike(t, x, Element(2, Energy.Electricity, true)); Strike(t, x, Element(2, Energy.Sonic)); Timed(t, x, "Shock"); });
        if (Gear(t, "cloak-of-arkath")) Strike(t, u, Element(4, Energy.Fire));
        if (Gear(t, "flamegold-shield")) { Strike(t, u, Element(4, Energy.Fire, true)); Timed(t, u, "FlameGuard", 1); }
        if (Gear(t, "ribcage-armor") && !Saved(t, u, SavingThrowType.Will)) Timed(t, u, "Shock", 1);
    }

    internal static void AshanAfter(RuleAttackWithWeapon e)
    {
        var u = e.Initiator;
        var t = e.Target;
        var w = e.Weapon;
        var roll = e.AttackRoll;
        if (roll == null || roll.IsFake || u?.IsPlayerFaction != true || t == null || w == null || !u.IsEnemy(t)) return;
        if (!_inExtraAttack && e.IsFullAttack && w.Blueprint.IsRanged && Gear(u, "ring-of-swiftness") && First(u, "swiftShot"))
            TriggerFreeExtraAttack(u, t, w);
        if (!roll.IsHit) return;
        bool crit = roll.IsCriticalConfirmed;
        if (Gear(u, "cloak-of-arkath")) Timed(u, t, "Burn");
        if (Gear(u, "cloak-of-ylath")) Timed(u, t, "Storm");
        if (w.Blueprint.IsRanged)
        {
            if (Gear(u, "boots-of-the-wayfarer") && First(u, "travel")) Timed(u, u, "Travel", 1);
            if (Gear(u, "Forest")) Timed(u, t, "ForestBind", 1);
            if (W(w, "centaurs-bow")) Increase(u, u, "Lock", 4);
            if (W(w, "emerald-yumi-bow") && crit) Timed(u, t, "Emerald");
            if (Has(u, 33) && First(u, "prey")) Timed(u, t, "Prey");
            if (Has(u, 34) && crit) Around(u, t, 15, x => Strike(u, x, Physical(4, Form.Piercing)), 2, true);
            if (W(w, "shroomwood-bow") && First(u, "spore"))
                Around(u, t, 20, x =>
                {
                    bool save = Saved(u, x, SavingThrowType.Fortitude);
                    var acid = Element(5, Energy.Acid, true);
                    if (save) acid.Half.Set(true, Origin(u, "shroomwood-bow"));
                    Strike(u, x, acid);
                    Timed(u, x, "Corrode");
                    if (!save) Timed(u, x, "Slow");
                });
            return;
        }
        if (!w.Blueprint.IsMelee) return;
        if (W(w, "moonblade") && First(u, "moon")) Timed(u, t, "Moon");
        if (W(w, "armageddons-blade") && crit)
            Around(u, t, 20, x => { Strike(u, x, Element(3, Energy.Fire, true)); Strike(u, x, Force(3)); });
        if (W(w, "knights-honor-lance") && e.IsCharge && First(u, "lance"))
        {
            Timed(u, t, "Lance");
            using var allies = Allies(u);
            foreach (var ally in allies.Items) if (ally.DistanceTo(u.Position) <= 15.Feet().Meters) GrantTempHp(ally, 20, "KnightLance");
        }
        if (W(w, "hollow-reaper-scythe"))
        {
            Around(u, t, 10, x =>
            {
                Strike(u, x, new PhysicalDamage(new ModifiableDiceFormula(w.DamageDice), 0, Form.Slashing));
                Strike(u, x, IsUndeadUnit(x) ? Force(3) : Element(3, Energy.NegativeEnergy));
            }, int.MaxValue, true);
            if (First(u, "hollow"))
            {
                Rulebook.Trigger(new RuleHealDamage(u, u, new DiceFormula(3, DiceType.D6), 0) { SourceFact = Origin(u, "hollow-reaper-scythe") });
                Timed(u, t, "Reaper");
            }
        }
        if (W(w, "titan-storm-fauchard") && crit && First(u, "arc"))
            Around(u, t, 30, x => { Strike(u, x, Element(3, Energy.Electricity, true)); Strike(u, x, Element(3, Energy.Sonic)); }, 4);
        if (W(w, "avatar-of-war-glaive") && First(u, "glaive"))
        {
            Timed(u, t, "WarFear"); Timed(u, u, "War"); TriggerFreeExtraAttack(u, t, w);
        }
        if (Gear(u, "shantiri-armor")) GameHelper.HealDamage(u, u, 5, Origin(u, "shantiri-armor"));
        if (Gear(u, "ring-of-haste") && First(u, "hasteMove")) Timed(u, u, "Hurry", 1);
        if (W(w, "titans-gladius") && First(u, "titanCut")) Timed(u, t, "TitanCut");
        if (Has(u, 41))
        {
            bool dual = Dual(u);
            bool off = w == u.Body.SecondaryHand.MaybeWeapon;
            if (dual && !_inExtraAttack && First(u, "secondBlade")) TriggerFreeExtraAttack(u, t, u.Body.SecondaryHand.MaybeWeapon);
            if (!dual && First(u, "cleave")) Around(u, t, 10, x => { Strike(u, x, Element(2, Energy.Electricity, true)); Strike(u, x, Physical(2, Form.Piercing)); });
            if (Has(u, 42)) Increase(u, u, "Charge", 10, dual ? 1 : 2);
            if (Has(u, 43) && First(u, dual && off ? "leftStorm" : "rightStorm"))
            {
                Strike(u, t, Element(dual ? 3 : 6, Energy.Electricity, true)); Strike(u, t, Force(dual ? 3 : 6));
                GameHelper.HealDamage(u, u, dual ? 20 : 40, Source(u, 43));
            }
        }
        RelicHit(e, u, t, w, crit);
    }

    internal static void AshanBefore(RuleRollD20 e)
    {
        if (e.Initiator?.IsPlayerFaction == true && !e.IsFake && Rulebook.CurrentContext?.PreviousEvent is RuleAttackRoll { IsFake: false } && Gear(e.Initiator, "Fortune"))
            e.AddReroll(1, true, Origin(e.Initiator, "Fortune"));
    }

    internal static void AshanAfter(RuleRollD20 e)
    {
        if (e.Initiator?.IsPlayerFaction != true || e.IsFake || e.Result != 1) return;
        if (Rulebook.CurrentContext?.PreviousEvent is RuleAttackRoll { IsFake: false } or RuleSavingThrow &&
            Gear(e.Initiator, "golden-horseshoe") && First(e.Initiator, "horseshoe")) e.Reroll(Origin(e.Initiator, "golden-horseshoe"), false);
    }
}
