using System;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;

namespace HeroesEquipmentMod;

// Only the three resource blueprints of one equipment/path pair share usage.
// RetainCount belongs to the engine. Never drop a record another fact retains.
internal static class PathCharges
{
    private static readonly AccessTools.FieldRef<UnitAbilityResourceCollection,
        Dictionary<BlueprintScriptableObject, UnitAbilityResource>> Pools =
        AccessTools.FieldRefAccess<UnitAbilityResourceCollection,
            Dictionary<BlueprintScriptableObject, UnitAbilityResource>>("m_Resources");

    internal static readonly Dictionary<BlueprintGuid, ResonanceDef> Groups = new();
    internal static bool Owns(BlueprintScriptableObject bp) =>
        bp is BlueprintAbilityResource && Groups.ContainsKey(bp.AssetGuid);

    internal static int Balance(int maximum, int spent) => Math.Max(0, maximum - Math.Max(0, spent));
    internal static int Used(int maximum, int amount) => Math.Min(maximum, Math.Max(0, maximum - amount));

    internal readonly struct Usage
    {
        internal readonly BucketDef Tier;
        internal readonly int Maximum, Spent;
        internal BlueprintAbilityResource Source => Tier == null ? null : Resolve(Tier);
        internal Usage(BucketDef tier, int max, int amount)
        {
            Tier = tier;
            Maximum = max;
            Spent = Used(max, amount);
        }
    }

    internal struct Selection
    {
        private Usage live, inactive;
        internal void Consider(Usage pool, bool retained, BucketDef target)
        {
            if (retained)
            {
                if (live.Tier == null || pool.Tier == target ||
                    (live.Tier != target && pool.Maximum > live.Maximum)) live = pool;
            }
            else if (pool.Spent > inactive.Spent) inactive = pool;
        }

        internal Usage Result => (live.Tier == null || live.Spent == live.Maximum) &&
            inactive.Spent > live.Maximum ? inactive : live;
    }

    private static BlueprintAbilityResource Resolve(BucketDef tier) =>
        ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(tier.ResourceGuid);

    // A live target wins over obsolete live duplicates. An inactive higher tier
    // is needed only when a downgrade truncated the visible spent amount.
    internal static Usage Read(UnitEntityData unit, ResonanceDef group, BucketDef target)
    {
        var pools = Pools(unit.Resources);
        var selection = new Selection();
        foreach (var tier in group.Buckets)
        {
            var bp = Resolve(tier);
            if (bp == null || !pools.TryGetValue(bp, out var pool)) continue;
            selection.Consider(new Usage(tier, pool.GetMaxAmount(unit.Descriptor), pool.Amount),
                pool.RetainCount > 0, target);
        }
        return selection.Result;
    }

    internal static void Apply(UnitEntityData unit, ResonanceDef group, BucketDef tier, Usage usage)
    {
        var resources = unit.Resources;
        var pools = Pools(resources);
        var target = tier == null ? null : Resolve(tier);
        if (tier != null && (target == null || !pools.TryGetValue(target, out var live) || live.RetainCount <= 0))
            throw new InvalidOperationException("Missing active resource " + tier.Resource);

        int max = target == null ? 0 : target.GetMaxAmount(unit.Descriptor);
        if (target != null && usage.Tier != null)
        {
            int delta = Balance(max, usage.Spent) - resources.GetResourceAmount(target);
            if (delta < 0) resources.Spend(target, -delta);
            else if (delta > 0) resources.Restore(target, delta);
        }
        foreach (var old in group.Buckets)
        {
            var bp = Resolve(old);
            if (bp == null || bp == target || !pools.TryGetValue(bp, out var pool) || pool.RetainCount != 0) continue;
            if (old == usage.Tier && usage.Spent > max) continue;
            pools.Remove(bp);
        }
    }

    // The native commit replaces the target's entire PersistantResources list.
    // Scope the snapshot to this one call, including currently unequipped staffs.
    [HarmonyPatch(typeof(UnitHelper), "RespecOnCommit")]
    private static class Respec
    {
        private static void Prefix(UnitEntityData targetUnit, out Dictionary<ResonanceDef, Usage> __state)
        {
            __state = null;
            if (!Main.Enabled || targetUnit?.Resources == null) return;
            var seen = new HashSet<ResonanceDef>();
            foreach (var pair in Pools(targetUnit.Resources))
                if (Groups.TryGetValue(pair.Key.AssetGuid, out var g) && seen.Add(g))
                {
                    var usage = Read(targetUnit, g, Driver.SelectBucket(targetUnit,
                        targetUnit.Descriptor.Progression.MythicLevel, g));
                    if (usage.Spent > 0) (__state ??= new())[g] = usage;
                }
        }

        private static void Postfix(UnitEntityData targetUnit, Dictionary<ResonanceDef, Usage> __state)
        {
            if (__state == null || targetUnit?.Resources == null) return;
            var pools = Pools(targetUnit.Resources);
            foreach (var pair in __state)
            {
                var bp = pair.Value.Source;
                if (!pools.TryGetValue(bp, out var pool))
                    pools.Add(bp, pool = new UnitAbilityResource(bp));
                pool.Amount = Balance(pool.GetMaxAmount(targetUnit.Descriptor), pair.Value.Spent);
                // A respec can already have reapplied a different live tier.
                foreach (var b in pair.Key.Buckets)
                {
                    var other = Resolve(b);
                    if (other != null && other != bp && pools.TryGetValue(other, out var active) && active.RetainCount > 0)
                        active.Amount = Balance(active.GetMaxAmount(targetUnit.Descriptor), pair.Value.Spent);
                }
            }
        }
    }
}
