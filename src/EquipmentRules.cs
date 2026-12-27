using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic.Buffs;
using HeroesEquipmentExpansion;

namespace HeroesEquipmentMod;

// Preserve the original expansion-before-primary order. Keep non-rule subscriptions
// (rest, turn and combat lifecycle) on their original owners.
internal sealed class EquipmentRules : IGlobalRulebookSubscriber, IUnitBuffHandler, IHealingHandler, IGlobalSubscriber,
    IGlobalRulebookHandler<RuleApplyMetamagic>,
    IGlobalRulebookHandler<RuleAttackRoll>,
    IGlobalRulebookHandler<RuleAttackWithWeapon>,
    IGlobalRulebookHandler<RuleCalculateAC>,
    IGlobalRulebookHandler<RuleCalculateAbilityParams>,
    IGlobalRulebookHandler<RuleCalculateAttackBonus>,
    IGlobalRulebookHandler<RuleCalculateAttacksCount>,
    IGlobalRulebookHandler<RuleCalculateDamage>,
    IGlobalRulebookHandler<RuleCalculateWeaponStats>,
    IGlobalRulebookHandler<RuleCastSpell>,
    IGlobalRulebookHandler<RuleCheckConcentration>,
    IGlobalRulebookHandler<RuleDealDamage>,
    IGlobalRulebookHandler<RuleDispelMagic>,
    IGlobalRulebookHandler<RuleHealDamage>,
    IGlobalRulebookHandler<RulePrepareDamage>,
    IGlobalRulebookHandler<RuleRollD20>,
    IGlobalRulebookHandler<RuleSavingThrow>,
    IGlobalRulebookHandler<RuleSpellResistanceCheck>,
    IGlobalRulebookHandler<RuleSummonUnit>
{
    private static EquipmentRules instance;
    internal static void Subscribe()
    {
        if (instance != null) return;
        instance = new EquipmentRules();
        EventBus.Subscribe(instance);
    }

    public void HandleHealing(RuleHealDamage evt)
    {
        if (Main.Enabled && evt.Initiator?.IsPlayerFaction == true) ExpansionMechanics.Purify(evt);
    }

    private static GearMask Participants(RulebookEvent evt)
    {
        if (evt == null || !Main.Enabled) return GearMask.None;
        if (!ChainCasting.Options.FilterEquipmentEvents) return GearMask.Unknown;
        var mask = EquipmentIndex.Read(evt.Initiator);
        if (evt is RulebookTargetEvent target && target.Target != evt.Initiator)
            mask |= EquipmentIndex.Read(target.Target) & ~GearMask.LichDamage; // caster-only bonus
        // Saves and their D20 roll can have an unequipped victim and a separate caster.
        var save = evt as RuleSavingThrow;
        if (evt is RuleRollD20) save = Rulebook.CurrentContext?.PreviousEvent as RuleSavingThrow;
        if (save != null)
        {
            var source = save.Reason?.Caster ?? save.Reason?.Context?.MaybeCaster;
            if (source != evt.Initiator) mask |= EquipmentIndex.Read(source);
        }
        return mask;
    }

    public void HandleBuffDidAdded(Buff buff)
    {
        if (!Main.Enabled || buff?.Owner?.Unit == null || buff.Context == null) return;
        if (ExpansionMechanics.PreventDeafness(buff)) return;
        var mask = ChainCasting.Options.FilterEquipmentEvents
            ? EquipmentIndex.Read(buff.Owner.Unit) | EquipmentIndex.Read(buff.Context.MaybeCaster)
            : GearMask.Unknown;
        if ((mask & GearMask.Expansion) != 0)
        {
            ExpansionMechanics.DebuffHit(buff);
            ExpansionMechanics.Handler.HandleBuffDidAdded(buff);
        }
        if ((mask & GearMask.Main) != 0 || (buff.Blueprint != null && EquipmentMechanics.TracksBuff(buff.Blueprint.AssetGuid)))
            EquipmentMechanics.Handler.HandleBuffDidAdded(buff);
    }

    // Removal must also release transient state after the equipment has gone.
    public void HandleBuffDidRemoved(Buff buff) => EquipmentMechanics.Handler.HandleBuffDidRemoved(buff);

    public void OnEventAboutToTrigger(RuleApplyMetamagic evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.FireCost) != 0)
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleApplyMetamagic evt) { }

    public void OnEventAboutToTrigger(RuleAttackRoll evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        else ExpansionMechanics.ApplySharedConcealment(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleAttackRoll evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanAfter(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleAttackWithWeapon evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0)
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleAttackWithWeapon evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanAfter(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
        if ((mask & GearMask.Main) != 0)
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleCalculateAC evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.FirstRound) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Concealment) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCalculateAC evt) { }

    public void OnEventAboutToTrigger(RuleCalculateAbilityParams evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCalculateAbilityParams evt) { }

    public void OnEventAboutToTrigger(RuleCalculateAttackBonus evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0)
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCalculateAttackBonus evt) { }

    public void OnEventAboutToTrigger(RuleCalculateAttacksCount evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.ExtraAttacks(evt);
        if ((mask & GearMask.InvisibleAttacks) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.PirateAttacks) != 0)
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCalculateAttacksCount evt) { }

    public void OnEventAboutToTrigger(RuleCalculateDamage evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.LichDamage) != 0) LichDamage.Calculate(evt.ParentRule);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCalculateDamage evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt)
    {
        // Item tooltips use DefaultUnit, and an unequipped weapon is absent from the wearer's index.
        if (Main.Enabled) ExpansionMechanics.AddWeaponDamage(evt);
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCalculateWeaponStats evt) { }

    public void OnEventAboutToTrigger(RuleCastSpell evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCastSpell evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanAfter(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleCheckConcentration evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Concentration) != 0)
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleCheckConcentration evt) { }

    public void OnEventAboutToTrigger(RuleDealDamage evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleDealDamage evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanAfter(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleDispelMagic evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Main) != 0)
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleDispelMagic evt) { }

    public void OnEventAboutToTrigger(RuleHealDamage evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleHealDamage evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RulePrepareDamage evt)
    {
        var mask = Participants(evt);
        // Capture spell chunks before either equipment handler appends its own damage.
        if ((mask & GearMask.LichDamage) != 0) LichDamage.Prepare(evt.ParentRule);
        if (Main.Enabled) ExpansionMechanics.CelestialDamage(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RulePrepareDamage evt) { }

    public void OnEventAboutToTrigger(RuleRollD20 evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & (GearMask.Reroll | GearMask.Expansion)) != 0)
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleRollD20 evt)
    {
        if (Main.Enabled) ExpansionMechanics.AshanAfter(evt);
    }

    public void OnEventAboutToTrigger(RuleSavingThrow evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventAboutToTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleSavingThrow evt)
    {
        if (Main.Enabled) ExpansionMechanics.Exposure(evt);
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0 || ExpansionMechanics.NeedsSharedRule(evt))
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleSpellResistanceCheck evt)
    {
        var mask = Participants(evt);
        if (Main.Enabled) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleSpellResistanceCheck evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0)
            ExpansionMechanics.Handler.OnEventDidTrigger(evt);
    }

    public void OnEventAboutToTrigger(RuleSummonUnit evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Expansion) != 0) ExpansionMechanics.AshanBefore(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventAboutToTrigger(evt);
    }

    public void OnEventDidTrigger(RuleSummonUnit evt)
    {
        var mask = Participants(evt);
        if ((mask & GearMask.Main) != 0 || EquipmentMechanics.NeedsSharedRule(evt))
            EquipmentMechanics.Handler.OnEventDidTrigger(evt);
    }
}
