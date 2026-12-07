using System;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.Blueprints;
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
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Keeps every party member's granted equipment tiers in sync with the character level.
    /// Event-driven via EventBus (equipment swaps, active weapon set changes, level ups/respecs,
    /// area activation/loads, unit spawns, combat state) with a lightweight zero-allocation fallback
    /// check every 5s so silent mutations also converge; the set of granted facts is diffed against
    /// the desired set, which makes the update idempotent and prevents stacking.
    /// </summary>
    internal sealed class Driver : MonoBehaviour,
        IUnitEquipmentHandler,
        IUnitActiveEquipmentSetHandler,
        ILevelUpCompleteUIHandler,
        IAreaActivationHandler,
        IAreaHandler,
        IPartyCombatHandler,
        IFullScreenUIHandler,
        IUnitSpawnHandler
    {
        private const float BootstrapInterval = 0.5f;
        private const float FallbackInterval = 5.0f;
        private const int ResonantLevel = 13;   // design sheet: character level 13
        private const int ResonantMythic = 6;   // design sheet: same-path mythic rank 6
        private static readonly BlueprintGuid NativeEnduringSpellsGuid = BlueprintGuid.Parse("2f206e6d292bdfb4d981e99dcf08153f");
        private static readonly BlueprintGuid NativeEnduringSpellsGreaterGuid = BlueprintGuid.Parse("13f9269b3b48ae94c896f0371ce5e23c");

        private sealed class UnitSnapshot
        {
            public int Level;
            public int Mythic;
            public string LastMythicClassName;
            public readonly ItemEntity[] Slots = new ItemEntity[14];
            public bool IsDead;
        }

        private readonly List<ItemDef> _equippedDefsBuffer = new List<ItemDef>();
        private readonly HashSet<ItemEntity> _visitedItemsBuffer = new HashSet<ItemEntity>();

        private static Driver _instance;

        private ModData _data;
        private UnityModManagerNet.UnityModManager.ModEntry _entry;
        private float _bootstrapTimer;
        private float _fallbackTimer;
        private bool _bootstrapped;
        private bool _iconsEnsured;
        private bool _dirty = true;
        private bool _pendingCombatSettle;
        private bool _subscribed;

        private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _facts = new Dictionary<BlueprintGuid, BlueprintUnitFact>();
        private readonly Dictionary<BlueprintGuid, BlueprintItemEnchantment> _enchantments = new Dictionary<BlueprintGuid, BlueprintItemEnchantment>();
        private readonly Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>> _applied =
            new Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>();
        private readonly Dictionary<UnitEntityData, UnitSnapshot> _snapshots =
            new Dictionary<UnitEntityData, UnitSnapshot>();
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

        internal void Init(ModData data, UnityModManagerNet.UnityModManager.ModEntry entry)
        {
            _instance = this;
            _data = data;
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
                _instance._dirty = true;
        }

        private void OnDestroy()
        {
            if (_subscribed)
            {
                EventBus.Unsubscribe(this);
                _subscribed = false;
            }
            if (_instance == this)
                _instance = null;
        }

        public void HandleEquipmentSlotUpdated(ItemSlot slot, ItemEntity previousItem)
        {
            if (previousItem != null)
                StripResonanceEnchantments(previousItem);
            var unit = slot?.Owner?.Unit;
            if (unit == null || unit.IsPlayerFaction)
            {
                if (unit != null)
                    EquipmentMechanics.InvalidateUnit(unit);
                else
                    EquipmentMechanics.InvalidateAllCaches();
                _dirty = true;
            }
        }

        public void HandleUnitChangeActiveEquipmentSet(UnitDescriptor unit)
        {
            if (unit?.Unit == null || unit.Unit.IsPlayerFaction)
            {
                if (unit?.Unit != null)
                    EquipmentMechanics.InvalidateUnit(unit.Unit);
                else
                    EquipmentMechanics.InvalidateAllCaches();
                _dirty = true;
            }
        }

        public void HandleLevelUpComplete(UnitEntityData unit, bool isChargen)
        {
            if (unit == null || unit.IsPlayerFaction)
            {
                if (unit != null)
                    EquipmentMechanics.InvalidateUnit(unit);
                else
                    EquipmentMechanics.InvalidateAllCaches();
                _dirty = true;
            }
        }

        public void OnAreaActivated()
        {
            EquipmentMechanics.InvalidateAllCaches();
            _dirty = true;
            var player = Game.Instance?.Player;
            if (player != null && !player.IsInCombat)
                _pendingCombatSettle = true;
        }

        public void OnAreaBeginUnloading()
        {
            _applied.Clear();
            _snapshots.Clear();
            _legacySwept.Clear();
            EquipmentMechanics.OnAreaUnload();
            _dirty = true;
        }

        public void OnAreaDidLoad()
        {
            _dirty = true;
        }

        public void HandlePartyCombatStateChanged(bool inCombat)
        {
            if (!inCombat)
                _pendingCombatSettle = true;
            _dirty = true;
        }

        public void HandleFullScreenUiChanged(bool state, FullScreenUIType fullScreenUIType)
        {
            if (!state)
                _dirty = true;
        }

        public void HandleUnitSpawned(UnitEntityData unit)
        {
            if (unit != null && unit.IsPlayerFaction)
                _dirty = true;
        }

        private void Update()
        {
            HeroesWeaponVisuals.Bootstrap.Update();

            if (!Main.Enabled)
                return;

            // Blueprints / localisation / vendor rows are bootstrapped here. Bootstrap is idempotent
            // and exception-isolated; a failure logs once and the tick retries until done.
            if (!_bootstrapped)
            {
                _bootstrapTimer += Time.unscaledDeltaTime;
                if (_bootstrapTimer < BootstrapInterval)
                    return;
                _bootstrapTimer = 0f;

                try
                {
                    if (!Registrar.Bootstrap(_data, _entry))
                        return;
                    _bootstrapped = Registrar.IsBootstrapped;
                    _dirty = true;
                }
                catch (Exception e)
                {
                    Warn("bootstrap", e.Message);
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
                catch (Exception e)
                {
                    Warn("icons", e.Message);
                }
            }

            if (_pendingCombatSettle)
            {
                _pendingCombatSettle = false;
                var currentPlayer = Game.Instance?.Player;
                if (currentPlayer != null && !currentPlayer.IsInCombat)
                    SoulreaverRefund.SettleAfterCombat();
            }

            if (!_dirty)
            {
                _fallbackTimer += Time.unscaledDeltaTime;
                if (_fallbackTimer < FallbackInterval)
                    return;
                _fallbackTimer = 0f;

                Registrar.EnsureLocalizationUpToDate(_data);
                if (!HasStateDrift())
                    return;
            }

            _dirty = false;
            _fallbackTimer = 0f;
            Registrar.EnsureLocalizationUpToDate(_data);

            var player = Game.Instance?.Player;
            if (player == null)
                return;
            if (!player.IsInCombat)
                SoulreaverRefund.SettleAfterCombat();
            var units = GetPartyUnits(player);
            if (units == null)
                return;

            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.Descriptor == null)
                    continue;
                if (unit.Descriptor.State.IsDead)
                {
                    UpdateSnapshot(unit, isDead: true);
                    continue;
                }
                try
                {
                    Reconcile(unit);
                    UpdateSnapshot(unit, isDead: false);
                }
                catch (Exception e)
                {
                    Warn("unit-sync", unit.CharacterName + ": " + e.Message);
                }
            }

            PruneStaleUnits(units);
            EquipmentMechanics.SyncPartyWide();
        }

        private static List<UnitEntityData> GetPartyUnits(Player player)
        {
            try
            {
                return player.PartyAndPets;
            }
            catch (Exception)
            {
                return player.Party;
            }
        }

        private static ItemEntity GetBodySlotItem(UnitBody body, int index)
        {
            if (body == null) return null;
            switch (index)
            {
                case 0: return body.PrimaryHand?.MaybeItem;
                case 1: return body.SecondaryHand?.MaybeItem;
                case 2: return body.Armor?.MaybeItem;
                case 3: return body.Shirt?.MaybeItem;
                case 4: return body.Belt?.MaybeItem;
                case 5: return body.Head?.MaybeItem;
                case 6: return body.Glasses?.MaybeItem;
                case 7: return body.Feet?.MaybeItem;
                case 8: return body.Gloves?.MaybeItem;
                case 9: return body.Neck?.MaybeItem;
                case 10: return body.Ring1?.MaybeItem;
                case 11: return body.Ring2?.MaybeItem;
                case 12: return body.Wrist?.MaybeItem;
                case 13: return body.Shoulders?.MaybeItem;
                default: return null;
            }
        }

        private bool HasStateDrift()
        {
            var player = Game.Instance?.Player;
            if (player == null)
                return false;
            var units = GetPartyUnits(player);
            if (units == null)
                return false;

            var aliveOrTracked = 0;
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.Descriptor == null)
                    continue;
                aliveOrTracked++;
                if (!_snapshots.TryGetValue(unit, out var snap))
                    return true;
                var isDead = unit.Descriptor.State.IsDead;
                if (snap.IsDead != isDead)
                    return true;
                if (isDead)
                    continue;
                var prog = unit.Descriptor.Progression;
                var body = unit.Body;
                if (snap.Level != prog.CharacterLevel ||
                    snap.Mythic != prog.MythicLevel ||
                    !string.Equals(snap.LastMythicClassName, prog.LastMythicClass?.name, StringComparison.Ordinal))
                {
                    return true;
                }
                for (int s = 0; s < 14; s++)
                {
                    if (!ReferenceEquals(snap.Slots[s], GetBodySlotItem(body, s)))
                        return true;
                }
            }
            return _snapshots.Count != aliveOrTracked || _applied.Count > aliveOrTracked;
        }

        private void UpdateSnapshot(UnitEntityData unit, bool isDead)
        {
            if (!_snapshots.TryGetValue(unit, out var snap))
            {
                snap = new UnitSnapshot();
                _snapshots[unit] = snap;
            }
            snap.IsDead = isDead;
            if (isDead)
            {
                for (int s = 0; s < 14; s++)
                    snap.Slots[s] = null;
                return;
            }
            var prog = unit.Descriptor.Progression;
            var body = unit.Body;
            snap.Level = prog.CharacterLevel;
            snap.Mythic = prog.MythicLevel;
            snap.LastMythicClassName = prog.LastMythicClass?.name;
            for (int s = 0; s < 14; s++)
                snap.Slots[s] = GetBodySlotItem(body, s);
        }

        private void PruneStaleUnits(List<UnitEntityData> units)
        {
            _staleUnits.Clear();
            foreach (var u in _applied.Keys)
            {
                if (u == null || !units.Contains(u))
                    _staleUnits.Add(u);
            }
            for (var i = 0; i < _staleUnits.Count; i++)
                _applied.Remove(_staleUnits[i]);

            _staleUnits.Clear();
            foreach (var u in _snapshots.Keys)
            {
                if (u == null || !units.Contains(u))
                    _staleUnits.Add(u);
            }
            for (var i = 0; i < _staleUnits.Count; i++)
            {
                _snapshots.Remove(_staleUnits[i]);
                _legacySwept.Remove(_staleUnits[i]);
            }
        }

        private void SweepLegacyStubFacts(UnitEntityData unit)
        {
            if (_data == null || _data.LegacyStubGuidSet.Count == 0 || !_legacySwept.Add(unit))
                return;
            var facts = unit.Facts?.List;
            if (facts == null || facts.Count == 0)
                return;
            _legacyFactsToRemove.Clear();
            for (var i = 0; i < facts.Count; i++)
            {
                var f = facts[i];
                if (f?.Blueprint != null && _data.LegacyStubGuidSet.Contains(f.Blueprint.AssetGuid))
                    _legacyFactsToRemove.Add(f);
            }
            for (var i = 0; i < _legacyFactsToRemove.Count; i++)
                unit.Descriptor.RemoveFact(_legacyFactsToRemove[i]);
            _legacyFactsToRemove.Clear();
        }

        private void Reconcile(UnitEntityData unit)
        {
            SweepLegacyStubFacts(unit);
            var desired = Desired(unit);
            if (!_applied.TryGetValue(unit, out var applied))
            {
                applied = new Dictionary<BlueprintGuid, EntityFact>();
                _applied[unit] = applied;
            }

            _removeFactKeys.Clear();
            foreach (var guid in applied.Keys)
            {
                if (!desired.ContainsKey(guid))
                    _removeFactKeys.Add(guid);
            }
            for (var i = 0; i < _removeFactKeys.Count; i++)
            {
                var guid = _removeFactKeys[i];
                var fact = applied[guid];
                applied.Remove(guid);
                if (fact != null)
                    unit.Descriptor.RemoveFact(fact);
            }

            for (var i = 0; i < _data.PathResourceFeatureGuids.Count; i++)
            {
                var bucketGuid = _data.PathResourceFeatureGuids[i];
                if (desired.ContainsKey(bucketGuid))
                    continue;
                var oldBlueprint = Fact(bucketGuid);
                if (oldBlueprint != null && unit.Descriptor.GetFact(oldBlueprint) is EntityFact oldFact)
                    unit.Descriptor.RemoveFact(oldFact);
            }

            foreach (var pair in desired)
            {
                if (applied.ContainsKey(pair.Key))
                    continue;
                if (unit.HasFact(pair.Value))
                {
                    applied[pair.Key] = null;   // already present (e.g. granted elsewhere); don't stack a second copy
                    continue;
                }
                var fact = unit.Descriptor.AddFact(pair.Value);
                applied[pair.Key] = fact;
                if (fact == null)
                    Warn("grant", "AddFact returned null for " + pair.Value.name);
            }

            ReconcileCommanderEnduringSync(unit, desired, applied);
            ReconcileEnchantments(unit);
            SweepOrphanModAbilities(unit, desired, applied);
            EquipmentMechanics.SyncUnit(unit);
        }

        private void ReconcileCommanderEnduringSync(
            UnitEntityData unit,
            Dictionary<BlueprintGuid, BlueprintUnitFact> desired,
            Dictionary<BlueprintGuid, EntityFact> applied)
        {
            var sets = _data?.Sets;
            if (sets == null || unit == null || !unit.IsMainCharacter)
                return;

            EnsureNativeFactBacked(unit, desired, applied, sets.CommanderEnduringT1, NativeEnduringSpellsGuid);
            EnsureNativeFactBacked(unit, desired, applied, sets.CommanderEnduringT2, NativeEnduringSpellsGreaterGuid);
        }

        private void EnsureNativeFactBacked(
            UnitEntityData unit,
            Dictionary<BlueprintGuid, BlueprintUnitFact> desired,
            Dictionary<BlueprintGuid, EntityFact> applied,
            BlueprintGuid carrierGuid,
            BlueprintGuid nativeGuid)
        {
            if (carrierGuid == BlueprintGuid.Empty || !desired.TryGetValue(carrierGuid, out var carrierBp))
                return;
            var nativeBp = Fact(nativeGuid);
            if (nativeBp == null || unit.HasFact(nativeBp))
                return;
            if (applied.TryGetValue(carrierGuid, out var existing) && existing != null)
                unit.Descriptor.RemoveFact(existing);
            applied[carrierGuid] = unit.Descriptor.AddFact(carrierBp);
        }

        /// <summary>
        /// Clears active mod abilities/activatables orphaned on old saves (no owning AddFacts parent
        /// and not directly held in Driver's desired map) while preserving TemporarilyDisabled slots
        /// that the game keeps for action-bar placeholders.
        /// </summary>
        private void SweepOrphanModAbilities(
            UnitEntityData unit,
            Dictionary<BlueprintGuid, BlueprintUnitFact> desired,
            Dictionary<BlueprintGuid, EntityFact> applied)
        {
            if (Registrar.RegisteredModGuids.Count == 0)
                return;
            var facts = unit.Facts?.List;
            if (facts == null || facts.Count == 0)
                return;

            _validModAbilitySet.Clear();
            _seenDesiredDirectGuids.Clear();
            _orphanAbilitiesToRemove.Clear();

            for (var i = 0; i < facts.Count; i++)
            {
                var f = facts[i];
                if (f == null || !f.IsActive)
                    continue;
                var comps = f.Components;
                if (comps == null || comps.Count == 0)
                    continue;
                for (var j = 0; j < comps.Count; j++)
                {
                    var comp = comps[j];
                    if (comp != null && comp.TryGetData<AddFactsData>(out var afData) && afData?.AppliedFacts != null)
                    {
                        var granted = afData.AppliedFacts;
                        for (var k = 0; k < granted.Count; k++)
                        {
                            var gf = granted[k];
                            if (gf != null)
                                _validModAbilitySet.Add(gf);
                        }
                    }
                }
            }

            foreach (var pair in applied)
            {
                if (pair.Value != null)
                {
                    _validModAbilitySet.Add(pair.Value);
                    _seenDesiredDirectGuids.Add(pair.Key);
                }
            }

            for (var i = 0; i < facts.Count; i++)
            {
                var f = facts[i];
                if (f == null || !f.IsActive || f.Blueprint == null)
                    continue;
                var isModActive = f is Ability || f is ActivatableAbility;
                if (!isModActive)
                    continue;
                if (IsAbilityTemporarilyDisabled(f))
                    continue;
                var bpGuid = f.Blueprint.AssetGuid;
                if (!Registrar.RegisteredModGuids.Contains(bpGuid))
                    continue;
                if (_validModAbilitySet.Contains(f))
                    continue;

                // Direct Driver-managed entries (e.g. Disjunction when already present on load -> applied[guid] == null)
                // keep at most one copy when still desired; any duplicate or no-longer-desired copy is swept.
                if (desired.ContainsKey(bpGuid) && _seenDesiredDirectGuids.Add(bpGuid))
                    continue;

                _orphanAbilitiesToRemove.Add(f);
            }

            for (var i = 0; i < _orphanAbilitiesToRemove.Count; i++)
            {
                var orphan = _orphanAbilitiesToRemove[i];
                Warn("cleanup", $"removed orphan/duplicate mod ability {orphan.Blueprint.name} ({orphan.Blueprint.AssetGuid}) from {unit.CharacterName}");
                unit.Descriptor.RemoveFact(orphan);
            }

            _validModAbilitySet.Clear();
            _seenDesiredDirectGuids.Clear();
            _orphanAbilitiesToRemove.Clear();
        }

        private static bool IsAbilityTemporarilyDisabled(EntityFact fact)
        {
            if (fact is Ability ab)
                return ab.Data != null && ab.Data.TemporarilyDisabled;
            if (fact is ActivatableAbility act)
                return act.TemporarilyDisabled;
            return false;
        }

        /// <summary>
        /// The tier feature is granted by the tier enchantment itself (AddUnitFeatureEquipment —
        /// the native CloakOfMorta/SinmageStaff chain), so the driver's job here is to make sure
        /// the equipped item carries the CURRENT tier's enchantment: strip any of our tier
        /// enchantments that are not the desired one, add the desired one when absent. The tier-I
        /// enchantment is intrinsic on the item blueprint (the item spawns with it); runtime-added
        /// enchantments persist on the item through unequip and save/load, so the scan-based diff
        /// (not a per-unit memory) is what keeps stacking impossible.
        /// </summary>
        private void ReconcileEnchantments(UnitEntityData unit)
        {
            var body = unit.Body;
            if (body == null)
                return;
            _visitedItemsBuffer.Clear();
            ReconcileSlotEnchantment(unit, body.PrimaryHand);
            ReconcileSlotEnchantment(unit, body.SecondaryHand);
            ReconcileSlotEnchantment(unit, body.Armor);
            ReconcileSlotEnchantment(unit, body.Shirt);
            ReconcileSlotEnchantment(unit, body.Belt);
            ReconcileSlotEnchantment(unit, body.Head);
            ReconcileSlotEnchantment(unit, body.Glasses);
            ReconcileSlotEnchantment(unit, body.Feet);
            ReconcileSlotEnchantment(unit, body.Gloves);
            ReconcileSlotEnchantment(unit, body.Neck);
            ReconcileSlotEnchantment(unit, body.Ring1);
            ReconcileSlotEnchantment(unit, body.Ring2);
            ReconcileSlotEnchantment(unit, body.Wrist);
            ReconcileSlotEnchantment(unit, body.Shoulders);
            var sets = body.HandsEquipmentSets;
            if (sets != null)
            {
                for (var i = 0; i < sets.Count; i++)
                {
                    var hs = sets[i];
                    if (hs == null)
                        continue;
                    var p = hs.PrimaryHand?.MaybeItem;
                    if (p != null && !_visitedItemsBuffer.Contains(p))
                        StripResonanceEnchantments(p);
                    var s = hs.SecondaryHand?.MaybeItem;
                    if (s != null && !_visitedItemsBuffer.Contains(s))
                        StripResonanceEnchantments(s);
                }
            }
        }

        private void ReconcileSlotEnchantment(UnitEntityData unit, ItemSlot slot)
        {
            var item = slot?.MaybeItem;
            if (item == null || item.Blueprint == null)
                return;
            if (!_visitedItemsBuffer.Add(item))
                return;
            if (!_data.ItemsByGuid.TryGetValue(item.Blueprint.AssetGuid, out var def))
                return;
            var bestTier = BestTier(def, unit);
            var desired = def.IsStatic
                ? (def.Static != null ? def.Static.EnchantGuid : BlueprintGuid.Empty)
                : (bestTier != null ? bestTier.EnchantGuid : BlueprintGuid.Empty);
            if (desired == BlueprintGuid.Empty)
                return;
            try
            {
                ItemEnchantment keep = null;
                _staleEnchantments.Clear();
                foreach (var ench in item.Enchantments)
                {
                    var bp = ench.Blueprint;
                    if (bp == null)
                        continue;
                    var guid = bp.AssetGuid;
                    if (!def.TierEnchantGuids.Contains(guid))
                        continue;
                    if (keep == null && guid == desired)
                        keep = ench;
                    else
                        _staleEnchantments.Add(ench);
                }
                for (var i = 0; i < _staleEnchantments.Count; i++)
                    item.RemoveEnchantment(_staleEnchantments[i]);
                if (keep == null)
                {
                    if (!_enchantments.TryGetValue(desired, out var blueprint) || blueprint == null)
                    {
                        blueprint = ResourcesLibrary.TryGetBlueprint<BlueprintItemEnchantment>(desired);
                        if (blueprint != null)
                            _enchantments[desired] = blueprint;
                    }
                    if (blueprint != null)
                        item.AddEnchantment(blueprint, null);
                    else
                        Warn("ench", "tier enchantment not found: " + desired);
                }
                if (def.ManagedNativeEnchantGuids.Count > 0 && bestTier != null)
                    ReconcileNativeEnchantments(item, def, bestTier);
                if (def.ResonanceEnchantGuids.Count > 0)
                    ReconcileResonanceEnchantments(unit, item, def);
            }
            catch (Exception e)
            {
                Warn("ench", item.Blueprint.name + ": " + e.Message);
            }
        }

        private void ReconcileNativeEnchantments(ItemEntity item, ItemDef def, TierDef bestTier)
        {
            _desiredNativeEnchants.Clear();
            _keptNativeEnchants.Clear();
            var list = bestTier.NativeEnchantGuids;
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i] != BlueprintGuid.Empty)
                    _desiredNativeEnchants.Add(list[i]);
            }

            _staleEnchantments.Clear();
            foreach (var ench in item.Enchantments)
            {
                var bp = ench?.Blueprint;
                if (bp == null)
                    continue;
                var guid = bp.AssetGuid;
                // Strictly whitelist-managed: never touch third-party mod enchantments on the item.
                if (!def.ManagedNativeEnchantGuids.Contains(guid))
                    continue;
                if (_desiredNativeEnchants.Contains(guid) && _keptNativeEnchants.Add(guid))
                    continue;
                _staleEnchantments.Add(ench);
            }
            for (var i = 0; i < _staleEnchantments.Count; i++)
                item.RemoveEnchantment(_staleEnchantments[i]);

            for (var i = 0; i < list.Count; i++)
            {
                var guid = list[i];
                if (guid == BlueprintGuid.Empty || _keptNativeEnchants.Contains(guid))
                    continue;
                if (!_enchantments.TryGetValue(guid, out var blueprint) || blueprint == null)
                {
                    blueprint = ResourcesLibrary.TryGetBlueprint<BlueprintItemEnchantment>(guid);
                    if (blueprint != null)
                        _enchantments[guid] = blueprint;
                }
                if (blueprint != null)
                {
                    item.AddEnchantment(blueprint, null);
                    _keptNativeEnchants.Add(guid);
                }
                else
                {
                    Warn("native-ench", "native enchantment not found: " + guid);
                }
            }
        }

        private void StripResonanceEnchantments(ItemEntity item)
        {
            if (item == null || item.Blueprint == null || _data == null)
                return;
            if (!_data.ItemsByGuid.TryGetValue(item.Blueprint.AssetGuid, out var def))
                return;
            if (def.ResonanceEnchantGuids.Count == 0)
                return;
            try
            {
                _staleEnchantments.Clear();
                foreach (var ench in item.Enchantments)
                {
                    var bp = ench?.Blueprint;
                    if (bp != null && def.ResonanceEnchantGuids.Contains(bp.AssetGuid))
                        _staleEnchantments.Add(ench);
                }
                for (var i = 0; i < _staleEnchantments.Count; i++)
                    item.RemoveEnchantment(_staleEnchantments[i]);
            }
            catch (Exception e)
            {
                Warn("reso-ench-strip", item.Blueprint.name + ": " + e.Message);
            }
        }

        private void ReconcileResonanceEnchantments(UnitEntityData unit, ItemEntity item, ItemDef def)
        {
            _desiredResoEnchants.Clear();
            _keptResoEnchants.Clear();
            CollectDesiredResonanceEnchants(unit, def, _desiredResoEnchants);

            _staleEnchantments.Clear();
            foreach (var ench in item.Enchantments)
            {
                var bp = ench?.Blueprint;
                if (bp == null)
                    continue;
                var guid = bp.AssetGuid;
                if (!def.ResonanceEnchantGuids.Contains(guid))
                    continue;
                if (_desiredResoEnchants.Contains(guid) && _keptResoEnchants.Add(guid))
                    continue;
                _staleEnchantments.Add(ench);
            }
            for (var i = 0; i < _staleEnchantments.Count; i++)
                item.RemoveEnchantment(_staleEnchantments[i]);

            foreach (var guid in _desiredResoEnchants)
            {
                if (_keptResoEnchants.Contains(guid))
                    continue;
                if (!_enchantments.TryGetValue(guid, out var blueprint) || blueprint == null)
                {
                    blueprint = ResourcesLibrary.TryGetBlueprint<BlueprintItemEnchantment>(guid);
                    if (blueprint != null)
                        _enchantments[guid] = blueprint;
                }
                if (blueprint != null)
                    item.AddEnchantment(blueprint, null);
                else
                    Warn("reso-ench", "resonance enchantment not found: " + guid);
            }
        }

        private void CollectDesiredResonanceEnchants(UnitEntityData unit, ItemDef def, HashSet<BlueprintGuid> output)
        {
            if (unit?.Descriptor?.Progression == null || def == null || def.IsStatic)
                return;
            var level = unit.Descriptor.Progression.CharacterLevel;
            var mythic = unit.Descriptor.Progression.MythicLevel;
            if (level < ResonantLevel || mythic < ResonantMythic)
                return;

            var list = def.Resonances;
            if (list == null || list.Count == 0)
                return;
            for (var i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r == null || r.Kind == "skipped")
                    continue;
                if (r.Kind != "path_resource" && !PathMatches(unit, r.Path))
                    continue;
                switch (r.Kind)
                {
                    case "active":
                        BucketDef bestActive = null;
                        for (var j = 0; j < r.Buckets.Count; j++)
                        {
                            var b = r.Buckets[j];
                            if (mythic >= b.Rank && (bestActive == null || b.Rank > bestActive.Rank))
                                bestActive = b;
                        }
                        if (bestActive != null && bestActive.EnchantGuid != BlueprintGuid.Empty)
                            output.Add(bestActive.EnchantGuid);
                        break;
                    case "passive":
                    case "rage_plus":
                        if (r.EnchantGuid != BlueprintGuid.Empty)
                            output.Add(r.EnchantGuid);
                        break;
                    case "path_resource":
                        var currentPath = unit.Descriptor.Progression.LastMythicClass?.name;
                        BucketDef bestPath = null;
                        for (var j = 0; j < r.Buckets.Count; j++)
                        {
                            var b = r.Buckets[j];
                            if (mythic >= b.Rank && b.Path != null &&
                                MythicClassMarkers.TryGetValue(b.Path, out var marker) &&
                                string.Equals(currentPath, marker, StringComparison.OrdinalIgnoreCase) &&
                                (bestPath == null || b.Rank > bestPath.Rank))
                            {
                                bestPath = b;
                            }
                        }
                        if (bestPath != null && bestPath.EnchantGuid != BlueprintGuid.Empty)
                            output.Add(bestPath.EnchantGuid);
                        break;
                }
            }
        }

        private static TierDef BestTier(ItemDef def, UnitEntityData unit)
        {
            if (def == null || def.IsStatic || unit?.Descriptor?.Progression == null)
                return null;
            var level = unit.Descriptor.Progression.CharacterLevel;
            TierDef best = null;
            for (var i = 0; i < def.Tiers.Count; i++)
            {
                var t = def.Tiers[i];
                if (level >= t.Level && (best == null || t.Stage > best.Stage))
                    best = t;
            }
            return best;
        }

        private Dictionary<BlueprintGuid, BlueprintUnitFact> Desired(UnitEntityData unit)
        {
            _desiredBuffer.Clear();
            _equippedDefsBuffer.Clear();
            _visitedItemsBuffer.Clear();
            var body = unit.Body;
            if (body == null)
                return _desiredBuffer;

            var level = unit.Descriptor.Progression.CharacterLevel;
            var mythic = unit.Descriptor.Progression.MythicLevel;

            for (int s = 0; s < 14; s++)
            {
                var itemEntity = GetBodySlotItem(body, s);
                if (itemEntity == null || !_visitedItemsBuffer.Add(itemEntity))
                    continue;
                EvaluateEquippedItem(unit, itemEntity, level, mythic);
            }

            EvaluateSets(body);
            EvaluateCommanderEnduring(unit);
            return _desiredBuffer;
        }

        private void EvaluateCommanderEnduring(UnitEntityData unit)
        {
            var sets = _data?.Sets;
            if (sets == null || unit == null || !unit.IsMainCharacter)
                return;

            bool hasTier2 =
                (sets.Lich2 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Lich2))
                || (sets.UndeadKing2 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.UndeadKing2))
                || (sets.Cursed2 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Cursed2));

            bool hasTier3Plus =
                (sets.Lich4 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Lich4))
                || (sets.Lich6 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Lich6))
                || (sets.UndeadKing3 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.UndeadKing3))
                || (sets.UndeadKing4 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.UndeadKing4))
                || (sets.Cursed3 != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Cursed3))
                || (sets.Cursed4Staff != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Cursed4Staff))
                || (sets.Cursed4Sword != BlueprintGuid.Empty && _desiredBuffer.ContainsKey(sets.Cursed4Sword));

            if (hasTier2 || hasTier3Plus)
                Add(_desiredBuffer, sets.CommanderEnduringT1, null);
            if (hasTier3Plus)
                Add(_desiredBuffer, sets.CommanderEnduringT2, null);
        }

        private void EvaluateSets(UnitBody body)
        {
            var sets = _data?.Sets;
            if (sets == null || _equippedDefsBuffer.Count == 0)
                return;

            int lichBase = 0;
            int ukBase = 0;
            int cursedBase = 0;
            bool hasNecroWeapon = false;
            bool hasSkullWildcard = false;
            bool hasCloakDarknessWildcard = false;
            _seenSlugsBuffer.Clear();

            for (int i = 0; i < _equippedDefsBuffer.Count; i++)
            {
                var def = _equippedDefsBuffer[i];
                if (def == null || string.IsNullOrEmpty(def.Slug) || !_seenSlugsBuffer.Add(def.Slug))
                    continue;
                if (def.HasTag("LichSet")) lichBase++;
                if (def.HasTag("UndeadKingSet")) ukBase++;
                if (def.HasTag("CursedArmorSet")) cursedBase++;
                if (def.HasTag("NecroWeaponToken")) hasNecroWeapon = true;
                if (def.HasTag("UniversalNecroWildcard"))
                {
                    if (def.HasTag("UndeadKingSet"))
                        hasSkullWildcard = true;
                    else
                        hasCloakDarknessWildcard = true;
                }
            }

            int weaponSub = hasNecroWeapon ? 1 : 0;
            int wildOtherSub = (hasSkullWildcard || hasCloakDarknessWildcard) ? 1 : 0;
            int wildUkSub = hasCloakDarknessWildcard ? 1 : 0;

            int lichCount = lichBase >= 1 ? lichBase + weaponSub + wildOtherSub : 0;
            if (lichCount >= 2) Add(_desiredBuffer, sets.Lich2, null);
            if (lichCount >= 4) Add(_desiredBuffer, sets.Lich4, null);
            if (lichCount >= 6) Add(_desiredBuffer, sets.Lich6, null);

            int ukCount = ukBase >= 1 ? ukBase + weaponSub + wildUkSub : 0;
            if (ukCount >= 2) Add(_desiredBuffer, sets.UndeadKing2, null);
            if (ukCount >= 3) Add(_desiredBuffer, sets.UndeadKing3, null);
            if (ukCount >= 4) Add(_desiredBuffer, sets.UndeadKing4, null);

            int cursedCount = cursedBase >= 1 ? cursedBase + weaponSub + wildOtherSub : 0;
            if (cursedCount >= 2) Add(_desiredBuffer, sets.Cursed2, null);
            if (cursedCount >= 3) Add(_desiredBuffer, sets.Cursed3, null);

            // 诅咒 4 件分化：穿齐 3 件重装防具 (N11+N12+N13) 且持有死灵兵器池武器（主手优先，禁止双吃）
            if (cursedBase >= 3 && hasNecroWeapon)
            {
                string branch = DetectNecroWeaponBranch(body.PrimaryHand?.MaybeItem)
                             ?? DetectNecroWeaponBranch(body.SecondaryHand?.MaybeItem);
                if (string.Equals(branch, "staff", StringComparison.Ordinal))
                    Add(_desiredBuffer, sets.Cursed4Staff, null);
                else if (string.Equals(branch, "sword", StringComparison.Ordinal))
                    Add(_desiredBuffer, sets.Cursed4Sword, null);
            }
        }

        private string DetectNecroWeaponBranch(ItemEntity itemEntity)
        {
            if (itemEntity?.Blueprint == null)
                return null;
            if (!_data.ItemsByGuid.TryGetValue(itemEntity.Blueprint.AssetGuid, out var def))
                return null;
            if (!def.HasTag("NecroWeaponToken"))
                return null;
            return def.WeaponBranch;
        }

        private void EvaluateEquippedItem(UnitEntityData unit, ItemEntity itemEntity, int level, int mythic)
        {
            if (itemEntity == null || itemEntity.Blueprint == null)
                return;
            if (!_data.ItemsByGuid.TryGetValue(itemEntity.Blueprint.AssetGuid, out var item))
                return;

            // 先收集套装标记与兵器分支（静止装备 14 件及 #34 斗篷均必须参与套装计数）
            _equippedDefsBuffer.Add(item);

            // resident tier effects AND actives ride the item's tier enchantment → equipment
            // feature chain (AddUnitFeatureEquipment + AddFacts — the native CloakOfMorta /
            // SinmageStaff / Ring-of-Aroden shape); the driver only reconciles that enchantment.
            // The one exception: the cross-mod disjunction clone (granted here so a missing TTT
            // degrades with a log line instead of silently).
            if (item.IsStatic)
                return;

            TierDef tier = null;
            for (var i = 0; i < item.Tiers.Count; i++)
            {
                var t = item.Tiers[i];
                if (level >= t.Level && (tier == null || t.Stage > tier.Stage))
                    tier = t;
            }
            if (tier == null)
                return;
            if (item.Disjunction != null && tier.Stage == item.Disjunction.Stage)
                Add(_desiredBuffer, item.Disjunction.FactGuid, item.Disjunction.Guid);

            if (item.Resonances != null && item.Resonances.Count > 0)
            {
                for (var i = 0; i < item.Resonances.Count; i++)
                    EvaluateResonance(unit, level, mythic, item.Resonances[i]);
            }
            else if (item.Resonance != null)
            {
                EvaluateResonance(unit, level, mythic, item.Resonance);
            }
        }

        private void EvaluateResonance(UnitEntityData unit, int level, int mythic, ResonanceDef resonance)
        {
            if (resonance == null || resonance.Kind == "skipped")
                return;
            if (level < ResonantLevel || mythic < ResonantMythic)
                return;
            if (resonance.Kind != "path_resource" && !PathMatches(unit, resonance.Path))
                return;

            switch (resonance.Kind)
            {
                case "active":
                    BucketDef bestActive = null;
                    for (var i = 0; i < resonance.Buckets.Count; i++)
                    {
                        var b = resonance.Buckets[i];
                        if (mythic >= b.Rank && (bestActive == null || b.Rank > bestActive.Rank))
                            bestActive = b;
                    }
                    if (bestActive != null)
                        Add(_desiredBuffer, bestActive.FeatureGuid, bestActive.Feature);
                    break;
                case "passive":
                    Add(_desiredBuffer, resonance.NativeBlueprintGuid, resonance.NativeGuid);
                    break;
                case "rage_plus":
                    // native IncreaseResourceAmount inside our feature: demon rage cap +N
                    Add(_desiredBuffer, resonance.FeatureGuid, resonance.Feature);
                    break;
                case "path_resource":
                    // per-path buckets (oblivion staff): grant the one matching the
                    // wearer's current mythic path; each raises one native resource cap
                    var currentPath = unit.Descriptor.Progression.LastMythicClass?.name;
                    BucketDef bestPath = null;
                    for (var i = 0; i < resonance.Buckets.Count; i++)
                    {
                        var b = resonance.Buckets[i];
                        if (mythic >= b.Rank && b.Path != null &&
                            MythicClassMarkers.TryGetValue(b.Path, out var marker) &&
                            string.Equals(currentPath, marker, StringComparison.OrdinalIgnoreCase) &&
                            (bestPath == null || b.Rank > bestPath.Rank))
                        {
                            bestPath = b;
                        }
                    }
                    if (bestPath != null)
                        Add(_desiredBuffer, bestPath.FeatureGuid, bestPath.Feature);
                    break;
            }
        }

        private void Add(Dictionary<BlueprintGuid, BlueprintUnitFact> result, BlueprintGuid guid, string rawGuid)
        {
            if (guid == BlueprintGuid.Empty || result.ContainsKey(guid))
                return;
            var fact = Fact(guid);
            if (fact == null)
            {
                Warn("missing-fact", rawGuid ?? guid.ToString());
                return;
            }
            result[guid] = fact;
        }

        private BlueprintUnitFact Fact(BlueprintGuid guid)
        {
            if (_facts.TryGetValue(guid, out var cached))
                return cached;
            BlueprintUnitFact fact = null;
            try
            {
                fact = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(guid);
            }
            catch (Exception)
            {
                fact = null;
            }
            if (fact == null)
                return null;    // not cached: a blueprint may appear later (e.g. the TTT disjunction clone)
            _facts[guid] = fact;
            return fact;
        }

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
            { "Swarm", "SwarmThatWalksClass" },
        };

        private static bool PathMatches(UnitEntityData unit, string path)
        {
            if (string.IsNullOrEmpty(path) || path == "*")
                return false;
            if (!MythicClassMarkers.TryGetValue(path, out var marker))
                return false;
            var classes = unit.Descriptor.Progression.Classes;
            if (classes == null)
                return false;
            foreach (var cd in classes)
            {
                var bp = cd?.CharacterClass;
                if (bp == null)
                    continue;
                if (string.Equals(bp.name, marker, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void Warn(string tag, string message)
        {
            if (!_reported.Add(tag + "|" + message))
                return;
            _entry?.Logger?.Log("[warn:" + tag + "] " + message);
        }
    }
}
