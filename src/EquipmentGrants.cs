using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.FactLogic;

namespace HeroesEquipmentMod;

internal sealed partial class Driver
{
    // Area changes discard cached entity references. Keep only the identities
    // we actually granted, scoped to the current player (never another save).
    internal sealed class NativeGrants
    {
        private readonly Dictionary<(string, BlueprintGuid), string> instances = new();
        internal bool Owns(string unit, BlueprintGuid id, string fact) =>
            !string.IsNullOrEmpty(fact) && instances.TryGetValue((unit, id), out var saved) && saved == fact;
        internal void Record(string unit, BlueprintGuid id, string fact)
        {
            if (!string.IsNullOrEmpty(unit) && !string.IsNullOrEmpty(fact)) instances[(unit, id)] = fact;
        }
        internal void Forget(string unit, BlueprintGuid id, string fact)
        {
            if (Owns(unit, id, fact)) instances.Remove((unit, id));
        }
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, NativeGrants> _native = new();
    private readonly GrantCatalog _catalog = new();
    private readonly Dictionary<BlueprintGuid, EntityFact> _current = new();
    private readonly List<EntityFact> _candidates = new();
    private readonly HashSet<EntityFact> _borrowed = new();
    private readonly List<(ResonanceDef group, BucketDef tier, PathCharges.Usage usage)> _charges = new();

    private void ResetPass()
    {
        _current.Clear();
        _candidates.Clear();
        _borrowed.Clear();
        _validModAbilitySet.Clear();
        _orphanAbilitiesToRemove.Clear();
        _charges.Clear();
        _worn.Clear();
    }

    private static bool Live(EntityFact f) => f != null && f.IsActive && !f.IsDisposed;

    internal static bool IsDirectCandidate(EntityFact f) =>
        f is Feature or Ability && f.SourceItem == null && f.SourceAbility == null && f.SourceFact == null &&
        !(f is Feature feature && feature.Source.HasValue) &&
        !(f is Ability && IsAbilityTemporarilyDisabled(f));

    // Children can precede their parents in an old save. Finish indexing before
    // interpreting any feature as a direct grant.
    private void CollectFacts(UnitEntityData unit, NativeGrants native)
    {
        _validModAbilitySet.Clear();
        foreach (var f in unit.Facts.List)
        {
            if (!Live(f) || f.Blueprint == null) continue;
            if (native != null)
            {
                var id = f.Blueprint.AssetGuid;
                if (_catalog.Direct.Contains(id))
                {
                    if (IsDirectCandidate(f)) _candidates.Add(f);
                }
                else if (_catalog.Native.Contains(id) && native.Owns(unit.UniqueId, id, f.UniqueId))
                    _borrowed.Add(f);
            }
            if (f.Components == null) continue;
            foreach (var c in f.Components)
                if (c != null && c.TryGetData<AddFactsData>(out var data) && data?.AppliedFacts != null)
                    foreach (var child in data.AppliedFacts)
                        if (Live(child)) _validModAbilitySet.Add(child);
        }
    }

    internal static void AdoptCurrent(Dictionary<BlueprintGuid, EntityFact> previous,
        Dictionary<BlueprintGuid, EntityFact> current)
    {
        previous.Clear();
        foreach (var p in current) previous.Add(p.Key, p.Value);
    }

    private void RefreshGrants(UnitEntityData unit, Dictionary<BlueprintGuid, BlueprintUnitFact> desired,
        Dictionary<BlueprintGuid, EntityFact> applied)
    {
        var native = _native.GetOrCreateValue(Game.Instance.Player);
        CollectFacts(unit, native);
        foreach (var f in _borrowed)
            if (!_validModAbilitySet.Contains(f) && f.SourceItem == null && f.SourceAbility == null && f.SourceFact == null &&
                !(f is Feature ft && ft.Source.HasValue)) _current[f.Blueprint.AssetGuid] = f;
        foreach (var f in _candidates)
        {
            if (_validModAbilitySet.Contains(f)) continue;
            var id = f.Blueprint.AssetGuid;
            if (!_current.ContainsKey(id)) _current.Add(id, f);
            else _orphanAbilitiesToRemove.Add(f);
        }

        foreach (var group in _catalog.Active)
        {
            BucketDef target = null;
            bool changed = false;
            foreach (var b in group.Buckets)
            {
                bool want = desired.ContainsKey(b.FeatureGuid);
                if (want) target = b;
                if (want != _current.ContainsKey(b.FeatureGuid)) changed = true;
            }
            if (!changed) continue;
            if (target != null && (ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(target.ResourceGuid) == null ||
                                   Fact(target.AbilityGuid) == null))
                throw new InvalidOperationException("Incomplete path ability " + target.Ability);
            _charges.Add((group, target, PathCharges.Read(unit, group, target)));
        }
        AdoptCurrent(applied, _current);
        foreach (var duplicate in _orphanAbilitiesToRemove)
            if (Live(duplicate)) unit.Descriptor.RemoveFact(duplicate);
        _orphanAbilitiesToRemove.Clear();
        _removeFactKeys.Clear();
        foreach (var id in applied.Keys)
            if (!desired.ContainsKey(id)) _removeFactKeys.Add(id);
        foreach (var id in _removeFactKeys)
        {
            if (id == WitheringDomain.Tier) WitheringDomain.Withdraw(unit);
            if (Live(applied[id])) unit.Descriptor.RemoveFact(applied[id]);
            if (_catalog.Native.Contains(id)) native.Forget(unit.UniqueId, id, applied[id].UniqueId);
            applied.Remove(id);
        }
        // Finish each pending resource migration before processing unrelated
        // grants. A later failed AddFact must never leave a new tier fully charged.
        foreach (var migration in _charges)
        {
            var tier = migration.tier;
            if (tier != null && !applied.ContainsKey(tier.FeatureGuid))
            {
                var bp = desired[tier.FeatureGuid];
                if (unit.HasFact(bp)) continue; // a different parent owns it
                var added = unit.Descriptor.AddFact(bp);
                if (added == null) throw new InvalidOperationException("Could not grant " + bp.name);
                applied[tier.FeatureGuid] = added;
            }
            PathCharges.Apply(unit, migration.group, tier, migration.usage);
        }
        foreach (var p in desired)
        {
            if (applied.ContainsKey(p.Key)) continue;
            // A disabled direct ability retained by the action bar must pass
            // through PrepareFactForAttach again to be reactivated.
            if (unit.HasFact(p.Value) && !(unit.Descriptor.GetFact(p.Value) is Ability old &&
                _catalog.Direct.Contains(p.Key) && IsAbilityTemporarilyDisabled(old))) continue;
            var grant = unit.Descriptor.AddFact(p.Value);
            if (grant == null) throw new InvalidOperationException("Could not grant " + p.Value.name);
            applied[p.Key] = grant;
            if (_catalog.Native.Contains(p.Key)) native.Record(unit.UniqueId, p.Key, grant.UniqueId);
        }
    }
}
