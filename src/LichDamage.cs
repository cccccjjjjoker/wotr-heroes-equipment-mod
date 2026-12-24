using System;
using System.Runtime.CompilerServices;
using HeroesEquipmentExpansion;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Abilities.Blueprints;

namespace HeroesEquipmentMod;

internal static class LichDamage
{
    private sealed class Chunk
    {
        internal RuleDealDamage Pending;
    }
    private static readonly ConditionalWeakTable<BaseDamage, Chunk> Prepared = new();

    internal static bool Matches(SpellSchool school, BlueprintGuid id, BlueprintGuid parent) =>
        school == SpellSchool.Necromancy || ChainCasting.IsLichSpell(id) || ChainCasting.IsLichSpell(parent);

    internal static int ExtraDice(int rolls, bool ten, bool twelve) =>
        (int)Math.Ceiling(rolls * ((ten ? 35 : 0) + (twelve ? 50 : 0)) / 100.0);

    internal static void Prepare(RuleDealDamage hit)
    {
        // ContextActionDealDamage sets SourceAbility explicitly. An inherited Reason
        // alone also occurs on secondary hits, including Soul Harvest on a save.
        if (hit.IsFake || hit.AttackRoll?.IsFake == true || EquipmentMechanics.InExtraDamage ||
            ExpansionMechanics.InExtraDamage || hit.SourceAbility is not { Type: AbilityType.Spell } spell ||
            hit.Initiator?.IsPlayerFaction != true) return;
        var caster = hit.Initiator;
        if ((hit.Reason?.Context?.MaybeCaster ?? hit.Reason?.Caster ?? caster) != caster) return;
        var ten = Resonance.LiveFact(caster, Resonance.Tiers[4].guid);
        var twelve = Resonance.LiveFact(caster, Resonance.Tiers[5].guid);
        if ((ten == null && twelve == null) || !Matches(spell.School, spell.AssetGuid, spell.Parent?.AssetGuid ?? BlueprintGuid.Empty)) return;
        Scale(hit, ten != null, twelve != null, twelve ?? ten);
    }

    internal static void Calculate(RuleDealDamage hit)
    {
        if (hit.IsFake || hit.AttackRoll?.IsFake == true || hit.SourceAbility == null ||
            hit.Initiator?.IsPlayerFaction != true || !Resonance.Has(hit.Initiator, 6) ||
            !Resonance.Live(hit.Initiator, WitheringDomain.Buff)) return;
        ApplyDomain(hit);
    }

    internal static void ApplyDomain(RuleDealDamage hit)
    {
        foreach (var damage in hit.DamageBundle)
        {
            // Excludes later additions, even if they share the spell's RuleDealDamage.
            if (!Prepared.TryGetValue(damage, out var chunk) || chunk.Pending != hit) continue;
            chunk.Pending = null;
            damage.BonusPercent += 40;
        }
    }

    internal static void Scale(RuleDealDamage hit, bool ten, bool twelve, EntityFact source)
    {
        var first = hit.DamageBundle.First;
        if (first == null || Prepared.TryGetValue(first, out _)) return;
        foreach (var damage in hit.DamageBundle)
        {
            if (damage.Precision || damage.Sneak || damage.SourceFact != first.SourceFact ||
                Prepared.TryGetValue(damage, out _)) continue;
            Prepared.Add(damage, new Chunk { Pending = hit });
            // BaseDamage.Copy preserves dice modifiers even though it creates a new chunk.
            if (source != null && damage.Dice.Modifications is { } modifiers)
            {
                bool scaled = false;
                foreach (var modifier in modifiers)
                    if (modifier.Source == source) { scaled = true; break; }
                if (scaled) continue;
            }
            var dice = damage.Dice.ModifiedValue;
            int extra = ExtraDice(damage.Dice.BaseFormula.Rolls, ten, twelve);
            if (extra > 0)
                damage.Dice.Modify(new DiceFormula(dice.Rolls + extra, dice.Dice), source);
        }
    }
}
