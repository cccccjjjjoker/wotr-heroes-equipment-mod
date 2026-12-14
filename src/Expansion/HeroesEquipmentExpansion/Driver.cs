using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.FactLogic;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

// The main driver owns the event subscription, roster, snapshots and update clock.
internal sealed class Driver
{
    private readonly HashSet<BlueprintGuid> _setFeatureGuids = new HashSet<BlueprintGuid>();

    private static readonly BlueprintGuid NativeEnduringSpellsGuid = BlueprintGuid.Parse("2f206e6d292bdfb4d981e99dcf08153f");

    private static readonly BlueprintGuid NativeEnduringSpellsGreaterGuid = BlueprintGuid.Parse("13f9269b3b48ae94c896f0371ce5e23c");

    private ModData _data;

    private ModEntry _entry;

    private float _bootstrapTimer;

    private float _iconRetryDelay;

    private bool _bootstrapped;

    private bool _iconsEnsured;

    private bool _codexVerified;

    private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _facts = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private readonly Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>> _applied = new Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>();

    private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

    private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _desiredBuffer = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private readonly List<BlueprintGuid> _removeFactKeys = new List<BlueprintGuid>();

    private readonly List<UnitEntityData> _staleUnits = new List<UnitEntityData>();

    internal readonly HashSet<ItemEntity> Worn = new();

    private readonly HashSet<EntityFact> _validModAbilitySet = new HashSet<EntityFact>();

    private readonly HashSet<BlueprintGuid> _seenDesiredDirectGuids = new HashSet<BlueprintGuid>();

    private readonly List<EntityFact> _orphanAbilitiesToRemove = new List<EntityFact>();

    internal void Init(ModData data, ModEntry entry)
    {
        _data = data;
        _entry = entry;
        foreach (SetDef set in data.Sets)
        {
            foreach (SetTierDef tier in set.Tiers)
            {
                _setFeatureGuids.Add(tier.FeatureGuid);
            }
        }
        if (data.CommanderEnduringT1 != BlueprintGuid.Empty)
        {
            _setFeatureGuids.Add(data.CommanderEnduringT1);
        }
        if (data.CommanderEnduringT2 != BlueprintGuid.Empty)
        {
            _setFeatureGuids.Add(data.CommanderEnduringT2);
        }
        foreach (var t in Resonance.Tiers) if (t.s >= 2) _setFeatureGuids.Add(t.guid);
    }

    internal void Unload()
    {
        _applied.Clear();
        Worn.Clear();
        ExpansionMechanics.OnAreaUnload();
    }

    internal void Maintain(bool periodic)
    {
        if (periodic) ExpansionMechanics.TickTrackedModifiers();
        Registrar.EnsureLocalizationUpToDate(_data);
    }

    private static bool IsLiveFact(EntityFact fact)
    {
        return fact != null && fact.IsActive && !fact.IsDisposed;
    }

    // Only inspect AddFacts when a live, otherwise unowned fact needs attribution.
    // Rebuild per pass because granting/removing a fact can change its children.
    internal sealed class FactOrigins
    {
        private readonly HashSet<UnitFact> children = new();
        private bool indexed;

        internal void Clear()
        {
            indexed = false;
            children.Clear();
        }

        internal Feature Direct(UnitEntityData unit, BlueprintGuid guid)
        {
            var bp = Resonance.FactType(guid);
            var feature = bp == null ? null : unit.Descriptor.GetFact(bp) as Feature;
            if (!IsLiveFact(feature) || feature.Source.HasValue || feature.SourceItem != null || feature.SourceAbility != null)
                return null;
            if (!indexed)
            {
                var facts = unit.Facts?.List;
                if (facts != null)
                    foreach (var fact in facts)
                    {
                        if (!IsLiveFact(fact)) continue;
                        foreach (var component in fact.Components)
                            if (component != null && component.TryGetData<AddFactsData>(out var data) && data?.AppliedFacts != null)
                                foreach (var child in data.AppliedFacts)
                                    if (child != null) children.Add(child);
                    }
                indexed = true;
            }
            return children.Contains(feature) ? null : feature;
        }
    }

    internal bool Ready()
    {
        if (!_bootstrapped)
        {
            _bootstrapTimer += Time.unscaledDeltaTime;
            if (_bootstrapTimer < 0.5f)
            {
                return false;
            }
            _bootstrapTimer = 0f;

            try
            {
                if (!Registrar.Bootstrap(_data, _entry))
                {
                    return false;
                }
                _bootstrapped = Registrar.IsBootstrapped;
                if (!_bootstrapped) return false;
            }
            catch (Exception ex)
            {
                Warn("bootstrap", ex.Message);
                return false;
            }
        }
        if (!_iconsEnsured && (_iconRetryDelay -= Time.unscaledDeltaTime) <= 0f)
        {
            _iconRetryDelay = 0.5f;
            try
            {
                _iconsEnsured = Icons.Ensure(_data, _entry);
            }
            catch (Exception ex2)
            {
                Warn("icons", ex2.Message);
            }
        }
        if (!_codexVerified)
        {
            _codexVerified = true;
            try
            {
                MetamagicPatches.VerifyCodexMasterpieceBlueprints(_data, _entry);
            }
            catch (Exception ex3)
            {
                Warn("codex", ex3.Message);
            }
        }
        return true;
    }

    internal void Finish(HashSet<UnitEntityData> units)
    {
        _staleUnits.Clear();
        foreach (UnitEntityData key in _applied.Keys)
        {
            if (key == null || !units.Contains(key))
            {
                _staleUnits.Add(key);
            }
        }
        for (int i = 0; i < _staleUnits.Count; i++)
        {
            _applied.Remove(_staleUnits[i]);
        }
        ExpansionMechanics.SyncPartyWide();
    }

    internal bool TryReconcile(UnitEntityData unit, int[] points, FactOrigins origins)
    {
        try
        {
            Reconcile(unit, points, origins);
            return true;
        }
        catch (Exception ex)
        {
            Warn("unit-sync", unit.CharacterName + ": " + ex.Message);
            return false;
        }
    }

    private void Reconcile(UnitEntityData unit, int[] points, FactOrigins origins)
    {
        Dictionary<BlueprintGuid, BlueprintUnitFact> dictionary = EvaluateDesired(points);
        if (!_applied.TryGetValue(unit, out var value))
        {
            value = new Dictionary<BlueprintGuid, EntityFact>();
            _applied[unit] = value;
        }
        foreach (BlueprintGuid setFeatureGuid in _setFeatureGuids)
        {
            if (Registrar.RegisteredModGuids.Contains(setFeatureGuid) && (!value.TryGetValue(setFeatureGuid, out var value2) || !IsLiveFact(value2)))
            {
                Feature directSetFact = origins.Direct(unit, setFeatureGuid);
                if (directSetFact != null)
                {
                    value[setFeatureGuid] = directSetFact;
                }
            }
        }
        _removeFactKeys.Clear();
        foreach (BlueprintGuid key2 in value.Keys)
        {
            if (!dictionary.ContainsKey(key2))
            {
                _removeFactKeys.Add(key2);
            }
        }
        for (int i = 0; i < _removeFactKeys.Count; i++)
        {
            BlueprintGuid key = _removeFactKeys[i];
            EntityFact fact = value[key];
            value.Remove(key);
            if (IsLiveFact(fact))
            {
                unit.Descriptor.RemoveFact(fact);
            }
        }
        foreach (KeyValuePair<BlueprintGuid, BlueprintUnitFact> item in dictionary)
        {
            if (value.TryGetValue(item.Key, out var value3) && IsLiveFact(value3))
            {
                continue;
            }
            if (unit.HasFact(item.Value))
            {
                value[item.Key] = null;
                continue;
            }
            EntityFact entityFact = unit.Descriptor.AddFact(item.Value);
            value[item.Key] = entityFact;
            if (entityFact == null)
            {
                Warn("grant", "AddFact returned null for " + item.Value.name);
            }
        }
        ReconcileCommanderEnduringSync(unit, dictionary, value);
        SweepOrphanModAbilities(unit, dictionary, value);
        ExpansionMechanics.InvalidateUnit(unit);
        ExpansionMechanics.SyncUnit(unit);
    }

    private void ReconcileCommanderEnduringSync(UnitEntityData unit, Dictionary<BlueprintGuid, BlueprintUnitFact> desired, Dictionary<BlueprintGuid, EntityFact> applied)
    {
        if (_data != null && !(unit == null) && unit.IsMainCharacter)
        {
            EnsureNativeFactBacked(unit, desired, applied, _data.CommanderEnduringT1, NativeEnduringSpellsGuid);
            EnsureNativeFactBacked(unit, desired, applied, _data.CommanderEnduringT2, NativeEnduringSpellsGreaterGuid);
        }
    }

    private void EnsureNativeFactBacked(UnitEntityData unit, Dictionary<BlueprintGuid, BlueprintUnitFact> desired, Dictionary<BlueprintGuid, EntityFact> applied, BlueprintGuid carrierGuid, BlueprintGuid nativeGuid)
    {
        if (carrierGuid == BlueprintGuid.Empty || !desired.TryGetValue(carrierGuid, out var value))
        {
            return;
        }
        BlueprintUnitFact blueprintUnitFact = Fact(nativeGuid);
        if (blueprintUnitFact != null && !unit.HasFact(blueprintUnitFact))
        {
            if (applied.TryGetValue(carrierGuid, out var value2) && IsLiveFact(value2))
            {
                unit.Descriptor.RemoveFact(value2);
            }
            applied[carrierGuid] = unit.Descriptor.AddFact(value);
        }
    }

    private Dictionary<BlueprintGuid, BlueprintUnitFact> EvaluateDesired(int[] points)
    {
        _desiredBuffer.Clear();
        foreach (var t in Resonance.Tiers)
            if (t.s >= 2 && points[t.s] >= t.need && Registrar.RegisteredModGuids.Contains(t.guid)) AddDesired(_desiredBuffer, t.guid, null);
        return _desiredBuffer;
    }

    private void SweepOrphanModAbilities(UnitEntityData unit, Dictionary<BlueprintGuid, BlueprintUnitFact> desired, Dictionary<BlueprintGuid, EntityFact> applied)
    {
        if (Registrar.RegisteredModGuids.Count == 0)
        {
            return;
        }
        List<EntityFact> list = unit.Facts?.List;
        if (list == null || list.Count == 0)
        {
            return;
        }
        _validModAbilitySet.Clear();
        _seenDesiredDirectGuids.Clear();
        _orphanAbilitiesToRemove.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            EntityFact entityFact = list[i];
            if (entityFact == null || !entityFact.IsActive)
            {
                continue;
            }
            List<EntityFactComponent> components = entityFact.Components;
            if (components == null || components.Count == 0)
            {
                continue;
            }
            for (int j = 0; j < components.Count; j++)
            {
                EntityFactComponent entityFactComponent = components[j];
                if (entityFactComponent == null || !entityFactComponent.TryGetData<AddFactsData>(out var outData) || outData?.AppliedFacts == null)
                {
                    continue;
                }
                List<UnitFact> appliedFacts = outData.AppliedFacts;
                for (int k = 0; k < appliedFacts.Count; k++)
                {
                    UnitFact unitFact = appliedFacts[k];
                    if (unitFact != null)
                    {
                        _validModAbilitySet.Add(unitFact);
                    }
                }
            }
        }
        foreach (KeyValuePair<BlueprintGuid, EntityFact> item in applied)
        {
            if (IsLiveFact(item.Value))
            {
                _validModAbilitySet.Add(item.Value);
                _seenDesiredDirectGuids.Add(item.Key);
            }
        }
        for (int l = 0; l < list.Count; l++)
        {
            EntityFact entityFact2 = list[l];
            if (entityFact2 != null && entityFact2.IsActive && entityFact2.Blueprint != null && (entityFact2 is Ability || entityFact2 is ActivatableAbility) && !IsAbilityTemporarilyDisabled(entityFact2) && entityFact2.SourceAbility == null && (entityFact2.SourceItem == null || !Worn.Contains(entityFact2.SourceItem)))
            {
                BlueprintGuid assetGuid = entityFact2.Blueprint.AssetGuid;
                if (Registrar.RegisteredModGuids.Contains(assetGuid) && !_validModAbilitySet.Contains(entityFact2) && (!desired.ContainsKey(assetGuid) || !_seenDesiredDirectGuids.Add(assetGuid)))
                {
                    _orphanAbilitiesToRemove.Add(entityFact2);
                }
            }
        }
        for (int m = 0; m < _orphanAbilitiesToRemove.Count; m++)
        {
            EntityFact entityFact3 = _orphanAbilitiesToRemove[m];
            if (IsLiveFact(entityFact3))
            {
                Warn("cleanup", $"removed orphan/duplicate expansion ability {entityFact3.Blueprint.name} ({entityFact3.Blueprint.AssetGuid}) from {unit.CharacterName}");
                unit.Descriptor.RemoveFact(entityFact3);
            }
        }
        _validModAbilitySet.Clear();
        _seenDesiredDirectGuids.Clear();
        _orphanAbilitiesToRemove.Clear();
    }

    private static bool IsAbilityTemporarilyDisabled(EntityFact fact)
    {
        if (fact is Ability ability)
        {
            if (ability.Data != null)
            {
                return ability.Data.TemporarilyDisabled;
            }
            return false;
        }
        if (fact is ActivatableAbility activatableAbility)
        {
            return activatableAbility.TemporarilyDisabled;
        }
        return false;
    }

    private void AddDesired(Dictionary<BlueprintGuid, BlueprintUnitFact> result, BlueprintGuid guid, string rawGuid)
    {
        if (!(guid == BlueprintGuid.Empty) && !result.ContainsKey(guid))
        {
            BlueprintUnitFact blueprintUnitFact = Fact(guid);
            if (blueprintUnitFact == null)
            {
                Warn("missing-fact", rawGuid ?? guid.ToString());
            }
            else
            {
                result[guid] = blueprintUnitFact;
            }
        }
    }

    private BlueprintUnitFact Fact(BlueprintGuid guid)
    {
        if (_facts.TryGetValue(guid, out var value))
        {
            return value;
        }
        BlueprintUnitFact blueprintUnitFact = null;
        try
        {
            blueprintUnitFact = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(guid);
        }
        catch (Exception)
        {
            blueprintUnitFact = null;
        }
        if (blueprintUnitFact == null)
        {
            return null;
        }
        _facts[guid] = blueprintUnitFact;
        return blueprintUnitFact;
    }

    private void Warn(string tag, string message)
    {
        if (!_reported.Add(tag + "|" + message))
        {
            return;
        }
        ModEntry entry = _entry;
        if (entry != null)
        {
            ModLogger logger = entry.Logger;
            if (logger != null)
            {
                logger.Log("[warn:" + tag + "] " + message);
            }
        }
    }
}
