using System;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using TimedBuff = Kingmaker.UnitLogic.Buffs.Buff;

namespace HeroesEquipmentMod;

internal static class WitheringDomain
{
    internal static readonly BlueprintGuid Tier = BlueprintGuid.Parse("7e39bc5bfe2b56ed826802c4c61eb9cd");
    internal static readonly BlueprintGuid Buff = BlueprintGuid.Parse("0d6d89569382526c8b32418014e11c84");
    private static readonly BlueprintGuid Cooldown = BlueprintGuid.Parse("c91d0fac754d5f4a939e42035c31a1df");
    private static readonly BlueprintGuid AbilityId = BlueprintGuid.Parse("072da6f286eb5549b4684d65d5df00e3");
    private static readonly BlueprintGuid Resource = BlueprintGuid.Parse("5f6d4a01155656fbbc5f6929926a5d7d");

    // The native pool is removed at downgrade. Preserve spent uses across gear swaps
    // in memory only, until the next rest.
    private sealed class Usage
    {
        internal int Spent;
        internal TimeSpan LockedUntil;
    }
    private static readonly ConditionalWeakTable<UnitEntityData, Usage> Unequipped = new();
    internal static void Rest(UnitEntityData unit) => Unequipped.Remove(unit);

    internal static void Grant(UnitEntityData unit)
    {
        // Wait for TurnOn: the tier's native MythicLevel resource bonus is not yet
        // subscribed during OnActivate. Also covers saves with the old tier active.
        var pool = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(Resource);
        if (unit.Resources.ContainsResource(pool)) return;
        unit.Resources.Add(pool, true);
        if (Unequipped.TryGetValue(unit, out var usage))
        {
            unit.Resources.Spend(pool, Math.Min(usage.Spent, unit.Resources.GetResourceAmount(pool)));
            var remaining = usage.LockedUntil - Game.Instance.TimeController.GameTime;
            if (remaining > TimeSpan.Zero)
                unit.Descriptor.AddBuff((BlueprintBuff)Resonance.FactType(Cooldown), unit, remaining);
            Unequipped.Remove(unit);
        }
    }

    internal static void Withdraw(UnitEntityData unit)
    {
        var pool = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(Resource);
        if (unit.Resources.ContainsResource(pool))
        {
            int spent = pool.GetMaxAmount(unit.Descriptor) - unit.Resources.GetResourceAmount(pool);
            if (spent > 0) Unequipped.GetOrCreateValue(unit).Spent = spent;
            unit.Resources.Remove(pool);
        }
        if (unit.Descriptor.GetFact(Resonance.FactType(AbilityId)) is Ability ability)
            unit.UISettings?.RemoveSlot(ability.Data);
        // The tier's native AddFacts owns the ability itself, but not its timed buffs.
        if (unit.Descriptor.GetFact(Resonance.FactType(Buff)) is { } active) unit.Descriptor.RemoveFact(active);
        if (unit.Descriptor.GetFact(Resonance.FactType(Cooldown)) is TimedBuff gate)
        {
            Unequipped.GetOrCreateValue(unit).LockedUntil = gate.EndTime;
            unit.Descriptor.RemoveFact(gate);
        }
    }
}
