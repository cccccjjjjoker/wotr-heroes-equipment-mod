using System;
using System.Collections.Generic;
using Kingmaker.Items;
using System.Runtime.CompilerServices;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using HeroesEquipmentExpansion;

namespace HeroesEquipmentMod;

[Flags]
internal enum GearMask : ulong
{
    None = 0, Main = 1, Expansion = 2,
    Concentration = 4, FireCost = 8, PirateAttacks = 16, InvisibleAttacks = 32,
    Reroll = 64, Concealment = 128, FirstRound = 256, LichDamage = 512,
    Both = Main | Expansion, Unknown = ulong.MaxValue
}

// Absence is distinct from a confirmed empty Loadout. A dirty actor must still
// receive rules before Driver completes the next reconciliation.
internal sealed class Wearers<T> where T : class
{
    private sealed class Entry
    {
        internal GearMask Mask;
        internal int Count;
    }
    private ConditionalWeakTable<T, Entry> entries = new();
    internal void Publish(T unit, GearMask mask, int count)
    {
        var entry = entries.GetOrCreateValue(unit);
        entry.Mask = mask;
        entry.Count = count;
    }
    internal void Invalidate(T unit)
    {
        if (entries.TryGetValue(unit, out var entry)) entry.Mask = GearMask.Unknown;
    }
    internal void Clear() => entries = new();
    internal GearMask Read(T unit, int count)
    {
        if (!entries.TryGetValue(unit, out var entry)) return GearMask.Unknown;
        // Once invalid, a later equal count must not make a stale entry valid.
        if (count != entry.Count) entry.Mask = GearMask.Unknown;
        return entry.Mask;
    }
}

internal static class EquipmentIndex
{
    private static readonly Wearers<UnitEntityData> units = new();
    private static readonly Dictionary<BlueprintGuid, GearMask> features = new();
    private static ModData primary;
    private static HeroesEquipmentExpansion.AshanRules expansion;
    internal static void Init(ModData data)
    {
        primary = data;
        expansion = data.Ashan;
        features.Clear();
        foreach (var id in data.MechanicsByFeatureGuid.Keys) features[id] = Classify(id);
        foreach (var id in expansion.MechanicsByFeatureGuid.Keys) features[id] = Classify(id);
        foreach (var tier in Resonance.Tiers)
            features[tier.guid] = Feature(tier.guid) | GearMask.Expansion | (tier.s < 2 ? GearMask.Main : GearMask.None)
                | (tier.s == 0 && tier.need >= 10 ? GearMask.LichDamage : GearMask.None);
        Clear();
    }

    internal static void Clear() => units.Clear();
    internal static void Invalidate(UnitEntityData unit)
    {
        if (unit != null) units.Invalidate(unit);
    }

    internal static GearMask Read(UnitEntityData unit)
    {
        if (unit == null || !unit.IsPlayerFaction) return GearMask.None;
        return units.Read(unit, unit.Facts?.List?.Count ?? -1);
    }

    internal static GearMask Feature(BlueprintGuid id) =>
        features.TryGetValue(id, out var mask) ? mask : GearMask.None;

    private static GearMask Classify(BlueprintGuid id)
    {
        var mask = GearMask.None;
        if (primary.MechanicsByFeatureGuid.TryGetValue(id, out var main))
        {
            mask |= GearMask.Main;
            foreach (var m in main)
                switch (m.Kind)
                {
                    case "cast_no_interrupt": mask |= GearMask.Concentration; break;
                    case "urgash_fire_meta_cost": mask |= GearMask.FireCost; break;
                    case "pirate_r1_extra_atk": mask |= GearMask.PirateAttacks; break;
                    case "attack_target_flatfooted_conceal":
                    case "dwarven_ignore_armor_5": mask |= GearMask.Concealment; break;
                }
        }
        if (expansion.MechanicsByFeatureGuid.TryGetValue(id, out var extra))
        {
            mask |= GearMask.Expansion;
            foreach (var m in extra)
                switch (m.Kind)
                {
                    case "combat_round1_invis_extra_atk": mask |= GearMask.InvisibleAttacks; break;
                    case "spell_reroll_pen_dispel": mask |= GearMask.Reroll; break;
                    case "combat_round1_flatfooted": mask |= GearMask.FirstRound | GearMask.Reroll; break;
                }
        }
        return mask;
    }

    internal static void Publish(UnitEntityData unit, HashSet<ItemEntity> worn)
    {
        var facts = unit.Facts?.List;
        if (facts == null) { Invalidate(unit); return; }
        var bits = GearMask.None;
        foreach (var item in worn)
        {
            if (item?.Blueprint == null) continue;
            var id = item.Blueprint.AssetGuid;
            if (primary.PrimaryItems.ContainsKey(id)) bits |= GearMask.Main;
            if (expansion.ItemsByGuid.ContainsKey(id)) bits |= GearMask.Expansion;
        }
        // Inspect only on sync. Include inactive facts conservatively so reactivation
        // without a count change never silences a valid event.
        foreach (var f in facts)
        {
            if (f?.Blueprint == null) continue;
            var id = f.Blueprint.AssetGuid;
            bits |= Feature(id);
            if (Registrar.RegisteredModGuids.Contains(id)) bits |= GearMask.Main;
            if (Registrar.AshanGuids.Contains(id)) bits |= GearMask.Expansion;
            if (Resonance.BaseFacts.Contains(id) || ExpansionMechanics.IsResonanceSource(id))
                bits |= GearMask.Expansion;
        }
        units.Publish(unit, bits, facts.Count);
    }
}
