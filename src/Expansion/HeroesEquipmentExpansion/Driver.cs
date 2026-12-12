using Kingmaker.UnitLogic.Parts;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.PubSubSystem;
using Kingmaker.UI.FullScreenUITypes;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.ActivatableAbilities;
using Kingmaker.UnitLogic.FactLogic;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion;

internal sealed class Driver : MonoBehaviour, IUnitEquipmentHandler, IGlobalSubscriber, ISubscriber, IUnitActiveEquipmentSetHandler, ILevelUpCompleteUIHandler, IAreaActivationHandler, IAreaHandler, IPartyCombatHandler, IFullScreenUIHandler, IUnitSpawnHandler
{
    private sealed class UnitSnapshot
    {
        public int Level;

        public int Mythic;

        public bool IsDead;

        public readonly ItemEntity[] Slots = new ItemEntity[20];
    }

    private const float BootstrapInterval = 0.5f;

    private const float FallbackInterval = 5f;

    private const int TotalSlotCount = 20;

    private static Driver _instance;

    private readonly HashSet<BlueprintGuid> _setFeatureGuids = new HashSet<BlueprintGuid>();

    private static readonly BlueprintGuid NativeEnduringSpellsGuid = BlueprintGuid.Parse("2f206e6d292bdfb4d981e99dcf08153f");

    private static readonly BlueprintGuid NativeEnduringSpellsGreaterGuid = BlueprintGuid.Parse("13f9269b3b48ae94c896f0371ce5e23c");

    private ModData _data;

    private ModEntry _entry;

    private float _bootstrapTimer;

    private float _iconRetryDelay;

    private float _fallbackTimer;

    private bool _bootstrapped;

    private bool _iconsEnsured;

    private bool _codexVerified;

    private bool _dirty = true;

    private bool _subscribed;

    private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _facts = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private readonly Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>> _applied = new Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>();

    private readonly Dictionary<UnitEntityData, UnitSnapshot> _snapshots = new Dictionary<UnitEntityData, UnitSnapshot>();

    private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

    private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _desiredBuffer = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private readonly List<BlueprintGuid> _removeFactKeys = new List<BlueprintGuid>();

    private readonly List<UnitEntityData> _staleUnits = new List<UnitEntityData>();

    private readonly HashSet<ItemEntity> _visitedItemsBuffer = new HashSet<ItemEntity>();

    private readonly HashSet<BlueprintGuid> _equippedGuidsBuffer = new HashSet<BlueprintGuid>();

    private readonly HashSet<EntityFact> _validModAbilitySet = new HashSet<EntityFact>();

    private readonly HashSet<BlueprintGuid> _seenDesiredDirectGuids = new HashSet<BlueprintGuid>();

    private readonly List<EntityFact> _orphanAbilitiesToRemove = new List<EntityFact>();

    internal void Init(ModData data, ModEntry entry)
    {
        _instance = this;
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
        if (!_subscribed)
        {
            EventBus.Subscribe(this);
            _subscribed = true;
        }
        _dirty = true;
    }

    internal static void NotifyEnabled()
    {
        if (_instance != null)
        {
            _instance._dirty = true;
        }
    }

    private static bool IsLiveFact(EntityFact fact)
    {
        if (fact != null)
        {
            return !fact.IsDisposed;
        }
        return false;
    }

    internal static Feature GetDirectSetFact(UnitEntityData unit, BlueprintGuid guid)
    {
        BlueprintUnitFact blueprintUnitFact = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(guid);
        Feature feature = ((blueprintUnitFact != null) ? (unit.Descriptor.GetFact(blueprintUnitFact) as Feature) : null);
        if (!IsLiveFact(feature) || feature.Source.HasValue || feature.SourceItem != null || feature.SourceAbility != null)
        {
            return null;
        }
        List<EntityFact> list = unit.Facts?.List;
        if (list != null)
        {
            foreach (EntityFact item in list)
            {
                if (item == null || !item.IsActive)
                {
                    continue;
                }
                foreach (EntityFactComponent component in item.Components)
                {
                    if (component != null && component.TryGetData<AddFactsData>(out var outData) && outData != null && (outData.AppliedFacts?.Contains(feature)).GetValueOrDefault())
                    {
                        return null;
                    }
                }
            }
        }
        return feature;
    }

    private void OnDestroy()
    {
        if (_subscribed)
        {
            EventBus.Unsubscribe(this);
            _subscribed = false;
        }
        if (_instance == this)
        {
            _instance = null;
        }
    }

    public void HandleEquipmentSlotUpdated(ItemSlot slot, ItemEntity previousItem)
    {
        UnitEntityData unitEntityData = slot?.Owner?.Unit;
        if (unitEntityData == null || unitEntityData.IsPlayerFaction)
        {
            if (unitEntityData != null)
            {
                ExpansionMechanics.InvalidateUnit(unitEntityData);
            }
            else
            {
                ExpansionMechanics.InvalidateAllCaches();
            }
            _dirty = true;
        }
    }

    public void HandleUnitChangeActiveEquipmentSet(UnitDescriptor unit)
    {
        if (unit?.Unit == null || unit.Unit.IsPlayerFaction)
        {
            if (unit?.Unit != null)
            {
                ExpansionMechanics.InvalidateUnit(unit.Unit);
            }
            else
            {
                ExpansionMechanics.InvalidateAllCaches();
            }
            _dirty = true;
        }
    }

    public void HandleLevelUpComplete(UnitEntityData unit, bool isChargen)
    {
        if (unit == null || unit.IsPlayerFaction)
        {
            if (unit != null)
            {
                ExpansionMechanics.InvalidateUnit(unit);
            }
            else
            {
                ExpansionMechanics.InvalidateAllCaches();
            }
            _dirty = true;
        }
    }

    public void OnAreaActivated()
    {
        ExpansionMechanics.InvalidateAllCaches();
        _dirty = true;
    }

    public void OnAreaBeginUnloading()
    {
        _applied.Clear();
        _snapshots.Clear();
        ExpansionMechanics.OnAreaUnload();
        _dirty = true;
    }

    public void OnAreaDidLoad()
    {
        _dirty = true;
    }

    public void HandlePartyCombatStateChanged(bool inCombat)
    {
        _dirty = true;
    }

    public void HandleFullScreenUiChanged(bool state, FullScreenUIType fullScreenUIType)
    {
        if (!state)
        {
            _dirty = true;
        }
    }

    public void HandleUnitSpawned(UnitEntityData unit)
    {
        if (unit != null && unit.IsPlayerFaction)
        {
            _dirty = true;
        }
    }

    private void Update()
    {
        if (!Main.Enabled)
        {
            return;
        }
        if (!_bootstrapped)
        {
            _bootstrapTimer += Time.unscaledDeltaTime;
            if (_bootstrapTimer < 0.5f)
            {
                return;
            }
            _bootstrapTimer = 0f;

            try
            {
                if (!Registrar.Bootstrap(_data, _entry))
                {
                    return;
                }
                _bootstrapped = Registrar.IsBootstrapped;
                _dirty = true;
            }
            catch (Exception ex)
            {
                Warn("bootstrap", ex.Message);
                return;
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
        if (!_dirty)
        {
            _fallbackTimer += Time.unscaledDeltaTime;
            if (_fallbackTimer < 5f)
            {
                return;
            }
            _fallbackTimer = 0f;

            ExpansionMechanics.TickTrackedModifiers();
            Registrar.EnsureLocalizationUpToDate(_data);
            if (!HasStateDrift())
            {
                return;
            }
        }
        _dirty = false;
        _fallbackTimer = 0f;
        Registrar.EnsureLocalizationUpToDate(_data);
        Player player = Game.Instance?.Player;
        if (player == null)
        {
            return;
        }
        List<UnitEntityData> partyUnits = GetPartyUnits(player);
        if (partyUnits == null)
        {
            return;
        }
        for (int i = 0; i < partyUnits.Count; i++)
        {
            UnitEntityData unitEntityData = partyUnits[i];
            if (unitEntityData == null || unitEntityData.Descriptor == null)
            {
                continue;
            }
            if (unitEntityData.Descriptor.State.IsDead)
            {
                UpdateSnapshot(unitEntityData, isDead: true);
                continue;
            }
            try
            {
                Reconcile(unitEntityData);
                UpdateSnapshot(unitEntityData, isDead: false);
            }
            catch (Exception ex4)
            {
                Warn("unit-sync", unitEntityData.CharacterName + ": " + ex4.Message);
            }
        }
        PruneStaleUnits(partyUnits);
        ExpansionMechanics.SyncPartyWide();
    }

    private readonly List<UnitEntityData> _trackedUnitsBuffer = new();
    private readonly HashSet<UnitEntityData> _trackedUnitsSeen = new();
    private List<UnitEntityData> GetPartyUnits(Player player)
    {
        _trackedUnitsBuffer.Clear();
        _trackedUnitsSeen.Clear();
        if (player == null)
        {
            return _trackedUnitsBuffer;
        }
        try
        {
            AddList(player.PartyAndPets);
        }
        catch (Exception)
        {
            try
            {
                AddList(player.Party);
            }
            catch (Exception)
            {
            }
        }
        try
        {
            AddList(player.AllCharacters);
        }
        catch (Exception)
        {
        }
        return _trackedUnitsBuffer;
        void AddList(List<UnitEntityData> src)
        {
            if (src != null)
            {
                for (int i = 0; i < src.Count; i++)
                {
                    UnitEntityData unitEntityData = src[i];
                    if (!(unitEntityData == null) && unitEntityData.Descriptor != null)
                    {
                        UnitEntityData unitEntityData2 = unitEntityData.Master ?? unitEntityData;
                        UnitPartCompanion unitPartCompanion = unitEntityData2.Get<UnitPartCompanion>();
                        if ((unitPartCompanion == null || unitPartCompanion.State != CompanionState.ExCompanion) && (unitEntityData.IsPlayerFaction || unitEntityData2.IsPlayerFaction) && _trackedUnitsSeen.Add(unitEntityData))
                        {
                            _trackedUnitsBuffer.Add(unitEntityData);
                        }
                    }
                }
            }
        }
    }

    internal static ItemEntity GetBodySlotItem(UnitBody body, int index)
    {
        if (body == null)
        {
            return null;
        }
        switch (index)
        {
            case 0:
                return body.PrimaryHand?.MaybeItem;
            case 1:
                return body.SecondaryHand?.MaybeItem;
            case 2:
                return body.SecondaryHand?.MaybeShield;
            case 3:
                return body.Armor?.MaybeItem;
            case 4:
                return body.Shirt?.MaybeItem;
            case 5:
                return body.Belt?.MaybeItem;
            case 6:
                return body.Head?.MaybeItem;
            case 7:
                return body.Glasses?.MaybeItem;
            case 8:
                return body.Feet?.MaybeItem;
            case 9:
                return body.Gloves?.MaybeItem;
            case 10:
                return body.Neck?.MaybeItem;
            case 11:
                return body.Ring1?.MaybeItem;
            case 12:
                return body.Ring2?.MaybeItem;
            case 13:
                return body.Wrist?.MaybeItem;
            case 14:
                return body.Shoulders?.MaybeItem;
            case 15:
            case 16:
            case 17:
            case 18:
            case 19:
                {
                    UsableSlot[] quickSlots = body.QuickSlots;
                    int num = index - 15;
                    if (quickSlots == null || num >= quickSlots.Length)
                    {
                        return null;
                    }
                    return quickSlots[num]?.MaybeItem;
                }
            default:
                return null;
        }
    }

    private bool HasStateDrift()
    {
        Player player = Game.Instance?.Player;
        if (player == null)
        {
            return false;
        }
        List<UnitEntityData> partyUnits = GetPartyUnits(player);
        if (partyUnits == null)
        {
            return false;
        }
        int num = 0;
        for (int i = 0; i < partyUnits.Count; i++)
        {
            UnitEntityData unitEntityData = partyUnits[i];
            if (unitEntityData == null || unitEntityData.Descriptor == null)
            {
                continue;
            }
            num++;
            if (!_snapshots.TryGetValue(unitEntityData, out var value))
            {
                return true;
            }
            bool isDead = unitEntityData.Descriptor.State.IsDead;
            if (value.IsDead != isDead)
            {
                return true;
            }
            if (isDead)
            {
                continue;
            }
            UnitProgressionData progression = unitEntityData.Descriptor.Progression;
            UnitBody body = unitEntityData.Body;
            if (value.Level != progression.CharacterLevel || value.Mythic != progression.MythicLevel)
            {
                return true;
            }
            for (int j = 0; j < 20; j++)
            {
                if (value.Slots[j] != GetBodySlotItem(body, j))
                {
                    return true;
                }
            }
        }
        if (_snapshots.Count == num)
        {
            return _applied.Count > num;
        }
        return true;
    }

    private void UpdateSnapshot(UnitEntityData unit, bool isDead)
    {
        if (!_snapshots.TryGetValue(unit, out var value))
        {
            value = new UnitSnapshot();
            _snapshots[unit] = value;
        }
        value.IsDead = isDead;
        if (isDead)
        {
            for (int i = 0; i < 20; i++)
            {
                value.Slots[i] = null;
            }
            return;
        }
        UnitProgressionData progression = unit.Descriptor.Progression;
        UnitBody body = unit.Body;
        value.Level = progression.CharacterLevel;
        value.Mythic = progression.MythicLevel;
        for (int j = 0; j < 20; j++)
        {
            value.Slots[j] = GetBodySlotItem(body, j);
        }
    }

    private void PruneStaleUnits(List<UnitEntityData> units)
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
        _staleUnits.Clear();
        foreach (UnitEntityData key2 in _snapshots.Keys)
        {
            if (key2 == null || !units.Contains(key2))
            {
                _staleUnits.Add(key2);
            }
        }
        for (int j = 0; j < _staleUnits.Count; j++)
        {
            _snapshots.Remove(_staleUnits[j]);
        }
    }

    private void Reconcile(UnitEntityData unit)
    {
        Dictionary<BlueprintGuid, BlueprintUnitFact> dictionary = EvaluateDesired(unit);
        if (!_applied.TryGetValue(unit, out var value))
        {
            value = new Dictionary<BlueprintGuid, EntityFact>();
            _applied[unit] = value;
        }
        foreach (BlueprintGuid setFeatureGuid in _setFeatureGuids)
        {
            if (Registrar.RegisteredModGuids.Contains(setFeatureGuid) && (!value.TryGetValue(setFeatureGuid, out var value2) || !IsLiveFact(value2)))
            {
                Feature directSetFact = GetDirectSetFact(unit, setFeatureGuid);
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

    private Dictionary<BlueprintGuid, BlueprintUnitFact> EvaluateDesired(UnitEntityData unit)
    {
        _desiredBuffer.Clear();
        _visitedItemsBuffer.Clear();
        _equippedGuidsBuffer.Clear();
        UnitBody body = unit.Body;
        if (body == null || _data == null)
        {
            return _desiredBuffer;
        }
        for (int i = 0; i < 20; i++)
        {
            ItemEntity bodySlotItem = GetBodySlotItem(body, i);
            if (bodySlotItem != null && bodySlotItem.Blueprint != null && _visitedItemsBuffer.Add(bodySlotItem))
            {
                _equippedGuidsBuffer.Add(bodySlotItem.Blueprint.AssetGuid);
            }
        }
        if (_equippedGuidsBuffer.Count == 0)
        {
            return _desiredBuffer;
        }
        var points = Resonance.Count(_equippedGuidsBuffer);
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
            if (entityFact2 != null && entityFact2.IsActive && entityFact2.Blueprint != null && (entityFact2 is Ability || entityFact2 is ActivatableAbility) && !IsAbilityTemporarilyDisabled(entityFact2) && entityFact2.SourceAbility == null && (entityFact2.SourceItem == null || !_visitedItemsBuffer.Contains(entityFact2.SourceItem)))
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
