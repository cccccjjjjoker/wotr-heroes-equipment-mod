using System;
using System.Collections.Generic;
using HeroesWeaponVisuals;
using Expansion = HeroesEquipmentExpansion;
using ExpansionMechanics = HeroesEquipmentExpansion.ExpansionMechanics;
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
using Kingmaker.UI.UnitSettings;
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

        public readonly ItemEntity[] Slots = new ItemEntity[28];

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

    private readonly List<UnitEntityData> _activeParty = new();
    private bool _refreshParty;

    private bool _pendingInventorySweep = true;

    private static Driver _instance;

    private ModData _data;
    private readonly Dictionary<BlueprintGuid, ItemDef> dynastyFeatures = new();

    private ModEntry _entry;

    private float _bootstrapTimer;

    private float _nextRosterCheck;

    private bool _bootstrapped;
    private float _iconRetryDelay;

    private bool _iconsEnsured;

    private readonly EquipmentChanges<UnitEntityData> _changes = new();
    private readonly Resonance.Scores _scores = new();
    private readonly Expansion.Driver.FactOrigins _origins = new();
    private readonly Expansion.Driver Extra = new();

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
        Extra.Init(data.Ashan, entry);
        dynastyFeatures.Clear();
        foreach (var item in data.Items)
            if (!item.IsStatic)
                foreach (var tier in item.Tiers)
                    if (tier.FeatureGuid != BlueprintGuid.Empty) dynastyFeatures[tier.FeatureGuid] = item;
        Resonance.BaseFacts.Add(SacredArms.Feature);
        Resonance.BaseFacts.Add(data.Sets.CommanderEnduringT1);
        Resonance.BaseFacts.Add(data.Sets.CommanderEnduringT2);
        _entry = entry;
        if (!_subscribed)
        {
            EventBus.Subscribe(this);
            _subscribed = true;
        }
        _changes.RefreshAll();
    }

    internal static void RefreshLocalization()
    {
        if (_instance == null || !Main.Enabled) return;
        if (_instance._bootstrapped) Registrar.EnsureLocalizationUpToDate(_instance._data);
    }

    internal static void NotifyEnabled()
    {
        if (_instance != null)
        {
            EquipmentIndex.Clear();
            _instance._changes.RefreshAll();
            RefreshLocalization();
        }
    }

    private void OnApplicationQuit()
    {
        StaffEffects.Release();
        EquipmentLook.Release();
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
                ExpansionMechanics.ForgetWeapon(previousItem);
                ResetUnequippedToBaseTier(previousItem);
            }
        }
        MarkChanged(slot?.Owner?.Unit);
    }

    public void HandleUnitChangeActiveEquipmentSet(UnitDescriptor unit) => MarkChanged(unit?.Unit);

    public void HandleLevelUpComplete(UnitEntityData unit, bool isChargen) => MarkChanged(unit);

    internal static void QueueHands(UnitEntityData unit) => _instance?.MarkChanged(unit);

    private void MarkChanged(UnitEntityData unit)
    {
        ResonanceMagic.InvalidatePrices();
        if (unit == null)
        {
            EquipmentMechanics.InvalidateAllCaches();
            ExpansionMechanics.InvalidateAllCaches();
            EquipmentIndex.Clear();
            _changes.RefreshAll();
        }
        else if (unit.IsPlayerFaction)
        {
            EquipmentIndex.Invalidate(unit);
            EquipmentMechanics.InvalidateUnit(unit);
            ExpansionMechanics.InvalidateUnit(unit);
            _changes.Mark(unit);
        }
    }

    private bool checkLoaded;

    public void OnAreaActivated()
    {
        checkLoaded = true;
        EquipmentIndex.Clear();
        ChainCasting.ResetCombat();
        EquipmentMechanics.InvalidateAllCaches();
        ExpansionMechanics.InvalidateAllCaches();
        _changes.RefreshAll();
        _pendingInventorySweep = true;
        Player player = Game.Instance?.Player;
        if (player != null && !player.IsInCombat)
        {
            _pendingCombatSettle = true;
        }
    }

    public void OnAreaBeginUnloading()
    {
        checkLoaded = false;
        CodexPanel.Reset();
        Arsinoe.Reset();
        foreach (var unit in _snapshots.Keys) ExpansionMechanics.DropHands(unit);
        _applied.Clear();
        _snapshots.Clear();
        _legacySwept.Clear();
        ChainCasting.ResetCombat();
        EquipmentMechanics.OnAreaUnload();
        Extra.Unload();
        Resonance.ClearFactTypes();
        EquipmentIndex.Clear();
        _changes.Reset();
        _activeParty.Clear();
        _trackedUnitsBuffer.Clear();
        _trackedUnitsSeen.Clear();
        _pendingInventorySweep = true;
    }

    public void OnAreaDidLoad()
    {
        _changes.RefreshAll();
    }

    public void HandlePartyCombatStateChanged(bool inCombat)
    {
        _refreshParty = true;
        if (!inCombat)
        {
            ChainCasting.ResetCombat();
            _pendingCombatSettle = true;
        }
        _changes.CheckRoster();
    }

    public void HandleFullScreenUiChanged(bool state, FullScreenUIType fullScreenUIType)
    {
        if (!state) _changes.CheckRoster();
    }

    public void HandleUnitSpawned(UnitEntityData unit)
    {
        if (unit != null && unit.IsPlayerFaction) MarkChanged(unit);
    }

    private void Update()
    {
        Bootstrap.Update();
        if (!Main.Enabled)
        {
            return;
        }
        if (!_bootstrapped || !_iconsEnsured) PrepareMain();
        if (!_bootstrapped) return;
        float now = Time.unscaledTime;
        if (!_changes.Pending && now < _nextRosterCheck) return;
        bool periodic = now >= _nextRosterCheck;
        if (periodic) _nextRosterCheck = now + FallbackInterval;
        var player = Game.Instance?.Player;
        if (player == null)
        {
            // Keep pending work until the player is available.
            _changes.RefreshAll();
            return;
        }
        if (checkLoaded)
        {
            checkLoaded = false;
            CodexPanel.Loaded(player);
            Wilcer.Loaded(player);
            Arsinoe.Loaded(player);
            Stock037.Loaded(player);
            GrantRecovery.Check(player);
        }
        if (periodic) ExpansionMechanics.TickTrackedModifiers();
        if (periodic && !EquipmentLocale.EventDriven) RefreshLocalization();
        if (_pendingCombatSettle)
        {
            _pendingCombatSettle = false;
            if (!player.IsInCombat) SoulreaverRefund.SettleAfterCombat();
        }
        bool requested = _changes.Pending;
        _changes.Begin();
        try
        {
            SyncRoster(player, requested);
        }
        finally
        {
            _changes.End();
        }
    }

    private void PrepareMain()
    {
        if (!_bootstrapped)
        {
            _bootstrapTimer += Time.unscaledDeltaTime;
            if (_bootstrapTimer < BootstrapInterval)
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
                if (_bootstrapped) Extra.VerifyRods();
                _changes.RefreshAll();
            }
            catch (Exception ex)
            {
                Warn("bootstrap", ex.Message);
                return;
            }
        }
        if (!_iconsEnsured && (_iconRetryDelay -= Time.unscaledDeltaTime) <= 0f)
        {
            _iconRetryDelay = BootstrapInterval;
            try
            {
                _iconsEnsured = Icons.Ensure(_data, _entry);
            }
            catch (Exception ex2)
            {
                Warn("icons", ex2.Message);
            }
        }
    }

    private void SyncRoster(Player player, bool requested)
    {
        var units = EquipmentRoster.Collect(player, _trackedUnitsBuffer, _trackedUnitsSeen, out int activeCount);
        bool changed = _changes.FullPass || _refreshParty || _snapshots.Count != units.Count;
        _refreshParty = false;
        if (EquipmentChanges<UnitEntityData>.UpdateParty(_activeParty, units, activeCount))
            changed = true;
        foreach (var unit in units)
        {
            if (unit == null || unit.Descriptor == null) continue;
            bool dead = unit.Descriptor.State.IsDead;
            if (!_changes.Includes(unit) && !HasStateDrift(unit, dead))
            {
                // A timed modifier can expire without any equipment changing.
                if (!dead && requested)
                {
                    if (_bootstrapped) EquipmentMechanics.CleanupExpiredTrackedMods(unit);
                    ExpansionMechanics.CleanupExpiredTrackedMods(unit);
                }
                continue;
            }
            changed = true;
            EquipmentIndex.Invalidate(unit);
            if (dead)
            {
                ExpansionMechanics.DropHands(unit);
                UpdateSnapshot(unit, true);
                continue;
            }
            try
            {
                // Resolve both rule groups from the same active slots.
                _scores.ReadGear(unit, null, Extra.Worn);
                bool ok = Extra.TryReconcile(unit, _scores, _origins);
                _origins.Clear();
                if (_bootstrapped) Reconcile(unit, _scores);
                if (ok)
                {
                    ExpansionMechanics.RefreshHands(unit);
                    UpdateSnapshot(unit, false);
                    if (_bootstrapped) EquipmentIndex.Publish(unit, Extra.Worn);
                }
                else _snapshots.Remove(unit);
            }
            catch (Exception ex)
            {
                // Keep the unit eligible for the next periodic retry, without a hot retry loop.
                _snapshots.Remove(unit);
                Warn("unit-sync", unit.CharacterName + ": " + ex.Message);
            }
            finally
            {
                _origins.Clear();
            }
        }
        if (!changed) return;
        CodexPanel.GearChanged();
        if (_bootstrapped && _pendingInventorySweep)
        {
            _pendingInventorySweep = false;
            SweepInventoryDynastyWeapons(player);
        }
        PruneStaleUnits(_trackedUnitsSeen);
        Extra.Finish(_trackedUnitsSeen);
        if (_bootstrapped) EquipmentMechanics.SyncPartyWide();
    }

    // Slots 14..21 track all weapon sets for tier updates. Only active hands score.
    private static ItemEntity GetBodySlotItem(UnitBody body, int index)
    {
        if (body == null || index < 0) return null;
        if (index < 14) return EquipmentRoster.GetBodySlotItem(body, index < 2 ? index : index + 1);
        if (index == 27) return EquipmentRoster.GetBodySlotItem(body, 2); // active shield
        if (index >= 22) return EquipmentRoster.GetBodySlotItem(body, index - 7);
        int set = (index - 14) / 2;
        var sets = body.HandsEquipmentSets;
        if (sets == null || set >= sets.Count || sets[set] == null) return null;
        return index % 2 == 0 ? sets[set].PrimaryHand?.MaybeItem : sets[set].SecondaryHand?.MaybeItem;
    }

    private bool HasStateDrift(UnitEntityData unit, bool dead)
    {
        if (!_snapshots.TryGetValue(unit, out var snapshot) || snapshot.IsDead != dead) return true;
        if (dead) return false;
        if (_bootstrapped && unit.IsPlayerFaction && EquipmentIndex.Read(unit) == GearMask.Unknown)
            return true;
        var progression = unit.Descriptor.Progression;
        var body = unit.Body;
        if (snapshot.Level != progression.CharacterLevel || snapshot.Mythic != progression.MythicLevel ||
            snapshot.ActiveHandSetIndex != (body?.CurrentHandEquipmentSetIndex ?? -1) ||
            !string.Equals(snapshot.LastMythicClassName, progression.LastMythicClass?.name, StringComparison.Ordinal))
            return true;
        for (int i = 0; i < snapshot.Slots.Length; i++)
            if (snapshot.Slots[i] != GetBodySlotItem(body, i)) return true;
        return false;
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
            for (int i = 0; i < value.Slots.Length; i++)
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

    private void PruneStaleUnits(HashSet<UnitEntityData> units)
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
            EquipmentIndex.Invalidate(_staleUnits[j]);
            ExpansionMechanics.DropHands(_staleUnits[j]);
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

    private static readonly BlueprintGuid ColdConversion = BlueprintGuid.Parse("7ad83cd9291a56e28d1b8a74fd0070fa");
    private static readonly BlueprintGuid ColdSwitch = BlueprintGuid.Parse("6a1b1e31e0f95e0a8084e0964d362bb2");

    // PrepareFactForDetach keeps a disabled action-bar placeholder for re-equipping.
    // It cannot own conversion or be detached again while its shortcut is retained.
    internal static bool LiveColdToggle(bool active, bool disposed, bool disabled, bool turnedOn, bool shortcut)
        => active && !disposed && !disabled && (turnedOn || !shortcut);

    private static bool LiveColdToggle(ActivatableAbility ability) =>
        LiveColdToggle(ability.IsActive, ability.IsDisposed, ability.TemporarilyDisabled,
            ability.IsTurnedOn, ability.HasActionBarSlot);

    private static ActivatableAbility ColdToggle(UnitEntityData unit)
    {
        foreach (var fact in unit.Facts.List)
            if (fact is ActivatableAbility ability && ability.Blueprint?.AssetGuid == ColdSwitch && LiveColdToggle(ability))
                return ability;
        return null;
    }

    private void Reconcile(UnitEntityData unit, Resonance.Scores scores)
    {
        // AddFacts removes the old toggle before granting the next tier's copy.
        bool restoreCold = ColdToggle(unit)?.IsOn == true;
        SweepLegacyStubFacts(unit);
        Dictionary<BlueprintGuid, BlueprintUnitFact> dictionary = Desired(unit, scores);
        if (!_applied.TryGetValue(unit, out var value))
        {
            value = new Dictionary<BlueprintGuid, EntityFact>();
            _applied[unit] = value;
        }
        foreach (var guid in Resonance.BaseFacts)
        {
            var found = _origins.Direct(unit, guid);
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
            if (key == WitheringDomain.Tier) WitheringDomain.Withdraw(unit);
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
        if (dictionary.ContainsKey(WitheringDomain.Tier) && Resonance.Live(unit, WitheringDomain.Tier)) WitheringDomain.Grant(unit);
        ReconcileCommanderEnduringSync(unit, dictionary, value);
        SacredArms.Sync(unit);
        ChainCasting.Sync(unit);
        ReconcileEnchantments(unit);
        SweepDynastyFeatures(unit);
        SweepOrphanModAbilities(unit, dictionary, value);
        EquipmentMechanics.SyncUnit(unit);
        var cold = ColdToggle(unit);
        if (restoreCold && cold != null && !cold.IsOn) cold.IsOn = true;
        if (cold == null && Fact(ColdConversion) is { } conversion && unit.Descriptor.GetFact(conversion) is { } stale)
            unit.Descriptor.RemoveFact(stale);
    }

    private void ReconcileCommanderEnduringSync(UnitEntityData unit, Dictionary<BlueprintGuid, BlueprintUnitFact> desired, Dictionary<BlueprintGuid, EntityFact> applied)
    {
        SetFeaturesDef setFeaturesDef = _data?.Sets;
        if (setFeaturesDef != null && !(unit == null))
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

    private void SweepDynastyFeatures(UnitEntityData unit)
    {
        var list = unit.Facts.List;
        var primary = unit.Body.PrimaryHand.MaybeItem;
        var secondary = unit.Body.SecondaryHand.MaybeItem;
        _orphanAbilitiesToRemove.Clear();
        foreach (var fact in list)
        {
            var bp = fact?.Blueprint;
            if (bp is not BlueprintFeature || !dynastyFeatures.TryGetValue(bp.AssetGuid, out var def)) continue;
            var item = fact.SourceItem;
            if (item == null || (item != primary && item != secondary) || item.Blueprint.AssetGuid != def.ItemGuid ||
                BestTier(def, unit)?.FeatureGuid != bp.AssetGuid)
                _orphanAbilitiesToRemove.Add(fact);
        }
        foreach (var fact in _orphanAbilitiesToRemove)
            if (!fact.IsDisposed) unit.Descriptor.RemoveFact(fact);
        _orphanAbilitiesToRemove.Clear();
    }

    // GetSlot can replace unrelated "bad" slots. Inspect the saved array without
    // side effects, but use SetSlot for writes so the game balances both counters.
    private static readonly System.Reflection.FieldInfo SavedSlots =
        typeof(UnitUISettings).GetField("m_Slots", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    internal static bool RebindColdShortcut(UnitUISettings ui, ActivatableAbility stale, ActivatableAbility live)
    {
        if (ui == null || stale == null || live == null || ReferenceEquals(stale, live) ||
            SavedSlots?.GetValue(ui) is not MechanicActionBarSlot[] slots) return false;
        bool bound = false;
        foreach (var slot in slots)
            if (slot is MechanicActionBarSlotActivableAbility key && ReferenceEquals(key.ActivatableAbility, live))
                bound = true;

        bool changed = false;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] is not MechanicActionBarSlotActivableAbility key ||
                !ReferenceEquals(key.ActivatableAbility, stale)) continue;
            ui.SetSlot(null, i);
            if (!bound)
            {
                key.ActivatableAbility = live;
                ui.SetSlot(key, i);
                bound = true;
            }
            changed = true;
        }
        return changed;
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
        bool shortcutsChanged = false;
        foreach (var fact in list)
        {
            if (fact is not (Ability or ActivatableAbility) || fact.IsDisposed || fact.Blueprint == null)
                continue;
            var guid = fact.Blueprint.AssetGuid;
            if (!Registrar.RegisteredModGuids.Contains(guid) || _validModAbilitySet.Contains(fact))
                continue;

            if (fact is ActivatableAbility stale && guid == ColdSwitch)
            {
                // Only search for a replacement if a saved shortcut actually lost its grant.
                if (stale.HasActionBarSlot)
                {
                    foreach (var granted in _validModAbilitySet)
                    {
                        if (granted is not ActivatableAbility live || live.Blueprint?.AssetGuid != ColdSwitch ||
                            !LiveColdToggle(live)) continue;
                        shortcutsChanged |= RebindColdShortcut(unit.UISettings, stale, live);
                        break;
                    }
                    // A disabled shortcut without a replacement belongs to the backup set.
                    if (stale.HasActionBarSlot && !LiveColdToggle(stale)) continue;
                }
            }
            else if (!fact.IsActive || IsAbilityTemporarilyDisabled(fact)) continue;

            if (!desired.ContainsKey(guid) || !_seenDesiredDirectGuids.Add(guid))
                _orphanAbilitiesToRemove.Add(fact);
        }
        for (int m = 0; m < _orphanAbilitiesToRemove.Count; m++)
        {
            EntityFact entityFact3 = _orphanAbilitiesToRemove[m];
            if (entityFact3.IsDisposed || (entityFact3 is ActivatableAbility toggle &&
                toggle.Blueprint.AssetGuid == ColdSwitch && toggle.HasActionBarSlot && !LiveColdToggle(toggle))) continue;
            Warn("cleanup", $"removed orphan/duplicate mod ability {entityFact3.Blueprint.name} ({entityFact3.Blueprint.AssetGuid}) from {unit.CharacterName}");
            unit.Descriptor.RemoveFact(entityFact3);
        }
        if (shortcutsChanged) unit.UISettings.SetDirty();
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
        if (itemEntity == null || itemEntity.Blueprint == null || !_visitedItemsBuffer.Add(itemEntity) || !_data.PrimaryItems.TryGetValue(itemEntity.Blueprint.AssetGuid, out var value))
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
        if (item == null || item.Blueprint == null || _data == null || !_data.PrimaryItems.TryGetValue(item.Blueprint.AssetGuid, out var value) || value.IsStatic || value.Tiers.Count == 0)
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
            if (itemEntity != null && itemEntity.Blueprint != null && itemEntity.HoldingSlot == null && _data.PrimaryItems.TryGetValue(itemEntity.Blueprint.AssetGuid, out var value) && !value.IsStatic && value.Tiers.Count != 0)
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
        if (item == null || item.Blueprint == null || _data == null || !_data.PrimaryItems.TryGetValue(item.Blueprint.AssetGuid, out var value) || value.ResonanceEnchantGuids.Count == 0)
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

    private Dictionary<BlueprintGuid, BlueprintUnitFact> Desired(UnitEntityData unit, Resonance.Scores scores)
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
        foreach (var t in Resonance.Tiers)
            if (t.s < 2 && scores.Grants(t)) Add(_desiredBuffer, t.guid, null);
        var points = scores.Points;
        if (unit.IsMainCharacter || points[1] >= 4 || points[3] >= 4 || points[7] >= 4 || points[8] >= 4 || points[9] >= 4)
        {
            int max = 0; foreach (var n in points) max = Math.Max(max, n);
            if (max >= 2) Add(_desiredBuffer, _data.Sets.CommanderEnduringT1, null);
            if (max >= 4) Add(_desiredBuffer, _data.Sets.CommanderEnduringT2, null);
        }
        if (SacredArms.FullAttackBonus(unit)) Add(_desiredBuffer, SacredArms.Feature, null);
        return _desiredBuffer;
    }

    private void EvaluateEquippedItem(UnitEntityData unit, ItemEntity itemEntity, int level, int mythic)
    {
        if (itemEntity == null || itemEntity.Blueprint == null || !_data.PrimaryItems.TryGetValue(itemEntity.Blueprint.AssetGuid, out var value))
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
