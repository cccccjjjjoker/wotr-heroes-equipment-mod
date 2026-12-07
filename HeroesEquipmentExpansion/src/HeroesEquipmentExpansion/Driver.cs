using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Facts;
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

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// Event-driven equipment and generic table-driven set engine for HeroesEquipmentExpansion 0.2.0.
    /// Scans all 20 body slots (including SecondaryHand.MaybeShield, Glasses, and 5 QuickSlots),
    /// evaluates the 5 new sets with cross-mod Phase-1 weapon/item resonance, supports cross-mod
    /// UniversalNecroWildcard substitution (N1/N2/E2) for Phase-1 necromancy sets without exceeding
    /// the original per-unit +1 wildcard cap, and sweeps orphan expansion abilities.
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
        private const int TotalSlotCount = 20;

        private sealed class UnitSnapshot
        {
            public int Level;
            public int Mythic;
            public bool IsDead;
            public readonly ItemEntity[] Slots = new ItemEntity[TotalSlotCount];
        }

        private static Driver _instance;
        private static bool _phase1Checked;
        private static Action _phase1Notify;
        private static FieldInfo _phase1EquippedDefs;
        private static FieldInfo _phase1Applied;
        private static object _phase1Wildcard;
        private BlueprintGuid[] _phase1SetGuids;
        private readonly HashSet<BlueprintGuid> _setFeatureGuids = new HashSet<BlueprintGuid>();
        private static readonly BlueprintGuid NativeEnduringSpellsGuid = BlueprintGuid.Parse("2f206e6d292bdfb4d981e99dcf08153f");
        private static readonly BlueprintGuid NativeEnduringSpellsGreaterGuid = BlueprintGuid.Parse("13f9269b3b48ae94c896f0371ce5e23c");

        private ModData _data;
        private UnityModManager.ModEntry _entry;
        private float _bootstrapTimer;
        private float _iconRetryDelay;
        private float _fallbackTimer;
        private bool _bootstrapped;
        private bool _iconsEnsured;
        private bool _codexVerified;
        private bool _dirty = true;
        private bool _subscribed;

        private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _facts = new Dictionary<BlueprintGuid, BlueprintUnitFact>();
        private readonly Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>> _applied =
            new Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>();
        private readonly Dictionary<UnitEntityData, UnitSnapshot> _snapshots =
            new Dictionary<UnitEntityData, UnitSnapshot>();
        private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

        private readonly Dictionary<BlueprintGuid, BlueprintUnitFact> _desiredBuffer = new Dictionary<BlueprintGuid, BlueprintUnitFact>();
        private readonly List<BlueprintGuid> _removeFactKeys = new List<BlueprintGuid>();
        private readonly List<UnitEntityData> _staleUnits = new List<UnitEntityData>();
        private readonly HashSet<ItemEntity> _visitedItemsBuffer = new HashSet<ItemEntity>();
        private readonly HashSet<BlueprintGuid> _equippedGuidsBuffer = new HashSet<BlueprintGuid>();
        private readonly HashSet<EntityFact> _validModAbilitySet = new HashSet<EntityFact>();
        private readonly HashSet<BlueprintGuid> _seenDesiredDirectGuids = new HashSet<BlueprintGuid>();
        private readonly List<EntityFact> _orphanAbilitiesToRemove = new List<EntityFact>();

        internal void Init(ModData data, UnityModManager.ModEntry entry)
        {
            _instance = this;
            _data = data;
            _entry = entry;
            foreach (var set in data.Sets)
                foreach (var tier in set.Tiers)
                    _setFeatureGuids.Add(tier.FeatureGuid);
            if (data.CommanderEnduringT1 != BlueprintGuid.Empty)
                _setFeatureGuids.Add(data.CommanderEnduringT1);
            if (data.CommanderEnduringT2 != BlueprintGuid.Empty)
                _setFeatureGuids.Add(data.CommanderEnduringT2);
            _phase1SetGuids = new[]
            {
                Phase1NecroCatalog.Lich2, Phase1NecroCatalog.Lich4, Phase1NecroCatalog.Lich6,
                Phase1NecroCatalog.UndeadKing2, Phase1NecroCatalog.UndeadKing3, Phase1NecroCatalog.UndeadKing4,
                Phase1NecroCatalog.Cursed2, Phase1NecroCatalog.Cursed3
            };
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

        internal static void NotifyPhase1()
        {
            _phase1Notify?.Invoke();
        }

        private void TryConnectPhase1()
        {
            if (_phase1Checked || _data.NecroWildcards.ExpansionWildcardGuids.Count == 0)
                return;

            Type driver = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == "HeroesEquipmentMod")
                {
                    driver = assembly.GetType("HeroesEquipmentMod.Driver");
                    if (driver != null)
                        break;
                }
            }
            if (driver == null)
                return;

            var harmony = new Harmony("HeroesEquipmentExpansion.phase1");
            try
            {
                var evaluate = AccessTools.DeclaredMethod(driver, "EvaluateSets", new[] { typeof(UnitBody) });
                var desired = AccessTools.DeclaredMethod(driver, "Desired", new[] { typeof(UnitEntityData) });
                var equippedDefs = AccessTools.DeclaredField(driver, "_equippedDefsBuffer");
                var applied = AccessTools.DeclaredField(driver, "_applied");
                var notify = AccessTools.DeclaredMethod(driver, "NotifyEnabled", Type.EmptyTypes);
                var itemDef = driver.Assembly.GetType("HeroesEquipmentMod.ItemDef");
                if (evaluate?.ReturnType != typeof(void) || evaluate.IsStatic
                    || desired?.ReturnType != typeof(Dictionary<BlueprintGuid, BlueprintUnitFact>) || desired.IsStatic
                    || applied?.FieldType != typeof(Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>) || applied.IsStatic
                    || itemDef == null || equippedDefs?.FieldType != typeof(List<>).MakeGenericType(itemDef) || equippedDefs.IsStatic
                    || notify?.ReturnType != typeof(void) || !notify.IsStatic)
                    throw new InvalidOperationException("Phase 1 driver methods or fields have incompatible signatures");
                var notifyPhase1 = (Action)notify.CreateDelegate(typeof(Action));

                // Phase 1 treats a wildcard without a set tag like its cloak. Its own cap and set branches apply.
                var wildcard = Activator.CreateInstance(itemDef, nonPublic: true);
                AccessTools.DeclaredField(itemDef, "Slug").SetValue(wildcard, "hee-necro-wildcard");
                ((IList)AccessTools.DeclaredField(itemDef, "SetTags").GetValue(wildcard)).Add("UniversalNecroWildcard");

                // A prior attempt may have failed while removing its patches.
                harmony.UnpatchAll(harmony.Id);
                _phase1EquippedDefs = equippedDefs;
                _phase1Applied = applied;
                _phase1Wildcard = wildcard;
                harmony.Patch(evaluate,
                    prefix: new HarmonyMethod(typeof(Driver), nameof(Phase1SetsPrefix)),
                    finalizer: new HarmonyMethod(typeof(Driver), nameof(Phase1SetsFinalizer)));
                harmony.Patch(desired, postfix: new HarmonyMethod(typeof(Driver), nameof(Phase1DesiredPostfix)));
                notifyPhase1();
                _phase1Notify = notifyPhase1;
                _phase1Checked = true;
            }
            catch (Exception e)
            {
                _phase1Notify = null;
                _phase1EquippedDefs = null;
                _phase1Applied = null;
                _phase1Wildcard = null;
                Warn("phase1", e.Message);
                try
                {
                    harmony.UnpatchAll(harmony.Id);
                }
                catch (Exception cleanupError)
                {
                    Warn("phase1-cleanup", cleanupError.Message);
                }
            }
        }

        private static void Phase1SetsPrefix(object __instance, UnitBody body, out IList __state)
        {
            __state = null;
            var wildcards = _instance?._data?.NecroWildcards.ExpansionWildcardGuids;
            if (!_phase1Checked || !Main.Enabled || body == null || wildcards == null)
                return;
            for (int i = 0; i < TotalSlotCount; i++)
            {
                var bp = GetBodySlotItem(body, i)?.Blueprint;
                if (bp != null && wildcards.Contains(bp.AssetGuid))
                {
                    __state = (IList)_phase1EquippedDefs.GetValue(__instance);
                    __state.Add(_phase1Wildcard);
                    return;
                }
            }
        }

        private static void Phase1SetsFinalizer(IList __state)
        {
            __state?.Remove(_phase1Wildcard);
        }

        private static void Phase1DesiredPostfix(object __instance, UnitEntityData unit)
        {
            var instance = _instance;
            if (!_phase1Checked || instance == null || unit == null)
                return;

            // Old saves can already contain a direct set fact from either driver.
            var units = (Dictionary<UnitEntityData, Dictionary<BlueprintGuid, EntityFact>>)_phase1Applied.GetValue(__instance);
            units.TryGetValue(unit, out var applied);
            foreach (var guid in instance._phase1SetGuids)
            {
                if (applied != null && applied.TryGetValue(guid, out var tracked) && IsLiveFact(tracked))
                    continue;
                applied?.Remove(guid);
                var fact = GetDirectSetFact(unit, guid);
                if (fact == null)
                    continue;
                if (applied == null)
                    units[unit] = applied = new Dictionary<BlueprintGuid, EntityFact>();
                applied[guid] = fact;
            }
        }

        private static bool IsLiveFact(EntityFact fact) => fact != null && !fact.IsDisposed;

        private static Feature GetDirectSetFact(UnitEntityData unit, BlueprintGuid guid)
        {
            var bp = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(guid);
            var fact = bp != null ? unit.Descriptor.GetFact(bp) as Feature : null;
            if (!IsLiveFact(fact) || fact.Source != null || fact.SourceItem != null || fact.SourceAbility != null)
                return null;

            var parents = unit.Facts?.List;
            if (parents != null)
            {
                foreach (var parent in parents)
                {
                    if (parent?.IsActive != true)
                        continue;
                    foreach (var component in parent.Components)
                        if (component != null && component.TryGetData<AddFactsData>(out var info)
                            && info?.AppliedFacts?.Contains(fact) == true)
                            return null;
                }
            }
            return fact;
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
            var unit = slot?.Owner?.Unit;
            if (unit == null || unit.IsPlayerFaction)
            {
                if (unit != null)
                    ExpansionMechanics.InvalidateUnit(unit);
                else
                    ExpansionMechanics.InvalidateAllCaches();
                _dirty = true;
            }
        }

        public void HandleUnitChangeActiveEquipmentSet(UnitDescriptor unit)
        {
            if (unit?.Unit == null || unit.Unit.IsPlayerFaction)
            {
                if (unit?.Unit != null)
                    ExpansionMechanics.InvalidateUnit(unit.Unit);
                else
                    ExpansionMechanics.InvalidateAllCaches();
                _dirty = true;
            }
        }

        public void HandleLevelUpComplete(UnitEntityData unit, bool isChargen)
        {
            if (unit == null || unit.IsPlayerFaction)
            {
                if (unit != null)
                    ExpansionMechanics.InvalidateUnit(unit);
                else
                    ExpansionMechanics.InvalidateAllCaches();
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
                _dirty = true;
        }

        public void HandleUnitSpawned(UnitEntityData unit)
        {
            if (unit != null && unit.IsPlayerFaction)
                _dirty = true;
        }

        private void Update()
        {
            if (!Main.Enabled)
                return;

            if (!_bootstrapped)
            {
                _bootstrapTimer += Time.unscaledDeltaTime;
                if (_bootstrapTimer < BootstrapInterval)
                    return;
                _bootstrapTimer = 0f;
                TryConnectPhase1();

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

            if (!_iconsEnsured && (_iconRetryDelay -= Time.unscaledDeltaTime) <= 0f)
            {
                _iconRetryDelay = BootstrapInterval;
                try
                {
                    _iconsEnsured = Icons.Ensure(_data, _entry);
                }
                catch (Exception e)
                {
                    Warn("icons", e.Message);
                }
            }

            if (!_codexVerified)
            {
                _codexVerified = true;
                try
                {
                    MetamagicPatches.VerifyCodexMasterpieceBlueprints(_data, _entry);
                }
                catch (Exception e)
                {
                    Warn("codex", e.Message);
                }
            }

            if (!_dirty)
            {
                _fallbackTimer += Time.unscaledDeltaTime;
                if (_fallbackTimer < FallbackInterval)
                    return;
                _fallbackTimer = 0f;

                TryConnectPhase1();
                ExpansionMechanics.TickTrackedModifiers();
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
            var units = GetPartyUnits(player);
            if (units == null)
                return;

            for (int i = 0; i < units.Count; i++)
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
            ExpansionMechanics.SyncPartyWide();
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
            if (body == null)
                return null;
            switch (index)
            {
                case 0: return body.PrimaryHand?.MaybeItem;
                case 1: return body.SecondaryHand?.MaybeItem;
                case 2: return body.SecondaryHand?.MaybeShield;
                case 3: return body.Armor?.MaybeItem;
                case 4: return body.Shirt?.MaybeItem;
                case 5: return body.Belt?.MaybeItem;
                case 6: return body.Head?.MaybeItem;
                case 7: return body.Glasses?.MaybeItem;
                case 8: return body.Feet?.MaybeItem;
                case 9: return body.Gloves?.MaybeItem;
                case 10: return body.Neck?.MaybeItem;
                case 11: return body.Ring1?.MaybeItem;
                case 12: return body.Ring2?.MaybeItem;
                case 13: return body.Wrist?.MaybeItem;
                case 14: return body.Shoulders?.MaybeItem;
                case 15:
                case 16:
                case 17:
                case 18:
                case 19:
                    var qs = body.QuickSlots;
                    int qi = index - 15;
                    return (qs != null && qi < qs.Length) ? qs[qi]?.MaybeItem : null;
                default:
                    return null;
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

            int tracked = 0;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.Descriptor == null)
                    continue;
                tracked++;
                if (!_snapshots.TryGetValue(unit, out var snap))
                    return true;
                bool isDead = unit.Descriptor.State.IsDead;
                if (snap.IsDead != isDead)
                    return true;
                if (isDead)
                    continue;
                var prog = unit.Descriptor.Progression;
                var body = unit.Body;
                if (snap.Level != prog.CharacterLevel || snap.Mythic != prog.MythicLevel)
                    return true;
                for (int s = 0; s < TotalSlotCount; s++)
                {
                    if (!ReferenceEquals(snap.Slots[s], GetBodySlotItem(body, s)))
                        return true;
                }
            }
            return _snapshots.Count != tracked || _applied.Count > tracked;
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
                for (int s = 0; s < TotalSlotCount; s++)
                    snap.Slots[s] = null;
                return;
            }
            var prog = unit.Descriptor.Progression;
            var body = unit.Body;
            snap.Level = prog.CharacterLevel;
            snap.Mythic = prog.MythicLevel;
            for (int s = 0; s < TotalSlotCount; s++)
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
            for (int i = 0; i < _staleUnits.Count; i++)
                _applied.Remove(_staleUnits[i]);

            _staleUnits.Clear();
            foreach (var u in _snapshots.Keys)
            {
                if (u == null || !units.Contains(u))
                    _staleUnits.Add(u);
            }
            for (int i = 0; i < _staleUnits.Count; i++)
                _snapshots.Remove(_staleUnits[i]);
        }

        private void Reconcile(UnitEntityData unit)
        {
            var desired = EvaluateDesired(unit);
            if (!_applied.TryGetValue(unit, out var applied))
            {
                applied = new Dictionary<BlueprintGuid, EntityFact>();
                _applied[unit] = applied;
            }

            foreach (var guid in _setFeatureGuids)
            {
                if (!Registrar.RegisteredModGuids.Contains(guid)
                    || applied.TryGetValue(guid, out var tracked) && IsLiveFact(tracked))
                    continue;
                var fact = GetDirectSetFact(unit, guid);
                if (fact != null)
                    applied[guid] = fact;
            }

            _removeFactKeys.Clear();
            foreach (var guid in applied.Keys)
            {
                if (!desired.ContainsKey(guid))
                    _removeFactKeys.Add(guid);
            }
            for (int i = 0; i < _removeFactKeys.Count; i++)
            {
                var guid = _removeFactKeys[i];
                var fact = applied[guid];
                applied.Remove(guid);
                if (IsLiveFact(fact))
                    unit.Descriptor.RemoveFact(fact);
            }

            foreach (var pair in desired)
            {
                if (applied.TryGetValue(pair.Key, out var tracked) && IsLiveFact(tracked))
                    continue;
                if (unit.HasFact(pair.Value))
                {
                    // Already granted by another source (e.g., Phase-1 Driver); record null so we never stack or remove it.
                    applied[pair.Key] = null;
                    continue;
                }
                var fact = unit.Descriptor.AddFact(pair.Value);
                applied[pair.Key] = fact;
                if (fact == null)
                    Warn("grant", "AddFact returned null for " + pair.Value.name);
            }

            ReconcileCommanderEnduringSync(unit, desired, applied);
            SweepOrphanModAbilities(unit, desired, applied);
            ExpansionMechanics.SyncUnit(unit);
        }

        private void ReconcileCommanderEnduringSync(
            UnitEntityData unit,
            Dictionary<BlueprintGuid, BlueprintUnitFact> desired,
            Dictionary<BlueprintGuid, EntityFact> applied)
        {
            if (_data == null || unit == null || !unit.IsMainCharacter)
                return;
            EnsureNativeFactBacked(unit, desired, applied, _data.CommanderEnduringT1, NativeEnduringSpellsGuid);
            EnsureNativeFactBacked(unit, desired, applied, _data.CommanderEnduringT2, NativeEnduringSpellsGreaterGuid);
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
            if (applied.TryGetValue(carrierGuid, out var existing) && IsLiveFact(existing))
                unit.Descriptor.RemoveFact(existing);
            applied[carrierGuid] = unit.Descriptor.AddFact(carrierBp);
        }

        private Dictionary<BlueprintGuid, BlueprintUnitFact> EvaluateDesired(UnitEntityData unit)
        {
            _desiredBuffer.Clear();
            _visitedItemsBuffer.Clear();
            _equippedGuidsBuffer.Clear();

            var body = unit.Body;
            if (body == null || _data == null)
                return _desiredBuffer;

            for (int s = 0; s < TotalSlotCount; s++)
            {
                var item = GetBodySlotItem(body, s);
                if (item == null || item.Blueprint == null || !_visitedItemsBuffer.Add(item))
                    continue;
                _equippedGuidsBuffer.Add(item.Blueprint.AssetGuid);
            }

            if (_equippedGuidsBuffer.Count == 0)
                return _desiredBuffer;

            EvaluateExpansionSets(unit);
            return _desiredBuffer;
        }

        private void EvaluateExpansionSets(UnitEntityData unit)
        {
            bool hasTier2 = false;
            bool hasTier3Plus = false;
            for (int i = 0; i < _data.Sets.Count; i++)
            {
                var set = _data.Sets[i];
                if (set == null || set.Tiers.Count == 0)
                    continue;

                int baseCount = 0;
                int extraCount = 0;
                int weaponPoolCount = 0;
                foreach (var guid in _equippedGuidsBuffer)
                {
                    if (set.MemberItemGuids.Contains(guid))
                        baseCount++;
                    else if (set.ExtraMemberGuids.Contains(guid))
                        extraCount++;
                    else if (set.WeaponPoolGuids.Contains(guid))
                        weaponPoolCount++;
                }

                if (set.RequireBaseMember && (baseCount + extraCount) < 1)
                    continue;

                int cappedWeapon = Math.Min(Math.Max(0, set.WeaponPoolCap), weaponPoolCount);
                int total = baseCount + extraCount + cappedWeapon;
                for (int t = 0; t < set.Tiers.Count; t++)
                {
                    var tier = set.Tiers[t];
                    if (total >= tier.Threshold && Registrar.RegisteredModGuids.Contains(tier.FeatureGuid))
                    {
                        AddDesired(_desiredBuffer, tier.FeatureGuid, tier.Feature);
                        if (tier.Threshold >= 2)
                            hasTier2 = true;
                        if (tier.Threshold >= 3)
                            hasTier3Plus = true;
                    }
                }
            }

            if (unit != null && unit.IsMainCharacter)
            {
                if ((hasTier2 || hasTier3Plus)
                    && _data.CommanderEnduringT1 != BlueprintGuid.Empty
                    && Registrar.RegisteredModGuids.Contains(_data.CommanderEnduringT1))
                {
                    AddDesired(_desiredBuffer, _data.CommanderEnduringT1, null);
                }
                if (hasTier3Plus
                    && _data.CommanderEnduringT2 != BlueprintGuid.Empty
                    && Registrar.RegisteredModGuids.Contains(_data.CommanderEnduringT2))
                {
                    AddDesired(_desiredBuffer, _data.CommanderEnduringT2, null);
                }
            }
        }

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

            for (int i = 0; i < facts.Count; i++)
            {
                var f = facts[i];
                if (f == null || !f.IsActive)
                    continue;
                var comps = f.Components;
                if (comps == null || comps.Count == 0)
                    continue;
                for (int j = 0; j < comps.Count; j++)
                {
                    var comp = comps[j];
                    if (comp != null && comp.TryGetData<AddFactsData>(out var afData) && afData?.AppliedFacts != null)
                    {
                        var granted = afData.AppliedFacts;
                        for (int k = 0; k < granted.Count; k++)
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
                if (IsLiveFact(pair.Value))
                {
                    _validModAbilitySet.Add(pair.Value);
                    _seenDesiredDirectGuids.Add(pair.Key);
                }
            }

            for (int i = 0; i < facts.Count; i++)
            {
                var f = facts[i];
                if (f == null || !f.IsActive || f.Blueprint == null)
                    continue;
                if (!(f is Ability || f is ActivatableAbility))
                    continue;
                if (IsAbilityTemporarilyDisabled(f) || f.SourceAbility != null
                    || (f.SourceItem != null && _visitedItemsBuffer.Contains(f.SourceItem)))
                    continue;
                var bpGuid = f.Blueprint.AssetGuid;
                if (!Registrar.RegisteredModGuids.Contains(bpGuid))
                    continue;
                if (_validModAbilitySet.Contains(f))
                    continue;
                if (desired.ContainsKey(bpGuid) && _seenDesiredDirectGuids.Add(bpGuid))
                    continue;

                _orphanAbilitiesToRemove.Add(f);
            }

            for (int i = 0; i < _orphanAbilitiesToRemove.Count; i++)
            {
                var orphan = _orphanAbilitiesToRemove[i];
                if (!IsLiveFact(orphan))
                    continue;
                Warn("cleanup", $"removed orphan/duplicate expansion ability {orphan.Blueprint.name} ({orphan.Blueprint.AssetGuid}) from {unit.CharacterName}");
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

        private void AddDesired(Dictionary<BlueprintGuid, BlueprintUnitFact> result, BlueprintGuid guid, string rawGuid)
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
                return null;
            _facts[guid] = fact;
            return fact;
        }

        private void Warn(string tag, string message)
        {
            if (!_reported.Add(tag + "|" + message))
                return;
            _entry?.Logger?.Log("[warn:" + tag + "] " + message);
        }
    }
}
