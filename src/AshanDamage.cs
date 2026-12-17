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
    private static bool Used(Unit u, string key)
    {
        CheckRoundRollover(u);
        return PerRoundFlags.Contains(u, new PerRoundKey(key));
    }
    private static bool Saved(Unit u, Unit t, SavingThrowType type) => Rulebook.Trigger(new RuleSavingThrow(t, type,
        10 + u.Descriptor.Progression.CharacterLevel / 2 + Math.Max(0, u.Stats.GetAttribute(GetBestCombatOrMentalStat(u)).Bonus))).Success;
    private static EnergyDamage Element(int dice, Energy type, bool pierce = false) =>
        new(new DiceFormula(dice, DiceType.D6), 0, type) { IgnoreReduction = pierce, IgnoreImmunities = pierce };
    private static ForceDamage Force(int dice) => new(new ModifiableDiceFormula(new DiceFormula(dice, DiceType.D6)), 0);
    private static PhysicalDamage Physical(int dice, Form form, bool ignore = false, DiceType die = DiceType.D6, int bonus = 0) =>
        new(new ModifiableDiceFormula(new DiceFormula(dice, die)), bonus, form) { IgnoreReduction = ignore };
    private static void Strike(Unit u, Unit t, BaseDamage damage)
    {
        if (_inExtraDamage || t == null || t.State.IsDead) return;
        try
        {
            _inExtraDamage = true;
            Rulebook.Trigger(new RuleDealDamage(u, t, damage));
        }
        finally { _inExtraDamage = false; }
    }
    private static void Around(Unit u, Unit center, int feet, Action<Unit> hit, int limit = int.MaxValue, bool skipCenter = false)
    {
        if (_inExtraDamage) return;
        if (!skipCenter && u.IsEnemy(center) && !center.State.IsDead) { hit(center); limit--; }
        using var units = CombatBuffer<Unit>.CopyDistinct(GameHelper.GetTargetsAround(center.Position, feet.Feet().Meters, false));
        foreach (var t in units.Items)
        {
            if (limit <= 0) break;
            if (t == null || t == center || t.State.IsDead || !u.IsEnemy(t) || u.IsAlly(t)) continue;
            hit(t); limit--;
        }
    }
    private static void Blast(Unit u, Unit center, int range, int dice, Energy energy) =>
        Around(u, center, range, x => Strike(u, x, Element(dice, energy, true)));

    private static readonly BlueprintGuid ascFire = BlueprintGuid.Parse("dc9bc78e5ef2ed6459343350fbe883bc");
    private static readonly BlueprintGuid ascStorm = BlueprintGuid.Parse("7bf39f8d76f8c9441896222128f1673a");
    private static readonly BlueprintGuid power = BlueprintGuid.Parse("bfe8300529214c7ca4ae0024f834f085");
    private static bool Cursed(Unit t)
    {
        if (t.State.HasCondition(UnitCondition.Shaken) || t.State.HasCondition(UnitCondition.Fatigued) ||
            t.State.HasCondition(UnitCondition.Blindness) || t.Get<UnitPartNegativeLevels>()?.Count > 0 || Gear(t, "Curse")) return true;
        foreach (var b in t.Buffs.Enumerable)
            if (((b.Context?.SpellDescriptor ?? SpellDescriptor.None) & SpellDescriptor.Curse) != 0) return true;
        return false;
    }
    private static bool Bleeding(Unit t)
    {
        foreach (var b in t.Buffs.Enumerable)
            if (b.Blueprint.name.IndexOf("Bleed", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    internal static void AshanBefore(RulePrepareDamage e)
    {
        var u = e.Initiator;
        var t = e.Target;
        var r = e.ParentRule?.AttackRoll;
        var w = r?.Weapon;
        if (_inExtraDamage || e.ParentRule?.IsFake != false || r == null || r.IsFake || !r.IsHit || w == null ||
            u?.IsPlayerFaction != true || t == null || !u.IsEnemy(t)) return;
        bool crit = r.IsCriticalConfirmed;
        bool charge = r.RuleAttackWithWeapon?.IsCharge == true;
        bool ranged = r.AttackType is AttackType.Ranged or AttackType.RangedTouch;
        void Precision(int dice)
        {
            var p = Physical(dice, Form.Piercing); p.Precision = true; e.Add(p);
        }
        if (ranged)
        {
            if (W(w, "marksman-crossbow")) Precision(1);
            if (W(w, "emerald-yumi-bow")) e.Add(Physical(2, Form.Piercing, true));
            if (Gear(u, "sea-elfs-charm")) e.Add(Force(2));
            if (Gear(u, "Forest")) e.Add(Physical(1, Form.Piercing));
            if (crit && Has(u, 34)) e.Add(Physical(6, Form.Piercing));
            if (Has(u, 35) && Gear(t, "Prey")) e.Add(Force(4));
            if (W(w, "ideal-crossbow") && Turn(u).firstShot) e.Add(Force(2));
            if (Gear(u, "ideal-crossbow-aura")) e.Add(Physical(0, Form.Piercing, true, DiceType.Zero, 6));
            if (W(w, "pirate-crossbow"))
            {
                Precision(2);
                if (r.IsTargetFlatFooted || Bleeding(t)) e.Add(Physical(2, Form.Slashing));
            }
            if (W(w, "shroomwood-bow")) e.Add(Element(3, Energy.Acid, true));
        }
        else
        {
            if (W(w, "moonblade")) { e.Add(Force(2)); if (r.IsSneakAttack) Precision(2); }
            if (W(w, "armageddons-blade")) e.Add(Element(2, Energy.Fire, true));
            if (charge && W(w, "knights-honor-lance")) { e.Add(Physical(4, Form.Piercing)); e.Add(Element(2, Energy.Holy)); }
            if (W(w, "titan-storm-fauchard")) e.Add(Element(2, Energy.Electricity, true));
            if (W(w, "titans-gladius"))
            {
                e.Add(Element(3, Energy.Electricity, true));
                e.Add(Physical(0, Form.Slashing, true, DiceType.Zero, u.Descriptor.Progression.CharacterLevel / 2));
            }
            if (w.HoldInTwoHands && Gear(u, "gauntlets-of-giant-slayer")) e.Add(Element(2, Energy.Electricity, true));
            if (W(w, "axe-of-mountain-lords")) e.Add(Physical(2, Form.Bludgeoning, true));
            if (W(w, "blackshard-dead-knight")) e.Add(Element(Cursed(t) ? 6 : 3, Energy.Unholy));
            if (W(w, "sword-of-judgement")) e.Add(Element(2 + (IsEvilUnit(t) ? 2 : 0) + (Chaotic(t) ? 2 : 0), Energy.Holy));
            if (W(w, "minotaurs-axe"))
            {
                e.Add(Physical(4, Form.Slashing, true));
                if (crit) e.Add(Physical(4, Form.Bludgeoning, true, DiceType.D10));
            }
            if (W(w, "crimson-scythe")) e.Add(Physical(3, Form.Slashing));
            if (Gear(u, "helmet-of-naga-lord")) e.Add(Element(3, Energy.Cold, true));
        }
        if (Gear(u, "cloak-of-arkath")) e.Add(Element(2, Energy.Fire));
        if (Gear(u, "cloak-of-ylath")) e.Add(Element(2, Energy.Electricity));
        if (Gear(u, "ribcage-armor")) e.Add(Element(1, Energy.Unholy));
        if (charge && Gear(u, "legions-war-drums-aura")) e.Add(Physical(2, Form.Piercing));
    }

    internal static void AshanBefore(RuleCalculateDamage e)
    {
        var u = e.Initiator;
        var t = e.Target;
        var hit = e.ParentRule;
        if (hit == null || hit.IsFake || hit.AttackRoll?.IsFake == true || u == null || t == null) return;
        var r = hit.AttackRoll;
        var w = r?.Weapon;
        bool ranged = r?.AttackType is AttackType.Ranged or AttackType.RangedTouch;
        bool off = u.IsPlayerFaction && u.IsEnemy(t);
        bool defense = t.IsPlayerFaction && t.IsEnemy(u);
        if (!off && !defense) return;
        bool spell = (hit.SourceAbility ?? hit.Reason?.Context?.SourceAbility)?.Type == AbilityType.Spell;
        bool halve = defense && r != null && Gear(t, "shadow-double-cloak") &&
            (Once(t, "mirror1") || Once(t, "mirror2"));
        if (halve) Timed(t, t, "Mirrors", 10);
        bool ward = defense && spell && Gear(t, "dwarven-shield");
        int drBypass = off && w != null ? (ranged && Gear(u, "winterwind-bracers") ? 5 : 0) +
            (Has(u, ranged ? 33 : 40) ? 15 : 0) + (W(w, "axe-of-mountain-lords") ? 15 : 0) : 0;
        foreach (var d in e.DamageBundle)
        {
            if (halve) d.Durability = 0.5f;
            if (ward) d.BonusPercent -= 15;
            if (!off) continue;
            if (ranged && Turn(u).momentum) d.BonusPercent += 25;
            if (d is PhysicalDamage p)
            {
                if (drBypass > 0) p.ReductionPenalty.Add(Mod.UntypedStackable, drBypass);
                if (w?.HoldInTwoHands == true && Gear(u, "gauntlets-of-giant-slayer"))
                    foreach (var mod in p.Modifiers)
                        if (mod.Fact?.Blueprint.AssetGuid == power && mod.Value > 0)
                        { p.AddModifier((int)Math.Ceiling(mod.Value * .25), Origin(u, "gauntlets-of-giant-slayer")); break; }
            }
            if (d is not EnergyDamage elem) continue;
            var kind = elem.EnergyType;
            if (Gear(t, "GazeEnemy") && IsStandardElement(kind)) d.ReductionPenalty.Add(Mod.UntypedStackable, 15);
            if (kind == Energy.Acid && W(w, "shroomwood-bow")) d.IgnoreReduction = d.IgnoreImmunities = true;
            bool fire = kind == Energy.Fire;
            if (!(fire || kind is Energy.Electricity or Energy.Sonic)) continue;
            string cloak = fire ? "cloak-of-arkath" : "cloak-of-ylath";
            if (!Gear(u, cloak)) continue;
            d.ReductionPenalty.Add(Mod.UntypedStackable, 20);
            if (kind != Energy.Sonic && Resonance.Live(u, fire ? ascFire : ascStorm)) d.BonusPercent += 15;
            else d.AddModifier(d.Dice.ModifiedValue.Rolls, Origin(u, cloak));
        }
    }

    internal static void AshanAfter(RuleDealDamage e)
    {
        var u = e.Initiator;
        var t = e.Target;
        if (u?.IsPlayerFaction != true || t == null || _inExtraDamage || e.IsFake || e.AttackRoll?.IsFake == true || e.Result <= 0 || !u.IsEnemy(t)) return;
        var w = e.AttackRoll?.Weapon;
        var spell = e.SourceAbility ?? e.Reason?.Context?.SourceAbility;
        if (spell?.Type == AbilityType.Spell)
        {
            SpellHit(u, t, spell);
        }
        if (w == null) return;
        if (Gear(u, "ribcage-armor") && e.ResultList != null)
        {
            int amount = 0;
            foreach (var v in e.ResultList) if (v.Source is EnergyDamage { EnergyType: Energy.Unholy } && v.Source.Dice.ModifiedValue.Rolls == 1)
                    amount = Math.Max(amount, v.FinalValue);
            if (amount > 0 && IsUndeadUnit(u)) GameHelper.HealDamage(u, u, amount, Origin(u, "ribcage-armor"));
            else if (amount > 0)
            {
                int unspent = 0;
                if (UnitTrackedMods.TryGetValue(u, out var entries))
                    foreach (var entry in entries)
                        if (entry.Tag == "Ribcage" && entry.Mod?.AppliedTo != null)
                            unspent = Math.Min((int)u.Stats.TemporaryHitPoints, entry.Mod.ModValue);
                GrantTempHp(u, Math.Min(40, unspent + amount), "Ribcage");
            }
        }
        if (t.HPLeft > 0 && !t.State.IsDead) return;
        if (w.Blueprint.IsRanged && Has(u, 35) && Once(u, "hail")) Turn(u).momentum = true;
        if (W(w, "crimson-scythe")) { GameHelper.HealDamage(u, u, 30, Origin(u, "crimson-scythe")); Timed(u, u, "Blood", 1); }
    }

    // Include harmful spell effects that do not roll damage. Ignore our own secondary effects.
    internal static void DebuffHit(Buff b)
    {
        var caster = b.Context.MaybeCaster;
        if (!b.Blueprint.Harmful || caster?.IsPlayerFaction != true || !caster.IsEnemy(b.Owner.Unit) ||
            b.Context.SourceAbility?.Type != AbilityType.Spell || Registrar.RegisteredModGuids.Contains(b.Blueprint.AssetGuid)) return;
        SpellHit(caster, b.Owner.Unit, b.Context.SourceAbility);
    }

    private static void SpellHit(Unit u, Unit t, BlueprintAbility spell)
    {
        if (Gear(u, "Gaze") && First(u, "gaze")) Strip(u, t, true);
        if ((spell.SpellDescriptor & SpellDescriptor.Fire) != 0 && Gear(u, "cloak-of-arkath")) Timed(u, t, "Burn");
        if ((spell.SpellDescriptor & (SpellDescriptor.Electricity | SpellDescriptor.Sonic)) != 0 && Gear(u, "cloak-of-ylath")) Timed(u, t, "Storm");
    }

    private static void Strip(Unit u, Unit t, bool gaze)
    {
        int removed = HeroesEquipmentMod.EquipmentMechanics.DispelTargetBuffs(u, t, 35, Math.Max(1, 35 / 4), false);
        if (gaze && removed > 0) Timed(u, t, "Dispel" + Math.Min(4, removed));
    }

    private static void RelicHit(RuleAttackWithWeapon e, Unit u, Unit t, ItemEntityWeapon w, bool crit)
    {
        if (W(w, "axe-of-mountain-lords")) Increase(u, t, "Mountain", 4);
        if (W(w, "blackshard-dead-knight"))
        {
            Timed(u, t, "Curse");
            if (First(u, "blackshard")) TriggerFreeExtraAttack(u, t, w);
        }
        if (W(w, "sword-of-judgement") && Judged(t) && First(u, "judge")) Strip(u, t, false);
        if (W(w, "minotaurs-axe") && crit)
        {
            GameHelper.HealDamage(u, u, 25, Origin(u, "minotaurs-axe"));
            Timed(u, u, "BoneBreak");
        }
        if (W(w, "crimson-scythe"))
        {
            Increase(u, t, "Bleed", 3);
            Around(u, t, 5, x => { Strike(u, x, Physical(2, Form.Slashing, false, DiceType.D4)); Increase(u, x, "Bleed", 3); }, int.MaxValue, true);
        }
        if (Gear(u, "helmet-of-naga-lord")) Timed(u, t, "Frost");
        if (Gear(u, "Naga") && First(u, "naga")) Around(u, t, 15, x =>
        {
            Strike(u, x, Element(6, Energy.Cold, true));
            if (!Saved(u, x, SavingThrowType.Fortitude)) Timed(u, x, "FrostSlow");
        });
        if (W(w, "dwarven-shield"))
            Rulebook.Trigger(new RuleCombatManeuver(u, t, CombatManeuver.Trip, null));
    }
}
