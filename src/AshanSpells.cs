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
    private static readonly ConditionalWeakTable<AbilityExecutionContext, CastBonuses> casts = new();
    private sealed class CastBonuses { internal int penetration, penalty; internal bool divine; }
    private static bool Word(BlueprintAbility spell) => spell.name is "HolyWord" or "Dictum" or "Blasphemy" or "WordOfChaos";
    private const SpellDescriptor Elements = SpellDescriptor.Acid | SpellDescriptor.Electricity | SpellDescriptor.Cold | SpellDescriptor.Fire | SpellDescriptor.Sonic;
    private const SpellDescriptor AlignmentWords = SpellDescriptor.Good | SpellDescriptor.Evil | SpellDescriptor.Law | SpellDescriptor.Chaos | SpellDescriptor.Sonic;

    // The base game has no separate deafness condition. Recognize named debuffs from content mods.
    internal static bool PreventDeafness(Buff buff)
    {
        if (buff.Blueprint.name.IndexOf("Deaf", StringComparison.OrdinalIgnoreCase) < 0 ||
            !buff.Blueprint.Harmful || !Gear(buff.Owner.Unit, "spaulders-of-the-prophet-aura")) return false;
        buff.Remove();
        return true;
    }

    internal static bool SwiftWord(AbilityData a) =>
        Main.Enabled && effects.Count != 0 && a?.Spellbook != null && a.Blueprint.Type == AbilityType.Spell &&
        a.SpellLevel >= 7 && a.Caster?.Unit is Unit u && u.IsInCombat && Has(u, 38) && !PerCombatCounts.ContainsKey((u, "edict"));

    internal static void AshanBefore(RuleCalculateAbilityParams e)
    {
        var u = e.Initiator;
        var b = e.Spell;
        if (u?.IsPlayerFaction != true || b == null) return;
        if (b.name == "armageddons-blade_Ability") e.ReplaceCasterLevel = 20;
        if (b.Type != AbilityType.Spell)
        {
            if (Gear(u, "amber-of-brythigga") && b.name.IndexOf("Hex", StringComparison.OrdinalIgnoreCase) >= 0)
                e.AddBonusDC(3, Mod.UntypedStackable);
            return;
        }
        var desc = b.SpellDescriptor;
        bool divine = HeroesEquipmentMod.SacredArms.Divine(e.Spellbook);
        bool area = b.AoERadius.Meters > 0 || b.IsAoEDamage || b.CanTargetPoint;
        bool nature = e.Spellbook?.Blueprint.CharacterClass?.name is "ShamanClass" or "DruidClass" or "HunterClass" or "RangerClass";
        bool word = Word(b);
        int cl = 0, dc = 0;
        if (At(u,2,12)) { cl+=2; dc+=2; }
        if (Gear(u,"elraths-judgment-glaive")) { cl+=4; dc+=3; }
        if (At(u,8,10) && divine) dc+=2;
        if (At(u,8,12) && (desc & SpellDescriptor.RestoreHP)!=0 && !e.HasMetamagic(Metamagic.Maximize))
            e.AddMetamagic(Metamagic.Maximize);
        if (Gear(u, "bone-boots")) { cl += 2; dc++; }
        bool selective = Gear(u, "armageddons-blade") && ((desc & SpellDescriptor.Fire) != 0 || b.School == SpellSchool.Evocation);
        if (Has(u, 36))
        {
            cl += 2;
            selective |= area && e.SpellLevel is >= 1 and <= 9;
            if (Has(u, 37) && (word || (desc & AlignmentWords) != 0)) { cl += 3; dc += 2; }
            if (Has(u, 39)) cl += 3;
        }
        if (Gear(u, "robe-of-the-prophet")) cl += word || (desc & (SpellDescriptor.Sonic | SpellDescriptor.Divine | SpellDescriptor.Good)) != 0 ? 5 : 3;
        if (Gear(u, "angelic-voice") && (word || divine && area)) selective = true;
        if (Gear(u, "spaulders-of-the-prophet") && (divine || b.School is SpellSchool.Evocation or SpellSchool.Enchantment)) dc += 2;
        if (Gear(u, "humble-coif-of-the-prophet")) { cl += 2; e.AddBonusConcentration(4); }
        if (Gear(u, "libram-of-the-prophet")) { cl++; dc++; }
        if (Gear(u, "Word")) cl += 4;
        if (Gear(u, "bracelet-of-the-druid") && (nature || (desc & Elements) != 0)) { cl += 2; dc += 2; }
        if (Gear(u, "amber-of-brythigga") && (nature || (desc & SpellDescriptor.Summoning) != 0))
        {
            selective = true;
            if ((b.AvailableMetamagic & Metamagic.Extend) != 0) e.AddMetamagic(Metamagic.Extend);
        }
        if (Gear(u, "staff-of-sar-issus")) cl += 2;
        if (Gear(u, "cloak-of-malassa") && b.School is SpellSchool.Illusion or SpellSchool.Necromancy) dc += 2;
        if (selective && !e.HasMetamagic(Metamagic.Selective)) e.AddMetamagic(Metamagic.Selective);
        if (cl != 0) e.AddBonusCasterLevel(cl, Mod.UntypedStackable);
        if (dc != 0) e.AddBonusDC(dc, Mod.UntypedStackable);
    }

    internal static void AshanBefore(RuleCastSpell e)
    {
        var u = e.Initiator;
        if (u?.IsPlayerFaction != true || e.Context == null || e.Spell?.Blueprint.Type != AbilityType.Spell || e.IsDuplicateSpellApplied) return;
        if (At(u,2,10) && e.Spell.Spellbook != null && !e.Spell.IsChildSpell && e.Spell.SourceItem == null &&
            e.SpellTarget?.Unit is { } primary && u.IsEnemy(primary) && IsSingleTargetOffensiveSpell(e.Spell.Blueprint))
            echoes.GetOrCreateValue(e.Context).Primary = primary;
        if (HeroesEquipmentMod.ChainCasting.DivineFollow(e.Spell))
        {
            e.Context.Params.DC += 2;
            casts.GetOrCreateValue(e.Context).divine=true;
        }
        if (SwiftWord(e.Spell) && Once(u, "edict"))
        {
            var cast = casts.GetOrCreateValue(e.Context);
            cast.penetration = 15;
            cast.penalty = 4;
        }
        if (Gear(u, "Word")) casts.GetOrCreateValue(e.Context).penetration += 6;
    }

    internal static void AshanAfter(RuleCastSpell e)
    {
        var u = e.Initiator;
        if (u?.IsPlayerFaction != true || !e.Success || e.Spell?.Blueprint == null || e.IsDuplicateSpellApplied) return;
        var b = e.Spell.Blueprint;
        if (b.name == "armageddons-blade_Ability") Blast(u, u, 30, 20, Energy.Fire);
        if (b.name == "legions-war-horn_Ability")
            foreach (var ally in Game.Instance.Player.PartyAndPets)
                if (ally != null && !ally.State.IsDead) Timed(u, ally, "Horn", 3);
        if (b.Type != AbilityType.Spell) return;
        if (Gear(u, "Word")) Sustain(u, "Word", false);
        if (Has(u, 39) && (Word(b) || e.Spell.SpellLevel >= 7) && First(u, "wordHeal"))
        {
            using var allies = Allies(u);
            foreach (var ally in allies.Items) GameHelper.HealDamage(u, ally, 60, Source(u, 39));
        }
    }

    internal static void AshanBefore(RuleSpellResistanceCheck e)
    {
        var u = e.Initiator;
        if (u?.IsPlayerFaction != true) return;
        int bonus = (Has(u, 36) ? 4 : 0) + (Gear(u, "angelic-voice") ? 5 : 0) + (Gear(u, "staff-of-sar-issus") ? 10 : 0);
        if (e.Reason?.Context?.SourceAbilityContext is { } ctx && casts.TryGetValue(ctx, out var c)) bonus += c.penetration;
        if (At(u,2,12)) bonus+=8;
        if (Gear(u,"elraths-judgment-glaive")) bonus+=8;
        if (Gear(e.Target, "GazeEnemy")) bonus += 10;
        if (bonus > 0) e.AddSpellPenetration(bonus, Mod.UntypedStackable);
    }
    internal static void AshanBefore(RuleSavingThrow e)
    {
        var u = e.Initiator;
        var ctx = e.Reason?.Context;
        if (u == null || ctx == null) return;
        if (ctx.SourceAbilityContext is { } ability && casts.TryGetValue(ability, out var c) && c.penalty > 0 && ctx.MaybeCaster?.IsEnemy(u) == true)
            e.AddModifier(-c.penalty, Source(ctx.MaybeCaster, 38), Mod.UntypedStackable);
        if (u.IsPlayerFaction)
        {
            if ((ctx.SpellDescriptor & (SpellDescriptor.Poison | SpellDescriptor.Disease)) != 0 && Gear(u, "pirate-armour"))
                e.AddModifier(4, Origin(u, "pirate-armour"), Mod.UntypedStackable);
            if ((ctx.SpellDescriptor & (SpellDescriptor.Fear | SpellDescriptor.MindAffecting)) != 0 && Gear(u, "crest-of-honor-aura"))
                e.AddModifier(4, Origin(u, "crest-of-honor-aura"), Mod.UntypedStackable);
        }
    }
    internal static void AshanBefore(RuleSummonUnit e)
    {
        var u = e.Initiator;
        if (u?.IsPlayerFaction != true) return;
        if (Gear(u, "ring-of-conjuring"))
        {
            e.BonusDuration += e.Duration;
            e.AddBuff(GetBuffBp(effects["Summoned"]), null);
        }
        if (Gear(u, "amber-of-brythigga")) e.AddBuff(GetBuffBp(effects["Amber"]), null);
    }
    internal static void AshanBefore(RuleHealDamage e)
    {
        if (!e.IsFake && e.Target?.IsPlayerFaction == true && Gear(e.Target, "lifeblood-pendant"))
            e.AddModifierBonus(0.25f, Origin(e.Target, "lifeblood-pendant"));
    }
}
