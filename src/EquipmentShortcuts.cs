using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.UI.UnitSettings;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.FactLogic;

namespace HeroesEquipmentMod;

internal sealed partial class Driver
{
    private static bool PointsAt(MechanicActionBarSlot slot, EntityFact fact) =>
        (slot is MechanicActionBarSlotAbility a && fact is Ability spell && ReferenceEquals(a.Ability, spell.Data)) ||
        (slot is MechanicActionBarSlotActivableAbility t && ReferenceEquals(t.ActivatableAbility, fact));

    private static bool Bound(EntityFact f) => f is Ability a ? a.Data != null && a.Data.HasActionBarSlot :
        f is ActivatableAbility toggle && toggle.HasActionBarSlot;

    private static readonly System.Reflection.FieldInfo AutoAdded =
        typeof(UnitUISettings).GetField("m_AlreadyAutomaticallyAdded",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    // SetSlot balances the counters but TryToInitialize consults a separate
    // record. Only suppress autofill after a real transfer to an occupied slot.
    internal static void RecordTransfer(UnitUISettings ui, BlueprintUnitFact bp)
    {
        if (bp != null && AutoAdded?.GetValue(ui) is HashSet<BlueprintUnitFact> added)
            added.Add(bp);
    }

    internal static bool RebindShortcut(UnitUISettings ui, EntityFact old, EntityFact next, bool expired)
    {
        if (ui == null || old == null || ReferenceEquals(old, next) || (!expired && next == null) ||
            (next != null && (old is Ability) != (next is Ability)) ||
            SavedSlots?.GetValue(ui) is not MechanicActionBarSlot[] slots) return false;
        bool bound = next == null;
        if (!bound)
            foreach (var slot in slots)
                if (PointsAt(slot, next)) { bound = true; break; }
        bool changed = false;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (!PointsAt(slot, old)) continue;
            // SetSlot releases the reference held by the old slot. Never mutate it first.
            ui.SetSlot(new MechanicActionBarSlotEmpty { Unit = slot.Unit }, i);
            if (!bound)
            {
                if (slot is MechanicActionBarSlotAbility normal) normal.Ability = ((Ability)next).Data;
                else ((MechanicActionBarSlotActivableAbility)slot).ActivatableAbility = (ActivatableAbility)next;
                ui.SetSlot(slot, i);
                bound = true;
            }
            changed = true;
        }
        if (changed && bound && next != null && Bound(next))
            RecordTransfer(ui, next.Blueprint as BlueprintUnitFact);
        return changed;
    }

    private static bool Backup(UnitEntityData unit, BlueprintGuid id, ItemEntity item)
    {
        var sets = unit.Body.HandsEquipmentSets;
        if (sets == null) return false;
        for (int i = 0; i < sets.Count; i++)
        {
            if (i == unit.Body.CurrentHandEquipmentSetIndex || sets[i] == null) continue;
            var a = sets[i].PrimaryHand?.MaybeItem;
            var b = sets[i].SecondaryHand?.MaybeItem;
            if (item != null ? a == item || b == item :
                a?.Blueprint?.AssetGuid == id || b?.Blueprint?.AssetGuid == id) return true;
        }
        return false;
    }

    private static readonly HashSet<BlueprintGuid> Overcharge = new()
    {
        BlueprintGuid.Parse("312e2e8f3ac35f8295a8049249ec2f03"),
        BlueprintGuid.Parse("b457fea7529255e7b2e5e0aa555ae657"),
        BlueprintGuid.Parse("ece0a2b71a6b5a469876da53b2dbe379")
    };

    // Explicit 1:1 lines without native spell IDs. Never infer a replacement
    // from position: Sandro's two switches split into three different options.
    private static readonly Dictionary<BlueprintGuid, string> TierFamilies = new()
    {
        [BlueprintGuid.Parse("644e419f29685b679e21b7f692917be4")] = "the-oblivion_oblivion_greater_dispel",
        [BlueprintGuid.Parse("a4e5e6d9f17e5a78b1617ea3cbc94d23")] = "the-oblivion_oblivion_greater_dispel",
        [BlueprintGuid.Parse("b092b613b2d556549e39683d152f43f8")] = "the-oblivion_oblivion_greater_dispel",
        [BlueprintGuid.Parse("0755f03b699a558b95477624af2c1f42")] = "thunder-staff_ElementSwitch",
        [BlueprintGuid.Parse("65949ed00b305540bea3cf7d777f7a45")] = "thunder-staff_ElementSwitch",
        [BlueprintGuid.Parse("7d4291db41105b66ade9c68ba7bbb882")] = "thunder-staff_ElementSwitch",
        [BlueprintGuid.Parse("6a5fb3883f5a578ea775a1b1adbe1d9e")] = "angelic-alliance_HearthAbil",
        [BlueprintGuid.Parse("f5378d96938d56eaa6ae7eb1dc293c32")] = "angelic-alliance_HearthAbil",
        [BlueprintGuid.Parse("b73d64beed645e0b8a3ae7371bd5058d")] = "angelic-alliance_HearthAbil",
        [BlueprintGuid.Parse("249addffc9d65bfbaa4e1b76914514e9")] = "angelic-alliance_HearthAbil",
        [BlueprintGuid.Parse("c3de75eb075053cf8e069dfba91ca3c8")] = "angelic-alliance_HearthAbil",
        [BlueprintGuid.Parse("0b06ee19ce0950ccafce4bfb63e29d8b")] = "arachne_StickyWeb",
        [BlueprintGuid.Parse("c63ff4386fb153059be1bd7fab595f63")] = "arachne_StickyWeb",
        [BlueprintGuid.Parse("9456f3fe8a875d9a9f0614d51c27e20d")] = "arachne_StickyWeb",
        [BlueprintGuid.Parse("5d018d49930657f5afad10f6230106ee")] = "malathua-cleaver_cleaver_frenzy",
        [BlueprintGuid.Parse("c99b08e2376158d5b0b037becbeab3b3")] = "malathua-cleaver_cleaver_frenzy",
        [BlueprintGuid.Parse("eec613fe31c357918869db6a9bcf07eb")] = "malathua-cleaver_cleaver_frenzy",
        [BlueprintGuid.Parse("e0590c54c8065140b22060d18bb52eeb")] = "perfect-silksword_gap_touch",
        [BlueprintGuid.Parse("d296592701f059fda9dad4754eff6ebd")] = "perfect-silksword_gap_touch",
        [BlueprintGuid.Parse("ef4265dfe6465967ad1e22670baf33ba")] = "perfect-silksword_gap_touch",
        [BlueprintGuid.Parse("37e24249fd995aa19cdc653f39785fa1")] = "StaffRod_Extend",
        [BlueprintGuid.Parse("d702604725145350aadfd7b2e8547a91")] = "StaffRod_Extend",
        [BlueprintGuid.Parse("b8bf8cb4ad7f5a67b9fce9d50051d362")] = "StaffRod_Asha",
        [BlueprintGuid.Parse("549b2894ee505f7996e95111d7e4e0cd")] = "StaffRod_Asha",
    };

    internal static string SpellFamily(ItemDef item, BlueprintGuid id)
    {
        if (item == null) return null;
        if (TierFamilies.TryGetValue(id, out var key)) return key;
        if (Overcharge.Contains(id)) return "overcharge";
        foreach (var tier in item.Tiers)
        {
            int i = tier.Abilities.IndexOf(id.ToString());
            if (i >= 0 && i < tier.SpellGuids.Count && !string.IsNullOrEmpty(tier.SpellGuids[i]))
                return tier.SpellGuids[i];
        }
        return null;
    }

    private EntityFact Successor(EntityFact old, ResonanceDef group, ItemDef item, out bool ambiguous)
    {
        ambiguous = false;
        var id = old.Blueprint.AssetGuid;
        string spell = SpellFamily(item, id);
        EntityFact match = null;
        foreach (var f in _validModAbilitySet)
        {
            if (!Live(f) || f.Blueprint == null || f.GetType() != old.GetType() ||
                IsAbilityTemporarilyDisabled(f) || f.SourceItem != old.SourceItem) continue;
            var other = f.Blueprint.AssetGuid;
            if (group != null)
            {
                if (!_catalog.ByAbility.TryGetValue(other, out var parent) || parent != group) continue;
            }
            else if (other != id && (spell == null || SpellFamily(item, other) != spell)) continue;
            if (match != null) { ambiguous = true; return null; }
            match = f;
        }
        return match;
    }

    // Do not treat a missing source or temporary disable as proof of expiration.
    private bool OldTier(UnitEntityData unit, ItemDef item, BlueprintGuid id)
    {
        if (item == null || item.IsStatic) return false;
        var best = BestTier(item, unit);
        if (best == null) return false;
        bool old = false;
        foreach (var tier in item.Tiers)
        {
            var bp = Fact(tier.FeatureGuid);
            if (bp == null || bp.ComponentsArray == null) continue;
            foreach (var component in bp.ComponentsArray)
                if (component is AddFacts add)
                    foreach (var entry in add.Facts)
                        if (entry != null && entry.AssetGuid == id)
                        {
                            if (tier == best) return false;
                            old = true;
                        }
        }
        return old;
    }

    internal static bool KeepItemShortcut(bool worn, bool inBag, bool disabled, bool expired) =>
        !expired && (worn || (inBag && disabled));

    internal static readonly BlueprintGuid TidesStaff = BlueprintGuid.Parse("b2cfbc25d7e656db9501372edb350ce8");

    // Called only for orphans. A working switch is owned by its AddFacts parent.
    internal static bool KeepColdShortcut(ActivatableAbility toggle, bool hasStaff) =>
        hasStaff && !toggle.IsDisposed && toggle.HasActionBarSlot && !LiveColdToggle(toggle);

    private bool HasGear(UnitEntityData unit, BlueprintGuid itemId, ItemEntity source = null)
    {
        if (source != null && source.Blueprint?.AssetGuid != itemId) return false;
        foreach (var gear in _worn)
            if (source != null ? gear == source : gear.Blueprint?.AssetGuid == itemId) return true;
        if (Backup(unit, itemId, source)) return true;
        var inventory = Game.Instance?.Player?.Inventory?.Items;
        if (inventory == null) return true; // cannot establish permanent loss yet
        if (source != null) return inventory.Contains(source);
        foreach (var gear in inventory) if (gear?.Blueprint?.AssetGuid == itemId) return true;
        return false;
    }

    // Source-less set toggles can be reactivated after changing outfits.
    // Only retire them when the set has no remaining source at all.
    private bool LostSetSource(BlueprintGuid id)
    {
        if (!_catalog.ToggleSets.TryGetValue(id, out var set)) return false;
        if (_scores.Points[set] > 0) return false;
        var items = Game.Instance?.Player?.Inventory?.Items;
        if (items == null) return false;
        foreach (var gear in items)
            if (gear?.Blueprint != null && _data.ItemsByGuid.ContainsKey(gear.Blueprint.AssetGuid) &&
                Resonance.Membership(gear.Blueprint.AssetGuid).p[set] > 0) return false;
        return true;
    }

    private void SweepOrphanModAbilities(UnitEntityData unit, Dictionary<BlueprintGuid, EntityFact> applied)
    {
        CollectFacts(unit, null);
        foreach (var f in applied.Values) if (Live(f)) _validModAbilitySet.Add(f);
        _orphanAbilitiesToRemove.Clear();
        foreach (var f in unit.Facts.List)
        {
            if (f is not (Ability or ActivatableAbility) || f.IsDisposed || f.Blueprint == null ||
                f.SourceAbility != null || _validModAbilitySet.Contains(f) ||
                (Live(f.SourceFact) && unit.Facts.List.Contains(f.SourceFact))) continue;
            var id = f.Blueprint.AssetGuid;
            if (Registrar.RegisteredModGuids.Contains(id) || Registrar.AshanGuids.Contains(id))
                _orphanAbilitiesToRemove.Add(f);
        }

        bool changed = false;
        foreach (var f in _orphanAbilitiesToRemove)
        {
            if (f.IsDisposed) continue;
            var id = f.Blueprint.AssetGuid;
            var source = f.SourceItem;
            ItemDef item = null;
            if (source?.Blueprint != null) _data.ItemsByGuid.TryGetValue(source.Blueprint.AssetGuid, out item);
            _catalog.ByAbility.TryGetValue(id, out var group);
            if (group != null && source != null && _catalog.Items[group] != item) continue;
            var replacement = Successor(f, group, item, out bool ambiguous);
            if (ambiguous) continue;
            if (replacement == null)
            {
                if (id == ColdSwitch && f is ActivatableAbility cold)
                {
                    if (KeepColdShortcut(cold, HasGear(unit, TidesStaff, source))) continue;
                }
                else if (group != null)
                {
                    var progress = unit.Descriptor.Progression;
                    var itemId = _catalog.Items[group].ItemGuid;
                    if (Eligible(unit, progress.CharacterLevel, progress.MythicLevel, group))
                    {
                        // An eligible backup may be waiting for its new tier to be
                        // attached. Preserve its position until it can be rebound.
                        if (Backup(unit, itemId, source)) continue;
                        var best = SelectBucket(unit, progress.MythicLevel, group);
                        if (best?.AbilityGuid == id && HasGear(unit, itemId)) continue;
                    }
                }
                else if (source != null)
                {
                    if (Backup(unit, default, source)) continue;
                    if (item == null) continue;
                    var bag = Game.Instance?.Player?.Inventory;
                    if (KeepItemShortcut(_worn.Contains(source),
                        bag == null || source.Collection == null || source.Collection == bag,
                        IsAbilityTemporarilyDisabled(f), OldTier(unit, item, id))) continue;
                }
                else if (_catalog.Disjunctions.TryGetValue(id, out var owner))
                {
                    if (HasGear(unit, owner.ItemGuid) && BestTier(owner, unit)?.Stage == owner.Disjunction.Stage)
                        continue;
                }
                else if ((IsAbilityTemporarilyDisabled(f) || !f.IsActive) && !LostSetSource(id)) continue;
            }
            if (Bound(f)) changed |= RebindShortcut(unit.UISettings, f, replacement, true);
            if (!Bound(f) && !f.IsDisposed) unit.Descriptor.RemoveFact(f);
        }
        if (changed) unit.UISettings.SetDirty();
    }
}
