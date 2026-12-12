using System;
using System.Collections.Generic;
using HeroesWeaponVisuals;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items.Ecnchantments;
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
using Kingmaker.UnitLogic.Parts;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod;

internal sealed class Driver : MonoBehaviour, IUnitEquipmentHandler, IGlobalSubscriber, ISubscriber, IUnitActiveEquipmentSetHandler, ILevelUpCompleteUIHandler, IAreaActivationHandler, IAreaHandler, IPartyCombatHandler, IFullScreenUIHandler, IUnitSpawnHandler
{
    private sealed class UnitSnapshot
    {
        public int Level;

        public int Mythic;

        public string LastMythicClassName;

        public int ActiveHandSetIndex;

        public readonly ItemEntity[] Slots = new ItemEntity[27];

        public bool IsDead;
    }

    private const float BootstrapInterval = 0.5f;

    private const float FallbackInterval = 5f;

    private const int ResonantLevel = 13;

    private const int ResonantMythic = 6;

    private static readonly BlueprintGuid NativeEnduringSpellsGuid = BlueprintGuid.Parse("2f206e6d292bdfb4d981e99dcf08153f");

    private static readonly BlueprintGuid NativeEnduringSpellsGreaterGuid = BlueprintGuid.Parse("13f9269b3b48ae94c896f0371ce5e23c");

    private readonly List<ItemDef> _equippedDefsBuffer = new List<ItemDef>();

    private readonly HashSet<ItemEntity> _visitedItemsBuffer = new HashSet<ItemEntity>();

    private readonly List<UnitEntityData> _trackedUnitsBuffer = new List<UnitEntityData>();

    private readonly HashSet<UnitEntityData> _trackedUnitsSeen = new HashSet<UnitEntityData>();

    private bool _pendingInventorySweep = true;

    private static Driver _instance;

    private ModData _data;

    private ModEntry _entry;

    private float _bootstrapTimer;

    private float _fallbackTimer;

    private bool _bootstrapped;

    private bool _iconsEnsured;

    private bool _dirty = true;

    private bool _pendingCombatSettle;

    private bool _subscribed;

    private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _facts = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private readonly Dictionary<BlueprintGuid, BlueprintItemEnchantment> _enchantments = new Dictionary<BlueprintGuid, BlueprintItemEnchantment>();

    private readonly Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>> _applied = new Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>();

    private readonly Dictionary<UnitEntityData, UnitSnapshot> _snapshots = new Dictionary<UnitEntityData, UnitSnapshot>();

    private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

    private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _desiredBuffer = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private readonly List<BlueprintGuid> _removeFactKeys = new List<BlueprintGuid>();

    private readonly List<ItemEnchantment> _staleEnchantments = new List<ItemEnchantment>();

    private readonly List<UnitEntityData> _staleUnits = new List<UnitEntityData>();

    private readonly HashSet<UnitEntityData> _legacySwept = new HashSet<UnitEntityData>();

    private readonly HashSet<string> _seenSlugsBuffer = new HashSet<string>(StringComparer.Ordinal);

    private readonly List<EntityFact> _legacyFactsToRemove = new List<EntityFact>();

    private readonly HashSet<EntityFact> _validModAbilitySet = new HashSet<EntityFact>();

    private readonly HashSet<BlueprintGuid> _seenDesiredDirectGuids = new HashSet<BlueprintGuid>();

    private readonly List<EntityFact> _orphanAbilitiesToRemove = new List<EntityFact>();

    private readonly HashSet<BlueprintGuid> _desiredResoEnchants = new HashSet<BlueprintGuid>();

    private readonly HashSet<BlueprintGuid> _keptResoEnchants = new HashSet<BlueprintGuid>();

    private readonly HashSet<BlueprintGuid> _desiredNativeEnchants = new HashSet<BlueprintGuid>();

    private readonly HashSet<BlueprintGuid> _keptNativeEnchants = new HashSet<BlueprintGuid>();

    private static readonly Dictionary<string, string> MythicClassMarkers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Angel", "AngelMythicClass" },
        { "Demon", "DemonMythicClass" },
        { "Aeon", "AeonMythicClass" },
        { "Azata", "AzataMythicClass" },
        { "Lich", "LichMythicClass" },
        { "Trickster", "TricksterMythicClass" },
        { "Devil", "DevilMythicClass" },
        { "Legend", "LegendClass" },
        { "GoldDragon", "GoldenDragonClass" },
        { "Swarm", "SwarmThatWalksClass" }
    };

    internal void Init(ModData data, ModEntry entry)
    {
        _instance = this;
        _data = data;
        Resonance.BaseFacts.Add(data.Sets.CommanderEnduringT1);
        Resonance.BaseFacts.Add(data.Sets.CommanderEnduringT2);
        _entry = entry;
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
        if (previousItem != null)
        {
            StripResonanceEnchantments(previousItem);
            if (previousItem.HoldingSlot == null)
            {
                ResetUnequippedToBaseTier(previousItem);
            }
        }
        UnitEntityData unitEntityData = slot?.Owner?.Unit;
        if (unitEntityData == null || unitEntityData.IsPlayerFaction)
        {
            if (unitEntityData != null)
            {
                EquipmentMechanics.InvalidateUnit(unitEntityData);
            }
            else
            {
                EquipmentMechanics.InvalidateAllCaches();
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
                EquipmentMechanics.InvalidateUnit(unit.Unit);
            }
            else
            {
                EquipmentMechanics.InvalidateAllCaches();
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
                EquipmentMechanics.InvalidateUnit(unit);
            }
            else
            {
                EquipmentMechanics.InvalidateAllCaches();
            }
            _dirty = true;
        }
    }

    public void OnAreaActivated()
    {
        EquipmentMechanics.InvalidateAllCaches();
        _dirty = true;
        _pendingInventorySweep = true;
        Player player = Game.Instance?.Player;
        if (player != null && !player.IsInCombat)
        {
            _pendingCombatSettle = true;
        }
    }

    public void OnAreaBeginUnloading()
    {
        _applied.Clear();
        _snapshots.Clear();
        _legacySwept.Clear();
        EquipmentMechanics.OnAreaUnload();
        _dirty = true;
        _pendingInventorySweep = true;
    }

    public void OnAreaDidLoad()
    {
        _dirty = true;
    }

    public void HandlePartyCombatStateChanged(bool inCombat)
    {
        if (!inCombat)
        {
            _pendingCombatSettle = true;
        }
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
        Bootstrap.Update();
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
        if (!_iconsEnsured)
        {
            try
            {
                Icons.Ensure(_data, _entry);
                _iconsEnsured = true;
            }
            catch (Exception ex2)
            {
                Warn("icons", ex2.Message);
            }
        }
        if (_pendingCombatSettle)
        {
            _pendingCombatSettle = false;
            Player player = Game.Instance?.Player;
            if (player != null && !player.IsInCombat)
            {
                SoulreaverRefund.SettleAfterCombat();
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
            Registrar.EnsureLocalizationUpToDate(_data);
            if (!HasStateDrift())
            {
                return;
            }
        }
        _dirty = false;
        _fallbackTimer = 0f;
        Registrar.EnsureLocalizationUpToDate(_data);
        Player player2 = Game.Instance?.Player;
        if (player2 == null)
        {
            return;
        }
        if (!player2.IsInCombat)
        {
            SoulreaverRefund.SettleAfterCombat();
        }
        List<UnitEntityData> partyUnits = GetPartyUnits(player2);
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
            catch (Exception ex3)
            {
                Warn("unit-sync", unitEntityData.CharacterName + ": " + ex3.Message);
            }
        }
        if (_pendingInventorySweep)
        {
            _pendingInventorySweep = false;
            SweepInventoryDynastyWeapons(player2);
        }
        PruneStaleUnits(partyUnits);
        EquipmentMechanics.SyncPartyWide();
    }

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

    private static ItemEntity GetBodySlotItem(UnitBody body, int index)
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
                return body.Armor?.MaybeItem;
            case 3:
                return body.Shirt?.MaybeItem;
            case 4:
                return body.Belt?.MaybeItem;
            case 5:
                return body.Head?.MaybeItem;
            case 6:
                return body.Glasses?.MaybeItem;
            case 7:
                return body.Feet?.MaybeItem;
            case 8:
                return body.Gloves?.MaybeItem;
            case 9:
                return body.Neck?.MaybeItem;
            case 10:
                return body.Ring1?.MaybeItem;
            case 11:
                return body.Ring2?.MaybeItem;
            case 12:
                return body.Wrist?.MaybeItem;
            case 13:
                return body.Shoulders?.MaybeItem;
            default:
                {
                    if (index >= 22) return HeroesEquipmentExpansion.Driver.GetBodySlotItem(body, index - 7);
                    int num = (index - 14) / 2;
                    bool flag = (index - 14) % 2 == 1;
                    IList<HandsEquipmentSet> handsEquipmentSets = body.HandsEquipmentSets;
                    if (handsEquipmentSets == null || num < 0 || num >= handsEquipmentSets.Count || handsEquipmentSets[num] == null)
                    {
                        return null;
                    }
                    if (!flag)
                    {
                        return handsEquipmentSets[num].PrimaryHand?.MaybeItem;
                    }
                    return handsEquipmentSets[num].SecondaryHand?.MaybeItem;
                }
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
            if (value.Level != progression.CharacterLevel || value.Mythic != progression.MythicLevel || value.ActiveHandSetIndex != (body?.CurrentHandEquipmentSetIndex ?? (-1)) || !string.Equals(value.LastMythicClassName, progression.LastMythicClass?.name, StringComparison.Ordinal))
            {
                return true;
            }
            for (int j = 0; j < value.Slots.Length; j++)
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
            value.ActiveHandSetIndex = -1;
            for (int i = 0; i < 27; i++)
            {
                value.Slots[i] = null;
            }
            return;
        }
        UnitProgressionData progression = unit.Descriptor.Progression;
        UnitBody body = unit.Body;
        value.Level = progression.CharacterLevel;
        value.Mythic = progression.MythicLevel;
        value.LastMythicClassName = progression.LastMythicClass?.name;
        value.ActiveHandSetIndex = body?.CurrentHandEquipmentSetIndex ?? (-1);
        for (int j = 0; j < value.Slots.Length; j++)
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
            _legacySwept.Remove(_staleUnits[j]);
        }
    }

    private void SweepLegacyStubFacts(UnitEntityData unit)
    {
        if (_data == null || _data.LegacyStubGuidSet.Count == 0 || !_legacySwept.Add(unit))
        {
            return;
        }
        List<EntityFact> list = unit.Facts?.List;
        if (list == null || list.Count == 0)
        {
            return;
        }
        _legacyFactsToRemove.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            EntityFact entityFact = list[i];
            if (entityFact?.Blueprint != null && _data.LegacyStubGuidSet.Contains(entityFact.Blueprint.AssetGuid))
            {
                _legacyFactsToRemove.Add(entityFact);
            }
        }
        for (int j = 0; j < _legacyFactsToRemove.Count; j++)
        {
            unit.Descriptor.RemoveFact(_legacyFactsToRemove[j]);
        }
        _legacyFactsToRemove.Clear();
    }

    private void Reconcile(UnitEntityData unit)
    {
        SweepLegacyStubFacts(unit);
        Dictionary<BlueprintGuid, BlueprintUnitFact> dictionary = Desired(unit);
        if (!_applied.TryGetValue(unit, out var value))
        {
            value = new Dictionary<BlueprintGuid, EntityFact>();
            _applied[unit] = value;
        }
        foreach (var guid in Resonance.BaseFacts)
        {
            var found = HeroesEquipmentExpansion.Driver.GetDirectSetFact(unit, guid);
            if (found != null) value[guid] = found; else value.Remove(guid);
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
            EntityFact entityFact = value[key];
            value.Remove(key);
            if (entityFact != null)
            {
                unit.Descriptor.RemoveFact(entityFact);
            }
        }
        for (int j = 0; j < _data.PathResourceFeatureGuids.Count; j++)
        {
            BlueprintGuid blueprintGuid = _data.PathResourceFeatureGuids[j];
            if (dictionary.ContainsKey(blueprintGuid))
            {
                continue;
            }
            BlueprintUnitFact blueprintUnitFact = Fact(blueprintGuid);
            if (blueprintUnitFact != null)
            {
                EntityFact fact = unit.Descriptor.GetFact(blueprintUnitFact);
                if (fact != null)
                {
                    unit.Descriptor.RemoveFact(fact);
                }
            }
        }
        foreach (KeyValuePair<BlueprintGuid, BlueprintUnitFact> item in dictionary)
        {
            if (value.ContainsKey(item.Key))
            {
                continue;
            }
            if (unit.HasFact(item.Value))
            {
                value[item.Key] = null;
                continue;
            }
            EntityFact entityFact2 = unit.Descriptor.AddFact(item.Value);
            value[item.Key] = entityFact2;
            if (entityFact2 == null)
            {
                Warn("grant", "AddFact returned null for " + item.Value.name);
            }
        }
        ReconcileCommanderEnduringSync(unit, dictionary, value);
        ReconcileEnchantments(unit);
        SweepOrphanModAbilities(unit, dictionary, value);
        EquipmentMechanics.SyncUnit(unit);
    }

    private void ReconcileCommanderEnduringSync(UnitEntityData unit, Dictionary<BlueprintGuid, BlueprintUnitFact> desired, Dictionary<BlueprintGuid, EntityFact> applied)
    {
        SetFeaturesDef setFeaturesDef = _data?.Sets;
        if (setFeaturesDef != null && !(unit == null) && unit.IsMainCharacter)
        {
            EnsureNativeFactBacked(unit, desired, applied, setFeaturesDef.CommanderEnduringT1, NativeEnduringSpellsGuid);
            EnsureNativeFactBacked(unit, desired, applied, setFeaturesDef.CommanderEnduringT2, NativeEnduringSpellsGreaterGuid);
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
            if (applied.TryGetValue(carrierGuid, out var value2) && value2 != null)
            {
                unit.Descriptor.RemoveFact(value2);
            }
            applied[carrierGuid] = unit.Descriptor.AddFact(value);
        }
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
            if (item.Value != null)
            {
                _validModAbilitySet.Add(item.Value);
                _seenDesiredDirectGuids.Add(item.Key);
            }
        }
        for (int l = 0; l < list.Count; l++)
        {
            EntityFact entityFact2 = list[l];
            if (entityFact2 != null && entityFact2.IsActive && entityFact2.Blueprint != null && (entityFact2 is Ability || entityFact2 is ActivatableAbility) && !IsAbilityTemporarilyDisabled(entityFact2))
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
            Warn("cleanup", $"removed orphan/duplicate mod ability {entityFact3.Blueprint.name} ({entityFact3.Blueprint.AssetGuid}) from {unit.CharacterName}");
            unit.Descriptor.RemoveFact(entityFact3);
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

    private void ReconcileEnchantments(UnitEntityData unit)
    {
        UnitBody body = unit.Body;
        if (body == null)
        {
            return;
        }
        _visitedItemsBuffer.Clear();
        ReconcileSlotEnchantment(unit, body.PrimaryHand, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.SecondaryHand, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Armor, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Shirt, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Belt, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Head, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Glasses, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Feet, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Gloves, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Neck, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Ring1, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Ring2, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Wrist, allowResonance: true);
        ReconcileSlotEnchantment(unit, body.Shoulders, allowResonance: true);
        IList<HandsEquipmentSet> handsEquipmentSets = body.HandsEquipmentSets;
        if (handsEquipmentSets == null)
        {
            return;
        }
        for (int i = 0; i < handsEquipmentSets.Count; i++)
        {
            HandsEquipmentSet handsEquipmentSet = handsEquipmentSets[i];
            if (handsEquipmentSet != null)
            {
                ReconcileSlotEnchantment(unit, handsEquipmentSet.PrimaryHand, allowResonance: false);
                ReconcileSlotEnchantment(unit, handsEquipmentSet.SecondaryHand, allowResonance: false);
            }
        }
    }

    private void ReconcileSlotEnchantment(UnitEntityData unit, ItemSlot slot, bool allowResonance)
    {
        ItemEntity itemEntity = slot?.MaybeItem;
        if (itemEntity == null || itemEntity.Blueprint == null || !_visitedItemsBuffer.Add(itemEntity) || !_data.ItemsByGuid.TryGetValue(itemEntity.Blueprint.AssetGuid, out var value))
        {
            return;
        }
        TierDef tierDef = BestTier(value, unit);
        BlueprintGuid blueprintGuid = ((!value.IsStatic) ? (tierDef?.EnchantGuid ?? BlueprintGuid.Empty) : ((value.Static != null) ? value.Static.EnchantGuid : BlueprintGuid.Empty));
        if (blueprintGuid == BlueprintGuid.Empty)
        {
            return;
        }
        try
        {
            ApplyTierAndNativeEnchantments(itemEntity, value, blueprintGuid, tierDef);
            if (value.ResonanceEnchantGuids.Count > 0)
            {
                if (allowResonance)
                {
                    ReconcileResonanceEnchantments(unit, itemEntity, value);
                }
                else
                {
                    StripResonanceEnchantments(itemEntity);
                }
            }
        }
        catch (Exception ex)
        {
            Warn("ench", itemEntity.Blueprint.name + ": " + ex.Message);
        }
    }

    private void ApplyTierAndNativeEnchantments(ItemEntity item, ItemDef def, BlueprintGuid desiredTierEnchant, TierDef targetTier)
    {
        ItemEnchantment itemEnchantment = null;
        _staleEnchantments.Clear();
        foreach (ItemEnchantment enchantment in item.Enchantments)
        {
            BlueprintItemEnchantment blueprint = enchantment.Blueprint;
            if (blueprint == null)
            {
                continue;
            }
            BlueprintGuid assetGuid = blueprint.AssetGuid;
            if (def.TierEnchantGuids.Contains(assetGuid))
            {
                if (itemEnchantment == null && assetGuid == desiredTierEnchant)
                {
                    itemEnchantment = enchantment;
                }
                else
                {
                    _staleEnchantments.Add(enchantment);
                }
            }
        }
        for (int i = 0; i < _staleEnchantments.Count; i++)
        {
            item.RemoveEnchantment(_staleEnchantments[i]);
        }
        if (itemEnchantment == null)
        {
            if (!_enchantments.TryGetValue(desiredTierEnchant, out var value) || value == null)
            {
                value = ResourcesLibrary.TryGetBlueprint<BlueprintItemEnchantment>(desiredTierEnchant);
                if (value != null)
                {
                    _enchantments[desiredTierEnchant] = value;
                }
            }
            if (value != null)
            {
                item.AddEnchantment(value, null);
            }
            else
            {
                BlueprintGuid blueprintGuid = desiredTierEnchant;
                Warn("ench", "tier enchantment not found: " + blueprintGuid.ToString());
            }
        }
        if (def.ManagedNativeEnchantGuids.Count > 0 && targetTier != null)
        {
            ReconcileNativeEnchantments(item, def, targetTier);
        }
    }

    private void ResetUnequippedToBaseTier(ItemEntity item)
    {
        if (item == null || item.Blueprint == null || _data == null || !_data.ItemsByGuid.TryGetValue(item.Blueprint.AssetGuid, out var value) || value.IsStatic || value.Tiers.Count == 0)
        {
            return;
        }
        TierDef tierDef = value.Tiers[0];
        if (tierDef == null || tierDef.EnchantGuid == BlueprintGuid.Empty)
        {
            return;
        }
        try
        {
            ApplyTierAndNativeEnchantments(item, value, tierDef.EnchantGuid, tierDef);
            if (value.ResonanceEnchantGuids.Count > 0)
            {
                StripResonanceEnchantments(item);
            }
        }
        catch (Exception ex)
        {
            Warn("unequip-reset", item.Blueprint.name + ": " + ex.Message);
        }
    }

    private void SweepInventoryDynastyWeapons(Player player)
    {
        List<ItemEntity> list = player?.Inventory?.Items;
        if (list == null || _data == null)
        {
            return;
        }
        for (int i = 0; i < list.Count; i++)
        {
            ItemEntity itemEntity = list[i];
            if (itemEntity != null && itemEntity.Blueprint != null && itemEntity.HoldingSlot == null && _data.ItemsByGuid.TryGetValue(itemEntity.Blueprint.AssetGuid, out var value) && !value.IsStatic && value.Tiers.Count != 0)
            {
                ResetUnequippedToBaseTier(itemEntity);
            }
        }
    }

    private void ReconcileNativeEnchantments(ItemEntity item, ItemDef def, TierDef bestTier)
    {
        _desiredNativeEnchants.Clear();
        _keptNativeEnchants.Clear();
        List<BlueprintGuid> nativeEnchantGuids = bestTier.NativeEnchantGuids;
        for (int i = 0; i < nativeEnchantGuids.Count; i++)
        {
            if (nativeEnchantGuids[i] != BlueprintGuid.Empty)
            {
                _desiredNativeEnchants.Add(nativeEnchantGuids[i]);
            }
        }
        _staleEnchantments.Clear();
        foreach (ItemEnchantment enchantment in item.Enchantments)
        {
            BlueprintItemEnchantment blueprintItemEnchantment = enchantment?.Blueprint;
            if (blueprintItemEnchantment != null)
            {
                BlueprintGuid assetGuid = blueprintItemEnchantment.AssetGuid;
                if (def.ManagedNativeEnchantGuids.Contains(assetGuid) && (!_desiredNativeEnchants.Contains(assetGuid) || !_keptNativeEnchants.Add(assetGuid)))
                {
                    _staleEnchantments.Add(enchantment);
                }
            }
        }
        for (int j = 0; j < _staleEnchantments.Count; j++)
        {
            item.RemoveEnchantment(_staleEnchantments[j]);
        }
        for (int k = 0; k < nativeEnchantGuids.Count; k++)
        {
            BlueprintGuid blueprintGuid = nativeEnchantGuids[k];
            if (blueprintGuid == BlueprintGuid.Empty || _keptNativeEnchants.Contains(blueprintGuid))
            {
                continue;
            }
            if (!_enchantments.TryGetValue(blueprintGuid, out var value) || value == null)
            {
                value = ResourcesLibrary.TryGetBlueprint<BlueprintItemEnchantment>(blueprintGuid);
                if (value != null)
                {
                    _enchantments[blueprintGuid] = value;
                }
            }
            if (value != null)
            {
                item.AddEnchantment(value, null);
                _keptNativeEnchants.Add(blueprintGuid);
            }
            else
            {
                BlueprintGuid blueprintGuid2 = blueprintGuid;
                Warn("native-ench", "native enchantment not found: " + blueprintGuid2.ToString());
            }
        }
    }

    private void StripResonanceEnchantments(ItemEntity item)
    {
        if (item == null || item.Blueprint == null || _data == null || !_data.ItemsByGuid.TryGetValue(item.Blueprint.AssetGuid, out var value) || value.ResonanceEnchantGuids.Count == 0)
        {
            return;
        }
        try
        {
            _staleEnchantments.Clear();
            foreach (ItemEnchantment enchantment in item.Enchantments)
            {
                BlueprintItemEnchantment blueprintItemEnchantment = enchantment?.Blueprint;
                if (blueprintItemEnchantment != null && value.ResonanceEnchantGuids.Contains(blueprintItemEnchantment.AssetGuid))
                {
                    _staleEnchantments.Add(enchantment);
                }
            }
            for (int i = 0; i < _staleEnchantments.Count; i++)
            {
                item.RemoveEnchantment(_staleEnchantments[i]);
            }
        }
        catch (Exception ex)
        {
            Warn("reso-ench-strip", item.Blueprint.name + ": " + ex.Message);
        }
    }

    private void ReconcileResonanceEnchantments(UnitEntityData unit, ItemEntity item, ItemDef def)
    {
        _desiredResoEnchants.Clear();
        _keptResoEnchants.Clear();
        CollectDesiredResonanceEnchants(unit, def, _desiredResoEnchants);
        _staleEnchantments.Clear();
        foreach (ItemEnchantment enchantment in item.Enchantments)
        {
            BlueprintItemEnchantment blueprintItemEnchantment = enchantment?.Blueprint;
            if (blueprintItemEnchantment != null)
            {
                BlueprintGuid assetGuid = blueprintItemEnchantment.AssetGuid;
                if (def.ResonanceEnchantGuids.Contains(assetGuid) && (!_desiredResoEnchants.Contains(assetGuid) || !_keptResoEnchants.Add(assetGuid)))
                {
                    _staleEnchantments.Add(enchantment);
                }
            }
        }
        for (int i = 0; i < _staleEnchantments.Count; i++)
        {
            item.RemoveEnchantment(_staleEnchantments[i]);
        }
        foreach (BlueprintGuid desiredResoEnchant in _desiredResoEnchants)
        {
            if (_keptResoEnchants.Contains(desiredResoEnchant))
            {
                continue;
            }
            if (!_enchantments.TryGetValue(desiredResoEnchant, out var value) || value == null)
            {
                value = ResourcesLibrary.TryGetBlueprint<BlueprintItemEnchantment>(desiredResoEnchant);
                if (value != null)
                {
                    _enchantments[desiredResoEnchant] = value;
                }
            }
            if (value != null)
            {
                item.AddEnchantment(value, null);
                continue;
            }
            BlueprintGuid blueprintGuid = desiredResoEnchant;
            Warn("reso-ench", "resonance enchantment not found: " + blueprintGuid.ToString());
        }
    }

    private void CollectDesiredResonanceEnchants(UnitEntityData unit, ItemDef def, HashSet<BlueprintGuid> output)
    {
        if (unit?.Descriptor?.Progression == null || def == null || def.IsStatic)
        {
            return;
        }
        int characterLevel = unit.Descriptor.Progression.CharacterLevel;
        int mythicLevel = unit.Descriptor.Progression.MythicLevel;
        if (characterLevel < 13 || mythicLevel < 6)
        {
            return;
        }
        List<ResonanceDef> resonances = def.Resonances;
        if (resonances == null || resonances.Count == 0)
        {
            return;
        }
        for (int i = 0; i < resonances.Count; i++)
        {
            ResonanceDef resonanceDef = resonances[i];
            if (resonanceDef == null || resonanceDef.Kind == "skipped" || (resonanceDef.Kind != "path_resource" && !PathMatches(unit, resonanceDef.Path)))
            {
                continue;
            }
            switch (resonanceDef.Kind)
            {
                case "active":
                    {
                        BucketDef bucketDef3 = null;
                        for (int k = 0; k < resonanceDef.Buckets.Count; k++)
                        {
                            BucketDef bucketDef4 = resonanceDef.Buckets[k];
                            if (mythicLevel >= bucketDef4.Rank && (bucketDef3 == null || bucketDef4.Rank > bucketDef3.Rank))
                            {
                                bucketDef3 = bucketDef4;
                            }
                        }
                        if (bucketDef3 != null && bucketDef3.EnchantGuid != BlueprintGuid.Empty)
                        {
                            output.Add(bucketDef3.EnchantGuid);
                        }
                        break;
                    }
                case "passive":
                case "rage_plus":
                    if (resonanceDef.EnchantGuid != BlueprintGuid.Empty)
                    {
                        output.Add(resonanceDef.EnchantGuid);
                    }
                    break;
                case "path_resource":
                    {
                        string a = unit.Descriptor.Progression.LastMythicClass?.name;
                        BucketDef bucketDef = null;
                        for (int j = 0; j < resonanceDef.Buckets.Count; j++)
                        {
                            BucketDef bucketDef2 = resonanceDef.Buckets[j];
                            if (mythicLevel >= bucketDef2.Rank && bucketDef2.Path != null && MythicClassMarkers.TryGetValue(bucketDef2.Path, out var value) && string.Equals(a, value, StringComparison.OrdinalIgnoreCase) && (bucketDef == null || bucketDef2.Rank > bucketDef.Rank))
                            {
                                bucketDef = bucketDef2;
                            }
                        }
                        if (bucketDef != null && bucketDef.EnchantGuid != BlueprintGuid.Empty)
                        {
                            output.Add(bucketDef.EnchantGuid);
                        }
                        break;
                    }
            }
        }
    }

    private static TierDef BestTier(ItemDef def, UnitEntityData unit)
    {
        if (def == null || def.IsStatic || unit?.Descriptor?.Progression == null)
        {
            return null;
        }
        int characterLevel = unit.Descriptor.Progression.CharacterLevel;
        TierDef tierDef = null;
        for (int i = 0; i < def.Tiers.Count; i++)
        {
            TierDef tierDef2 = def.Tiers[i];
            if (characterLevel >= tierDef2.Level && (tierDef == null || tierDef2.Stage > tierDef.Stage))
            {
                tierDef = tierDef2;
            }
        }
        return tierDef;
    }

    private Dictionary<BlueprintGuid, BlueprintUnitFact> Desired(UnitEntityData unit)
    {
        _desiredBuffer.Clear();
        _equippedDefsBuffer.Clear();
        _visitedItemsBuffer.Clear();
        UnitBody body = unit.Body;
        if (body == null)
        {
            return _desiredBuffer;
        }
        int characterLevel = unit.Descriptor.Progression.CharacterLevel;
        int mythicLevel = unit.Descriptor.Progression.MythicLevel;
        for (int i = 0; i < 14; i++)
        {
            ItemEntity bodySlotItem = GetBodySlotItem(body, i);
            if (bodySlotItem != null && _visitedItemsBuffer.Add(bodySlotItem))
            {
                EvaluateEquippedItem(unit, bodySlotItem, characterLevel, mythicLevel);
            }
        }
        var points = Resonance.Count(Resonance.Gear(unit));
        foreach (var t in Resonance.Tiers)
            if (t.s < 2 && points[t.s] >= t.need) Add(_desiredBuffer, t.guid, null);
        if (unit.IsMainCharacter)
        {
            int max = 0; foreach (var n in points) max = Math.Max(max, n);
            if (max >= 2) Add(_desiredBuffer, _data.Sets.CommanderEnduringT1, null);
            if (max >= 4) Add(_desiredBuffer, _data.Sets.CommanderEnduringT2, null);
        }
        return _desiredBuffer;
    }

    private void EvaluateEquippedItem(UnitEntityData unit, ItemEntity itemEntity, int level, int mythic)
    {
        if (itemEntity == null || itemEntity.Blueprint == null || !_data.ItemsByGuid.TryGetValue(itemEntity.Blueprint.AssetGuid, out var value))
        {
            return;
        }
        _equippedDefsBuffer.Add(value);
        if (value.IsStatic)
        {
            return;
        }
        TierDef tierDef = null;
        for (int i = 0; i < value.Tiers.Count; i++)
        {
            TierDef tierDef2 = value.Tiers[i];
            if (level >= tierDef2.Level && (tierDef == null || tierDef2.Stage > tierDef.Stage))
            {
                tierDef = tierDef2;
            }
        }
        if (tierDef == null)
        {
            return;
        }
        if (value.Disjunction != null && tierDef.Stage == value.Disjunction.Stage)
        {
            Add(_desiredBuffer, value.Disjunction.FactGuid, value.Disjunction.Guid);
        }
        if (value.Resonances != null && value.Resonances.Count > 0)
        {
            for (int j = 0; j < value.Resonances.Count; j++)
            {
                EvaluateResonance(unit, level, mythic, value.Resonances[j]);
            }
        }
        else if (value.Resonance != null)
        {
            EvaluateResonance(unit, level, mythic, value.Resonance);
        }
    }

    private void EvaluateResonance(UnitEntityData unit, int level, int mythic, ResonanceDef resonance)
    {
        if (resonance == null || resonance.Kind == "skipped" || level < 13 || mythic < 6 || (resonance.Kind != "path_resource" && !PathMatches(unit, resonance.Path)))
        {
            return;
        }
        switch (resonance.Kind)
        {
            case "active":
                {
                    BucketDef bucketDef3 = null;
                    for (int j = 0; j < resonance.Buckets.Count; j++)
                    {
                        BucketDef bucketDef4 = resonance.Buckets[j];
                        if (mythic >= bucketDef4.Rank && (bucketDef3 == null || bucketDef4.Rank > bucketDef3.Rank))
                        {
                            bucketDef3 = bucketDef4;
                        }
                    }
                    if (bucketDef3 != null)
                    {
                        Add(_desiredBuffer, bucketDef3.FeatureGuid, bucketDef3.Feature);
                    }
                    break;
                }
            case "passive":
                Add(_desiredBuffer, resonance.NativeBlueprintGuid, resonance.NativeGuid);
                break;
            case "rage_plus":
                Add(_desiredBuffer, resonance.FeatureGuid, resonance.Feature);
                break;
            case "path_resource":
                {
                    string a = unit.Descriptor.Progression.LastMythicClass?.name;
                    BucketDef bucketDef = null;
                    for (int i = 0; i < resonance.Buckets.Count; i++)
                    {
                        BucketDef bucketDef2 = resonance.Buckets[i];
                        if (mythic >= bucketDef2.Rank && bucketDef2.Path != null && MythicClassMarkers.TryGetValue(bucketDef2.Path, out var value) && string.Equals(a, value, StringComparison.OrdinalIgnoreCase) && (bucketDef == null || bucketDef2.Rank > bucketDef.Rank))
                        {
                            bucketDef = bucketDef2;
                        }
                    }
                    if (bucketDef != null)
                    {
                        Add(_desiredBuffer, bucketDef.FeatureGuid, bucketDef.Feature);
                    }
                    break;
                }
        }
    }

    private void Add(Dictionary<BlueprintGuid, BlueprintUnitFact> result, BlueprintGuid guid, string rawGuid)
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

    private static bool PathMatches(UnitEntityData unit, string path)
    {
        if (string.IsNullOrEmpty(path) || path == "*")
        {
            return false;
        }
        if (!MythicClassMarkers.TryGetValue(path, out var value))
        {
            return false;
        }
        List<ClassData> classes = unit.Descriptor.Progression.Classes;
        if (classes == null)
        {
            return false;
        }
        foreach (ClassData item in classes)
        {
            BlueprintCharacterClass blueprintCharacterClass = item?.CharacterClass;
            if (blueprintCharacterClass != null && string.Equals(blueprintCharacterClass.name, value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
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
