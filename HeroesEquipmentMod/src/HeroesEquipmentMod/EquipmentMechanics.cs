using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Controllers.Combat;
using Kingmaker.Designers;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.Items;
using Kingmaker.PubSubSystem;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.Settings;
using Kingmaker.TurnBasedMode;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using TurnBased.Controllers;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// EventBus-driven runtime mechanics dispatcher for 0.1.14 equipment effects,
    /// dynamic ability CL/DC scaling, per-combat resources, and Phase 3-5 extensions.
    /// </summary>
    internal sealed class EquipmentMechanics :
        IGlobalRulebookHandler<RuleCalculateAbilityParams>,
        IGlobalRulebookHandler<RuleApplyMetamagic>,
        IGlobalRulebookHandler<RuleCheckConcentration>,
        IGlobalRulebookHandler<RuleSpellResistanceCheck>,
        IGlobalRulebookHandler<RuleDispelMagic>,
        IGlobalRulebookHandler<RuleSavingThrow>,
        IGlobalRulebookHandler<RuleCastSpell>,
        IGlobalRulebookHandler<RuleSummonUnit>,
        ICalculateSummonUnitsCount,
        IGlobalRulebookHandler<RuleCalculateAttacksCount>,
        IGlobalRulebookHandler<RuleCalculateAttackBonus>,
        IGlobalRulebookHandler<RuleAttackWithWeapon>,
        IGlobalRulebookHandler<RuleCalculateAC>,
        IGlobalRulebookHandler<RuleAttackRoll>,
        IGlobalRulebookHandler<RulePrepareDamage>,
        IGlobalRulebookHandler<RuleCalculateDamage>,
        IGlobalRulebookHandler<RuleDealDamage>,
        IGlobalRulebookHandler<RuleHealDamage>,
        IUnitBuffHandler,
        IUnitSpawnHandler,
        IPartyCombatHandler,
        ITurnBasedModeHandler,
        IUnitRestHandler
    {
        private static EquipmentMechanics _instance;
        private static ModData _data;
        private static UnityModManager.ModEntry _entry;
        private static bool _subscribed;

        private static readonly BlueprintGuid WeirdSpellGuid =
            BlueprintGuid.Parse("870af83be6572594d84d276d7fc583e0"); // Weird

        private static readonly BlueprintGuid GreaterInvisSpellGuid =
            BlueprintGuid.Parse("ecaa0def35b38f949bd1976a6c9539e0"); // InvisibilityGreaterBuff (fallback lookup via manifest too)

        private static readonly BlueprintGuid UndeadTypeGuid =
            BlueprintGuid.Parse("734a29b693e9ec346ba2951b27987e33"); // Traits/Races/Common/UndeadType

        // Cached blueprints
        private static readonly Dictionary<BlueprintGuid, BlueprintUnitFact> FactCache = new Dictionary<BlueprintGuid, BlueprintUnitFact>();
        private static readonly Dictionary<BlueprintGuid, BlueprintBuff> BuffCache = new Dictionary<BlueprintGuid, BlueprintBuff>();
        private static readonly Dictionary<BlueprintGuid, BlueprintAbility> AbilityCache = new Dictionary<BlueprintGuid, BlueprintAbility>();
        private static readonly Dictionary<BlueprintGuid, BlueprintAbilityResource> ResourceCache = new Dictionary<BlueprintGuid, BlueprintAbilityResource>();

        // Indexed manifest mechanics
        private static readonly List<BlueprintGuid> AllPerCombatResourceGuids = new List<BlueprintGuid>();
        private static readonly List<BlueprintGuid> AllCooldownBuffGuids = new List<BlueprintGuid>();
        private static readonly HashSet<BlueprintGuid> SupportWhitelistSpellGuids = new HashSet<BlueprintGuid>();
        private static readonly HashSet<BlueprintGuid> AshStormAbilityGuids = new HashSet<BlueprintGuid>();
        private static readonly Dictionary<BlueprintGuid, MechanicDef> AshStormBySelfBuff = new Dictionary<BlueprintGuid, MechanicDef>();
        private static readonly Dictionary<BlueprintGuid, MechanicDef> WhistleBleedToFeature = new Dictionary<BlueprintGuid, MechanicDef>();

        // 0.1.14d: Per-unit O(1) active mechanic snapshot & party-wide aura short-circuit index
        private sealed class UnitMechCache
        {
            public readonly Dictionary<string, MechanicDef> BestByKind = new Dictionary<string, MechanicDef>(StringComparer.Ordinal);
            public readonly Dictionary<string, List<MechanicDef>> ActiveByKind = new Dictionary<string, List<MechanicDef>>(StringComparer.Ordinal);
            public readonly Dictionary<BlueprintGuid, EntityFact> FactByGuid = new Dictionary<BlueprintGuid, EntityFact>();
            public bool Dirty = true;

            public void Clear()
            {
                BestByKind.Clear();
                foreach (var kv in ActiveByKind)
                    kv.Value.Clear();
                FactByGuid.Clear();
                Dirty = true;
            }
        }

        private sealed class PartyAuraIndex
        {
            public bool Dirty = true;
            public bool HasWhistleDrain;
            public MechanicDef BestWhistleDrain;
            public UnitEntityData WhistleDrainCaster;
            public bool HasWhistleRegenHalf;
            public MechanicDef BestWhistleRegenHalf;
            public UnitEntityData WhistleRegenHalfCaster;
            public bool HasAnyNemesis;
            public bool HasAnyWolfFlank5;
            public bool HasAnyDirgeGuard;
            public bool HasAnyCelestialSave;
            public bool HasAnySummonColdIron;
            public bool HasAnySummonDr;
            public bool HasAnyUndeadKing4pc;
            public bool HasAnyCleansingSr;
            public bool HasAnySummonAura;
            public int MaxUndeadSummonAmuletLv;
            public MechanicDef BestPartySummonAura;
            public bool HasAnyChaosUnbalance;
            public bool HasAnyFlameMark;
            public bool HasAnyUrgashScorch;
            public bool HasAnyCursedSword;
            public bool HasAnyBindingTeamRes;

            public void Reset()
            {
                HasWhistleDrain = false;
                BestWhistleDrain = null;
                WhistleDrainCaster = null;
                HasWhistleRegenHalf = false;
                BestWhistleRegenHalf = null;
                WhistleRegenHalfCaster = null;
                HasAnyNemesis = false;
                HasAnyWolfFlank5 = false;
                HasAnyDirgeGuard = false;
                HasAnyCelestialSave = false;
                HasAnySummonColdIron = false;
                HasAnySummonDr = false;
                HasAnyUndeadKing4pc = false;
                HasAnyCleansingSr = false;
                HasAnySummonAura = false;
                MaxUndeadSummonAmuletLv = 0;
                BestPartySummonAura = null;
                HasAnyChaosUnbalance = false;
                HasAnyFlameMark = false;
                HasAnyUrgashScorch = false;
                HasAnyCursedSword = false;
                HasAnyBindingTeamRes = false;
            }
        }

        private static readonly Dictionary<UnitEntityData, UnitMechCache> UnitCaches = new Dictionary<UnitEntityData, UnitMechCache>();
        private static readonly PartyAuraIndex PartyAuras = new PartyAuraIndex();
        private static readonly List<MechanicDef> EmptyMechList = new List<MechanicDef>(0);
        private static readonly List<UnitEntityData> StaleUnitsBuffer = new List<UnitEntityData>();
        private static readonly int[] SoulMidPool = { 6, 5, 4, 3, 2, 1 };
        private static readonly string[] CooldownBuffKinds =
            { "rose_death_ward", "kirin_ice_prison_burst", "iron_feather_reflect_lethal", "celestial_save_ally", "lich_last_stand" };

        // Combat & round tracking
        private static int _combatId = 1;
        private static int _tbmRound;
        private static TimeSpan _combatStartTime;
        private static bool _inExtraAttack;
        private static bool _inExtraDamage;
        private static bool _inAutoSpell;
        private static int? _overrideAutoCl;
        private static int? _overrideAutoDc;
        private static SpellSchool? _overrideAutoSchool;

        // Per-unit / per-round states
        private static readonly Dictionary<UnitEntityData, int> RoundTracker = new Dictionary<UnitEntityData, int>();
        private static readonly HashSet<(UnitEntityData unit, string key)> PerRoundFlags = new HashSet<(UnitEntityData, string)>();
        private static readonly Dictionary<(UnitEntityData unit, string key), int> PerCombatCounts = new Dictionary<(UnitEntityData, string), int>();
        private static readonly Dictionary<(UnitEntityData unit, string key), int> DailyCounts = new Dictionary<(UnitEntityData, string), int>();
        private static readonly Dictionary<UnitEntityData, int> CleaverRoundHits = new Dictionary<UnitEntityData, int>();
        private static readonly Dictionary<UnitEntityData, Dictionary<UnitEntityData, int>> NemesisAttackers = new Dictionary<UnitEntityData, Dictionary<UnitEntityData, int>>();
        private static readonly Dictionary<UnitEntityData, int> HasteStripTargets = new Dictionary<UnitEntityData, int>();

        // Soulreaver combat/daily state
        private static readonly int[] SoulHigh = { 10, 9, 8 };
        private static readonly int[] SoulMid = { 7, 6, 5 };
        private static readonly int[] SoulLow = { 4, 3, 2, 1 };
        private sealed class SoulState
        {
            public int Charges;
            public int CombatCount;
            public int LastChargeRound = -1;
            public readonly Dictionary<int, int> DailyUsed = new Dictionary<int, int>();
        }
        private static readonly Dictionary<UnitEntityData, SoulState> SoulStates = new Dictionary<UnitEntityData, SoulState>();

        // Dynamic modifiers / temp HP cleanup records
        private sealed class TrackedModifier
        {
            public ModifiableValue Stat;
            public ModifiableValue.Modifier Mod;
            public DateTime? ExpireGameTime;
            public string Tag;
        }
        private static readonly Dictionary<UnitEntityData, List<TrackedModifier>> UnitTrackedMods = new Dictionary<UnitEntityData, List<TrackedModifier>>();
        private static readonly Dictionary<UnitEntityData, int> AoOExtraApplied = new Dictionary<UnitEntityData, int>();
        private static readonly Dictionary<UnitEntityData, (int bonus, List<TrackedModifier> mods)> SummonModsApplied = new Dictionary<UnitEntityData, (int, List<TrackedModifier>)>();
        private static readonly Dictionary<UnitEntityData, (int sig, List<TrackedModifier> mods)> UndeadPartyModsApplied = new Dictionary<UnitEntityData, (int, List<TrackedModifier>)>();
        private static readonly Dictionary<UnitEntityData, UnitEntityData> UndeadKingRavenerByCaster = new Dictionary<UnitEntityData, UnitEntityData>();
        private static readonly Dictionary<UnitEntityData, (int id, int sr)> CleansingSrApplied = new Dictionary<UnitEntityData, (int, int)>();

        // Damage / heal / spell transient state inside a rule execution chain
        private static readonly HashSet<RuleDealDamage> PendingConsumedDoublePhys = new HashSet<RuleDealDamage>();
        private static readonly HashSet<RuleDealDamage> PendingLethalSaveRules = new HashSet<RuleDealDamage>();
        private static readonly Dictionary<RuleDealDamage, (string kind, MechanicDef mech, UnitEntityData saviour)> PendingLethalAction =
            new Dictionary<RuleDealDamage, (string, MechanicDef, UnitEntityData)>();
        private static readonly HashSet<Buff> ExtendedBuffsGuard = new HashSet<Buff>();
        private static readonly Dictionary<UnitEntityData, double> RoseCleanseLastTime = new Dictionary<UnitEntityData, double>();
        private static readonly List<Buff> RoseCleanseBuffer = new List<Buff>();
        private static readonly Dictionary<UnitEntityData, int> SummonMaxRemaining = new Dictionary<UnitEntityData, int>();
        private static readonly Dictionary<MechanicsContext, bool> SummonMaximizeContexts = new Dictionary<MechanicsContext, bool>();
        private static readonly Dictionary<UnitEntityData, int> UnitPreHealDamage = new Dictionary<UnitEntityData, int>();
        private static readonly Dictionary<RuleCalculateDamage, List<MechanicDef>> PendingHalfColdImmunity = new Dictionary<RuleCalculateDamage, List<MechanicDef>>();
        private static readonly Dictionary<RuleDealDamage, int> PendingNegAbsorbHeal = new Dictionary<RuleDealDamage, int>();
        private static readonly HashSet<(MechanicsContext ctx, UnitEntityData target)> Lich4pcSurgeTriggered = new HashSet<(MechanicsContext, UnitEntityData)>();
        private static readonly HashSet<RulePrepareDamage> IgnoredArmorApplied = new HashSet<RulePrepareDamage>();

        // 0.1.14c: Staff Arcane Overcharge 10-round team aura -> delayed backlash tracking
        private static readonly Dictionary<BlueprintGuid, MechanicDef> OverchargeCarrierByGuid = new Dictionary<BlueprintGuid, MechanicDef>();
        private static readonly Dictionary<BlueprintGuid, MechanicDef> OverchargeEffectByGuid = new Dictionary<BlueprintGuid, MechanicDef>();
        private static readonly Dictionary<(UnitEntityData caster, int tier), HashSet<UnitEntityData>> OverchargeBeneficiaries =
            new Dictionary<(UnitEntityData, int), HashSet<UnitEntityData>>();

        internal static void Init(ModData data, UnityModManager.ModEntry entry)
        {
            _data = data;
            _entry = entry;
            BuildSupportWhitelist();
            IndexManifestMechanics();

            if (_instance == null)
                _instance = new EquipmentMechanics();
            if (!_subscribed)
            {
                EventBus.Subscribe(_instance);
                _subscribed = true;
            }
        }

        private static void IndexManifestMechanics()
        {
            AllPerCombatResourceGuids.Clear();
            AllCooldownBuffGuids.Clear();
            AshStormAbilityGuids.Clear();
            AshStormBySelfBuff.Clear();
            OverchargeCarrierByGuid.Clear();
            OverchargeEffectByGuid.Clear();
            OverchargeBeneficiaries.Clear();
            UnitCaches.Clear();
            PartyAuras.Reset();
            PartyAuras.Dirty = true;
            FactCache.Clear();
            BuffCache.Clear();
            AbilityCache.Clear();
            ResourceCache.Clear();

            if (_data?.Mechanics == null)
                return;

            var seenRes = new HashSet<BlueprintGuid>();
            var seenCdBuff = new HashSet<BlueprintGuid>();
            var cdKindSet = new HashSet<string>(CooldownBuffKinds, StringComparer.Ordinal);
            foreach (var m in _data.Mechanics)
            {
                if (m.PerCombatResGuid != BlueprintGuid.Empty && seenRes.Add(m.PerCombatResGuid))
                    AllPerCombatResourceGuids.Add(m.PerCombatResGuid);
                if (cdKindSet.Contains(m.Kind))
                {
                    var cdG = m.GuidField("cd_buff");
                    if (cdG != BlueprintGuid.Empty && seenCdBuff.Add(cdG))
                        AllCooldownBuffGuids.Add(cdG);
                }
                if (m.Kind == "ash_dragon_storm")
                {
                    var abilG = m.GuidField("abil");
                    if (abilG != BlueprintGuid.Empty)
                        AshStormAbilityGuids.Add(abilG);
                }
                else if (m.Kind == "staff_overcharge")
                {
                    var cg = m.GuidField("carrier_buff");
                    var eg = m.GuidField("effect_buff");
                    if (cg != BlueprintGuid.Empty)
                        OverchargeCarrierByGuid[cg] = m;
                    if (eg != BlueprintGuid.Empty)
                        OverchargeEffectByGuid[eg] = m;
                }
            }
        }

        private static void BuildSupportWhitelist()
        {
            SupportWhitelistSpellGuids.Clear();
            // Heartrending Song support spells
            foreach (var s in new[]
            {
                "faabd2cc67efa4646ac58c7bb3e40fcc", // Prayer
                "0413915f355a38146bc6ad40cdf27b3f", // DeathWard
                "4c349361d720e844e846ad8c19959b1e", // FreedomOfMovement
                "e15e5e7045fda2244b98c8f010adfe31", // HeroismGreater
                "55a037e514c0ee14a8e3ed14b47061de", // RemoveFear
                "03a9630394d10164a9410882d31572f0", // RemoveSickness
                "7a5b5bf845779a941a67251539545762", // RemoveParalysis
                "dc6af3b4fd149f841912d8a3ce0983de", // RemoveCurse
                "5b77d7cc65b8ab74688e74a37fc2f553", // Heal
                "c66e86905f7606c4eaa5c774f0357b2b", // CureCriticalWounds
                "ff8f1534f66559c478448723e16b6624", // HealMass
                "d5847cad0b0e54c4d82d6c59a3cda6b0", // BreathOfLife
                "5d3d689392e4ff740a761ef346815074", // BlessingOfLuckAndResolve
            })
            {
                if (ModData.TryParseGuid(s, out var g))
                    SupportWhitelistSpellGuids.Add(g);
            }
        }

        // ------------------------- Sync & Lookup Helpers -------------------------

        internal static void InvalidateUnit(UnitEntityData unit)
        {
            if (unit != null && UnitCaches.TryGetValue(unit, out var cache))
                cache.Dirty = true;
            PartyAuras.Dirty = true;
        }

        internal static void InvalidateAllCaches()
        {
            foreach (var kv in UnitCaches)
                kv.Value.Dirty = true;
            PartyAuras.Dirty = true;
        }

        internal static void OnAreaUnload()
        {
            UnitCaches.Clear();
            PartyAuras.Reset();
            PartyAuras.Dirty = true;

            RoundTracker.Clear();
            PerRoundFlags.Clear();
            PerCombatCounts.Clear();
            CleaverRoundHits.Clear();
            NemesisAttackers.Clear();
            HasteStripTargets.Clear();
            UnitTrackedMods.Clear();
            AoOExtraApplied.Clear();
            SummonModsApplied.Clear();
            UndeadPartyModsApplied.Clear();
            UndeadKingRavenerByCaster.Clear();
            CleansingSrApplied.Clear();

            PendingConsumedDoublePhys.Clear();
            PendingLethalSaveRules.Clear();
            PendingLethalAction.Clear();
            ExtendedBuffsGuard.Clear();
            RoseCleanseLastTime.Clear();
            SummonMaxRemaining.Clear();
            SummonMaximizeContexts.Clear();
            UnitPreHealDamage.Clear();
            PendingHalfColdImmunity.Clear();
            PendingNegAbsorbHeal.Clear();
            Lich4pcSurgeTriggered.Clear();
            IgnoredArmorApplied.Clear();
            OverchargeBeneficiaries.Clear();
        }

        private static UnitMechCache GetOrBuildUnitCache(UnitEntityData unit)
        {
            if (unit == null || _data == null || !unit.IsPlayerFaction)
                return null;
            if (UnitCaches.TryGetValue(unit, out var cache))
            {
                if (!cache.Dirty)
                    return cache;
                cache.Clear();
            }
            else
            {
                cache = new UnitMechCache();
                UnitCaches[unit] = cache;
            }

            cache.Dirty = false;
            var facts = unit.Facts?.List;
            if (facts == null || _data.MechanicsByFeatureGuid.Count == 0)
                return cache;

            for (int i = 0; i < facts.Count; i++)
            {
                var fact = facts[i];
                var bp = fact?.Blueprint;
                if (bp == null)
                    continue;
                var guid = bp.AssetGuid;
                if (!_data.MechanicsByFeatureGuid.TryGetValue(guid, out var mechs))
                    continue;

                if (!cache.FactByGuid.ContainsKey(guid))
                    cache.FactByGuid[guid] = fact;

                for (int j = 0; j < mechs.Count; j++)
                {
                    var m = mechs[j];
                    if (!cache.ActiveByKind.TryGetValue(m.Kind, out var list))
                        cache.ActiveByKind[m.Kind] = list = new List<MechanicDef>(2);
                    list.Add(m);

                    if (!cache.BestByKind.TryGetValue(m.Kind, out var curBest) || m.Stage >= curBest.Stage)
                        cache.BestByKind[m.Kind] = m;
                }
            }
            return cache;
        }

        private static PartyAuraIndex EnsurePartyAuras()
        {
            if (!PartyAuras.Dirty)
                return PartyAuras;

            PartyAuras.Reset();
            PartyAuras.Dirty = false;

            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return PartyAuras;

            for (int i = 0; i < party.Count; i++)
            {
                var p = party[i];
                if (p == null || p.Descriptor == null || p.Descriptor.State.IsDead)
                    continue;
                var c = GetOrBuildUnitCache(p);
                if (c == null || c.BestByKind.Count == 0)
                    continue;

                if (c.BestByKind.TryGetValue("whistle_fort_ac_drain", out var wd))
                {
                    if (!PartyAuras.HasWhistleDrain || wd.Stage >= PartyAuras.BestWhistleDrain.Stage)
                    {
                        PartyAuras.HasWhistleDrain = true;
                        PartyAuras.BestWhistleDrain = wd;
                        PartyAuras.WhistleDrainCaster = p;
                    }
                }
                if (c.BestByKind.TryGetValue("whistle_regen_half", out var wr))
                {
                    if (!PartyAuras.HasWhistleRegenHalf || wr.Stage >= PartyAuras.BestWhistleRegenHalf.Stage)
                    {
                        PartyAuras.HasWhistleRegenHalf = true;
                        PartyAuras.BestWhistleRegenHalf = wr;
                        PartyAuras.WhistleRegenHalfCaster = p;
                    }
                }
                if (!PartyAuras.HasAnyNemesis && (c.BestByKind.ContainsKey("nemesis_ally_mark") || c.BestByKind.ContainsKey("nemesis_fury")))
                    PartyAuras.HasAnyNemesis = true;
                if (!PartyAuras.HasAnyWolfFlank5 && c.BestByKind.ContainsKey("wolf_flank_5"))
                    PartyAuras.HasAnyWolfFlank5 = true;
                if (!PartyAuras.HasAnyDirgeGuard && c.BestByKind.ContainsKey("dirge_guard_t3"))
                    PartyAuras.HasAnyDirgeGuard = true;
                if (!PartyAuras.HasAnyCelestialSave && c.BestByKind.ContainsKey("celestial_save_ally"))
                    PartyAuras.HasAnyCelestialSave = true;
                if (!PartyAuras.HasAnyUndeadKing4pc && c.BestByKind.ContainsKey("undead_king_4pc_lord"))
                    PartyAuras.HasAnyUndeadKing4pc = true;
                if (!PartyAuras.HasAnyCleansingSr && c.BestByKind.ContainsKey("cleansing_aura_sr"))
                    PartyAuras.HasAnyCleansingSr = true;
                if (c.BestByKind.ContainsKey("undead_summon_aura"))
                    PartyAuras.MaxUndeadSummonAmuletLv = Math.Max(PartyAuras.MaxUndeadSummonAmuletLv, p.Descriptor.Progression.CharacterLevel);

                if (c.ActiveByKind.TryGetValue("summon_aura_buff", out var saList) && saList.Count > 0)
                {
                    PartyAuras.HasAnySummonAura = true;
                    for (int j = 0; j < saList.Count; j++)
                    {
                        var sm = saList[j];
                        if (sm.Bool("cold_iron")) PartyAuras.HasAnySummonColdIron = true;
                        if (sm.Int("dr") > 0) PartyAuras.HasAnySummonDr = true;
                        if (PartyAuras.BestPartySummonAura == null || sm.Int("bonus") > PartyAuras.BestPartySummonAura.Int("bonus"))
                            PartyAuras.BestPartySummonAura = sm;
                    }
                }

                if (!PartyAuras.HasAnyChaosUnbalance && c.BestByKind.ContainsKey("chaos_unbalance"))
                    PartyAuras.HasAnyChaosUnbalance = true;
                if (!PartyAuras.HasAnyFlameMark && c.BestByKind.ContainsKey("flame_mark_3"))
                    PartyAuras.HasAnyFlameMark = true;
                if (!PartyAuras.HasAnyUrgashScorch && c.BestByKind.ContainsKey("urgash_scorch"))
                    PartyAuras.HasAnyUrgashScorch = true;
                if (!PartyAuras.HasAnyCursedSword && c.BestByKind.ContainsKey("cursed_sword_strike"))
                    PartyAuras.HasAnyCursedSword = true;
                if (!PartyAuras.HasAnyBindingTeamRes && c.BestByKind.ContainsKey("binding_team_res_2d6"))
                    PartyAuras.HasAnyBindingTeamRes = true;
            }
            return PartyAuras;
        }

        internal static void SyncUnit(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null || unit.Descriptor == null || _data == null)
                return;

            // Rebuild this unit's O(1) mechanic cache immediately after Driver.Reconcile
            InvalidateUnit(unit);
            GetOrBuildUnitCache(unit);

            // 1. AoO Extra count (Griffin T5)
            int desiredExtraAoO = 0;
            var aooMechs = GetActiveMechs(unit, "griffin_aoo_touch_trip");
            for (int i = 0; i < aooMechs.Count; i++)
                desiredExtraAoO = Math.Max(desiredExtraAoO, aooMechs[i].Int("extra_aoo", 0));

            AoOExtraApplied.TryGetValue(unit, out int currentExtraAoO);
            if (currentExtraAoO != desiredExtraAoO)
            {
                RemoveTrackedByTag(unit, "AoOExtra");
                if (desiredExtraAoO > 0)
                {
                    var mod = unit.Stats.AttackOfOpportunityCount.AddModifier(desiredExtraAoO, ModifierDescriptor.UntypedStackable);
                    RecordTrackedMod(unit, unit.Stats.AttackOfOpportunityCount, mod, "AoOExtra", null);
                }
                AoOExtraApplied[unit] = desiredExtraAoO;
            }

            CleanupExpiredTrackedMods(unit);
        }

        internal static void SyncPartyWide()
        {
            if (!Main.Enabled || _data == null)
                return;

            var auras = EnsurePartyAuras();

            // 1. Cleansing Aura T5 dynamic SR refresh (only run when active or cleaning up prior SR)
            if (auras.HasAnyCleansingSr || CleansingSrApplied.Count > 0)
                SyncCleansingAuraSr();

            // 2. Summon Aura & Undead Lord Aura refresh (only scan scene units when active or cleaning up)
            if (auras.HasAnySummonAura || SummonModsApplied.Count > 0)
                SyncAllFriendlySummons();
            if (auras.HasAnyUndeadKing4pc || auras.MaxUndeadSummonAmuletLv > 0 || UndeadPartyModsApplied.Count > 0)
                SyncAllFriendlyUndeadUnits();

            // 3. Prune zombie unit references from cross-area dictionaries (prevents save-load leaks while preserving same-save daily counts)
            PruneStaleUnitReferences();
        }

        private static void SyncCleansingAuraSr()
        {
            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;

            var desiredSrByAlly = new Dictionary<UnitEntityData, int>();
            for (int i = 0; i < party.Count; i++)
            {
                var src = party[i];
                if (src == null || src.Descriptor == null || src.Descriptor.State.IsDead || !src.IsInGame)
                    continue;
                if (!HasActiveKind(src, "cleansing_aura_sr"))
                    continue;
                int targetSr = 15 + src.Descriptor.Progression.CharacterLevel / 2;
                float radiusM = 32.Feet().Meters;
                for (int j = 0; j < party.Count; j++)
                {
                    var ally = party[j];
                    if (ally == null || ally.Descriptor == null || ally.Descriptor.State.IsDead)
                        continue;
                    if (ally == src || ally.DistanceTo(src.Position) <= radiusM)
                    {
                        if (!desiredSrByAlly.TryGetValue(ally, out int cur) || targetSr > cur)
                            desiredSrByAlly[ally] = targetSr;
                    }
                }
            }

            // Remove stale SR entries from allies who no longer qualify
            StaleUnitsBuffer.Clear();
            foreach (var kv in CleansingSrApplied)
            {
                if (kv.Key == null || !desiredSrByAlly.ContainsKey(kv.Key))
                    StaleUnitsBuffer.Add(kv.Key);
            }
            for (int i = 0; i < StaleUnitsBuffer.Count; i++)
            {
                var u = StaleUnitsBuffer[i];
                if (CleansingSrApplied.TryGetValue(u, out var prev))
                {
                    try { u?.Get<UnitPartSpellResistance>()?.Remove(prev.id); } catch { }
                    CleansingSrApplied.Remove(u);
                }
            }

            // Apply / update desired SR
            foreach (var kv in desiredSrByAlly)
            {
                var ally = kv.Key;
                int targetSr = kv.Value;
                var srPart = ally.Ensure<UnitPartSpellResistance>();
                if (CleansingSrApplied.TryGetValue(ally, out var prev))
                {
                    if (prev.sr != targetSr)
                    {
                        srPart.Remove(prev.id);
                        int id = srPart.AddResistance(targetSr, "HEM_CleansingAura_SR", null, null, null);
                        CleansingSrApplied[ally] = (id, targetSr);
                    }
                }
                else
                {
                    int id = srPart.AddResistance(targetSr, "HEM_CleansingAura_SR", null, null, null);
                    CleansingSrApplied[ally] = (id, targetSr);
                }
            }
        }

        private static void PruneStaleUnitReferences()
        {
            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;

            // Prune UnitCaches for units no longer in party
            if (UnitCaches.Count > party.Count + 4)
            {
                StaleUnitsBuffer.Clear();
                foreach (var u in UnitCaches.Keys)
                {
                    if (u == null || !u.IsInGame || (!party.Contains(u) && u.Descriptor?.State?.IsDead == true))
                        StaleUnitsBuffer.Add(u);
                }
                for (int i = 0; i < StaleUnitsBuffer.Count; i++)
                    UnitCaches.Remove(StaleUnitsBuffer[i]);
            }

            // Prune SoulStates & DailyCounts for destroyed/old-save unit instances
            if (SoulStates.Count > 0)
            {
                StaleUnitsBuffer.Clear();
                foreach (var u in SoulStates.Keys)
                {
                    if (u == null || !party.Contains(u))
                        StaleUnitsBuffer.Add(u);
                }
                for (int i = 0; i < StaleUnitsBuffer.Count; i++)
                    SoulStates.Remove(StaleUnitsBuffer[i]);
            }

            if (DailyCounts.Count > 0)
            {
                List<(UnitEntityData, string)> staleDaily = null;
                foreach (var k in DailyCounts.Keys)
                {
                    if (k.unit == null || !party.Contains(k.unit))
                    {
                        if (staleDaily == null) staleDaily = new List<(UnitEntityData, string)>();
                        staleDaily.Add(k);
                    }
                }
                if (staleDaily != null)
                {
                    for (int i = 0; i < staleDaily.Count; i++)
                        DailyCounts.Remove(staleDaily[i]);
                }
            }
        }

        private static BlueprintUnitFact GetFactBp(BlueprintGuid g)
        {
            if (g == BlueprintGuid.Empty) return null;
            if (FactCache.TryGetValue(g, out var f)) return f;
            f = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(g);
            if (f != null) FactCache[g] = f;
            return f;
        }

        private static EntityFact GetUnitFact(UnitEntityData unit, BlueprintGuid g)
        {
            if (g == BlueprintGuid.Empty || unit == null)
                return null;
            var cache = GetOrBuildUnitCache(unit);
            if (cache != null && cache.FactByGuid.TryGetValue(g, out var cachedFact))
                return cachedFact;
            var list = unit.Facts?.List;
            if (list == null)
                return null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Blueprint?.AssetGuid == g)
                    return list[i];
            }
            return null;
        }

        private static BlueprintBuff GetBuffBp(BlueprintGuid g)
        {
            if (g == BlueprintGuid.Empty) return null;
            if (BuffCache.TryGetValue(g, out var b)) return b;
            b = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(g);
            if (b != null) BuffCache[g] = b;
            return b;
        }

        private static BlueprintAbility GetAbilityBp(BlueprintGuid g)
        {
            if (g == BlueprintGuid.Empty) return null;
            if (AbilityCache.TryGetValue(g, out var a)) return a;
            a = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(g);
            if (a != null) AbilityCache[g] = a;
            return a;
        }

        private static BlueprintAbilityResource GetResourceBp(BlueprintGuid g)
        {
            if (g == BlueprintGuid.Empty) return null;
            if (ResourceCache.TryGetValue(g, out var r)) return r;
            r = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(g);
            if (r != null) ResourceCache[g] = r;
            return r;
        }

        private static bool HasActiveKind(UnitEntityData unit, string kind)
        {
            var cache = GetOrBuildUnitCache(unit);
            return cache != null && cache.BestByKind.ContainsKey(kind);
        }

        private static List<MechanicDef> GetActiveMechs(UnitEntityData unit, string kind)
        {
            var cache = GetOrBuildUnitCache(unit);
            if (cache != null && cache.ActiveByKind.TryGetValue(kind, out var list) && list.Count > 0)
                return list;
            return EmptyMechList;
        }

        private static MechanicDef GetBestActiveMech(UnitEntityData unit, string kind)
        {
            var cache = GetOrBuildUnitCache(unit);
            if (cache != null && cache.BestByKind.TryGetValue(kind, out var best))
                return best;
            return null;
        }

        private static bool WeaponMatches(ItemEntityWeapon weapon, MechanicDef m)
        {
            if (weapon?.Blueprint == null || m == null)
                return false;
            return m.WeaponGuid != BlueprintGuid.Empty && weapon.Blueprint.AssetGuid == m.WeaponGuid;
        }

        private static int CurrentRound(UnitEntityData unit)
        {
            if (_tbmRound > 0)
                return _tbmRound;
            var now = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
            var sec = Math.Max(0.0, (now - _combatStartTime).TotalSeconds);
            return 1 + (int)(sec / 6.0);
        }

        private static void CheckRoundRollover(UnitEntityData unit)
        {
            int cur = CurrentRound(unit);
            if (!RoundTracker.TryGetValue(unit, out int prev) || prev != cur)
            {
                RoundTracker[unit] = cur;
                if (PerRoundFlags.Count > 0)
                    PerRoundFlags.RemoveWhere(x => x.unit == unit);
                CleaverRoundHits[unit] = 0;
            }
        }

        private static bool ConsumePerRoundFlag(UnitEntityData unit, string key)
        {
            CheckRoundRollover(unit);
            var tuple = (unit, key);
            if (PerRoundFlags.Contains(tuple))
                return false;
            PerRoundFlags.Add(tuple);
            return true;
        }

        private static bool IsFirstRound(UnitEntityData unit)
        {
            if (unit == null || !unit.IsInCombat)
                return false;
            if (CombatController.IsInTurnBasedCombat())
                return _tbmRound <= 1;
            var now = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
            return (now - _combatStartTime).TotalSeconds < 6.0;
        }

        private static StatType GetBestMentalStat(UnitEntityData unit)
        {
            if (unit?.Stats == null)
                return StatType.Charisma;
            int intel = unit.Stats.Intelligence;
            int wis = unit.Stats.Wisdom;
            int cha = unit.Stats.Charisma;
            if (cha >= intel && cha >= wis) return StatType.Charisma;
            return wis >= intel ? StatType.Wisdom : StatType.Intelligence;
        }

        private static int GetBestMentalBonus(UnitEntityData unit)
        {
            var s = GetBestMentalStat(unit);
            return unit?.Stats?.GetStat<ModifiableValueAttributeStat>(s)?.Bonus ?? 0;
        }

        private static Buff ApplyTimedBuff(UnitEntityData target, UnitEntityData caster, BlueprintGuid buffGuid, int rounds)
        {
            if (target?.Descriptor == null || buffGuid == BlueprintGuid.Empty)
                return null;
            var bp = GetBuffBp(buffGuid);
            if (bp == null)
                return null;
            TimeSpan? dur = rounds > 0 ? new Rounds(rounds).Seconds : (TimeSpan?)null;
            return target.Descriptor.AddBuff(bp, caster ?? target, dur);
        }

        private static Buff ApplyOrStackBuff(UnitEntityData target, UnitEntityData caster, BlueprintGuid buffGuid, int maxRanks, int rounds)
        {
            if (target?.Descriptor == null || buffGuid == BlueprintGuid.Empty)
                return null;
            var bp = GetBuffBp(buffGuid);
            if (bp == null)
                return null;
            var existing = target.Buffs.GetBuff(bp);
            if (existing != null)
            {
                if (existing.Rank < maxRanks)
                    existing.AddRank(1);
                if (rounds > 0)
                    existing.SetDuration(new Rounds(rounds).Seconds);
                return existing;
            }
            TimeSpan? dur = rounds > 0 ? new Rounds(rounds).Seconds : (TimeSpan?)null;
            return target.Descriptor.AddBuff(bp, caster ?? target, dur);
        }

        private static void RecordTrackedMod(UnitEntityData unit, ModifiableValue stat, ModifiableValue.Modifier mod, string tag, TimeSpan? dur)
        {
            if (unit == null || stat == null || mod == null)
                return;
            if (!UnitTrackedMods.TryGetValue(unit, out var list))
                UnitTrackedMods[unit] = list = new List<TrackedModifier>();
            DateTime? exp = dur.HasValue
                ? new DateTime(((Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero) + dur.Value).Ticks)
                : (DateTime?)null;
            list.Add(new TrackedModifier { Stat = stat, Mod = mod, ExpireGameTime = exp, Tag = tag });
        }

        private static void RemoveTrackedByTag(UnitEntityData unit, string tag)
        {
            if (unit == null || !UnitTrackedMods.TryGetValue(unit, out var list))
                return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Tag == tag)
                {
                    try { list[i].Stat?.RemoveModifier(list[i].Mod); } catch { }
                    list.RemoveAt(i);
                }
            }
        }

        private static void CleanupExpiredTrackedMods(UnitEntityData unit)
        {
            if (unit == null || !UnitTrackedMods.TryGetValue(unit, out var list))
                return;
            var nowTicks = (Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero).Ticks;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].ExpireGameTime.HasValue && nowTicks >= list[i].ExpireGameTime.Value.Ticks)
                {
                    try { list[i].Stat?.RemoveModifier(list[i].Mod); } catch { }
                    list.RemoveAt(i);
                }
            }
        }

        private static void GrantTempHp(UnitEntityData unit, int amount, string tag, int rounds = 10)
        {
            if (unit?.Stats == null || amount <= 0)
                return;
            CleanupExpiredTrackedMods(unit);
            int curShield = unit.Stats.TemporaryHitPoints;
            if (curShield >= amount && UnitTrackedMods.TryGetValue(unit, out var existingList))
            {
                for (int i = 0; i < existingList.Count; i++)
                {
                    if (existingList[i].Tag == tag)
                        return;
                }
            }
            RemoveTrackedByTag(unit, tag);
            var mod = unit.Stats.TemporaryHitPoints.AddModifier(amount, ModifierDescriptor.UntypedStackable);
            RecordTrackedMod(unit, unit.Stats.TemporaryHitPoints, mod, tag, new Rounds(rounds).Seconds);
        }

        private static void TriggerSafeAutoSpell(UnitEntityData caster, UnitEntityData target, BlueprintAbility spell, int cl, int dc, SpellSchool? schoolOverride = null)
        {
            if (caster == null || target == null || spell == null || _inAutoSpell)
                return;
            _inAutoSpell = true;
            _overrideAutoCl = cl;
            _overrideAutoDc = dc;
            _overrideAutoSchool = schoolOverride;
            try
            {
                var ad = new AbilityData(spell, caster.Descriptor)
                {
                    OverrideCasterLevel = cl,
                    OverrideDC = dc,
                    IsChildSpell = true,
                };
                if (ad.CanTarget(target))
                    Rulebook.Trigger(new RuleCastSpell(ad, target) { IsDuplicateSpellApplied = true });
            }
            catch (Exception e)
            {
                _entry?.Logger?.Warning("EquipmentMechanics auto spell error: " + e.Message);
            }
            finally
            {
                _inAutoSpell = false;
                _overrideAutoCl = null;
                _overrideAutoDc = null;
                _overrideAutoSchool = null;
            }
        }

        private static void TriggerFreeExtraAttack(UnitEntityData attacker, UnitEntityData target, ItemEntityWeapon weapon)
        {
            if (attacker == null || target == null || weapon == null || target.Descriptor.State.IsDead || _inExtraAttack)
                return;
            _inExtraAttack = true;
            try
            {
                var extra = new RuleAttackWithWeapon(attacker, target, weapon, 0)
                {
                    ExtraAttack = true,
                    IsFirstAttack = false,
                    IsFullAttack = false,
                };
                Rulebook.Trigger(extra);
            }
            catch (Exception e)
            {
                _entry?.Logger?.Warning("EquipmentMechanics extra attack error: " + e.Message);
            }
            finally
            {
                _inExtraAttack = false;
            }
        }

        private static void RestoreAllPerCombatResources()
        {
            if (_data == null || AllPerCombatResourceGuids.Count == 0)
                return;
            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;

            for (int i = 0; i < AllPerCombatResourceGuids.Count; i++)
            {
                var resBp = GetResourceBp(AllPerCombatResourceGuids[i]);
                if (resBp == null)
                    continue;
                for (int j = 0; j < party.Count; j++)
                {
                    var unit = party[j];
                    if (unit?.Resources != null && unit.Resources.ContainsResource(resBp))
                        unit.Resources.Restore(resBp);
                }
            }
        }

        // ------------------------- Combat / Rest / Buff Hooks -------------------------

        public void HandlePartyCombatStateChanged(bool inCombat)
        {
            if (!Main.Enabled)
                return;

            _combatId++;
            _tbmRound = CombatController.IsInTurnBasedCombat() ? 1 : 0;
            _combatStartTime = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
            RoundTracker.Clear();
            PerRoundFlags.Clear();
            CleaverRoundHits.Clear();
            NemesisAttackers.Clear();
            HasteStripTargets.Clear();
            Lich4pcSurgeTriggered.Clear();
            PendingNegAbsorbHeal.Clear();
            PendingConsumedDoublePhys.Clear();
            PendingLethalSaveRules.Clear();
            PendingLethalAction.Clear();
            PendingHalfColdImmunity.Clear();
            RoseCleanseLastTime.Clear();
            SummonMaxRemaining.Clear();
            SummonMaximizeContexts.Clear();
            UnitPreHealDamage.Clear();
            ExtendedBuffsGuard.Clear();

            if (!inCombat)
            {
                // Settle remaining Soulreaver stacks before clearing combat counts
                foreach (var kv in SoulStates)
                {
                    TryRedeemSoulreaver(kv.Key, kv.Value, settling: true);
                    kv.Value.Charges = 0;
                    kv.Value.CombatCount = 0;
                    kv.Value.LastChargeRound = -1;
                }
                PerCombatCounts.Clear();
                RestoreAllPerCombatResources();
                RemoveCooldownBuffs(rest: false);
            }
            else
            {
                PerCombatCounts.Clear();
                foreach (var st in SoulStates.Values)
                {
                    st.Charges = 0;
                    st.CombatCount = 0;
                    st.LastChargeRound = -1;
                }
            }
        }

        public void HandleSurpriseRoundStarted() { _tbmRound = 0; }
        public void HandleRoundStarted(int round) { _tbmRound = round; }
        public void HandleTurnStarted(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null)
                return;
            if (unit.IsPlayerFaction)
                CheckRoundRollover(unit);
            CleanupExpiredTrackedMods(unit);

            // #12 Sword of Whistlebone: each round under bone-rot drains Fort -1 & Natural AC -2 (max 2 stacks)
            if (unit.IsInCombat)
            {
                var auras = EnsurePartyAuras();
                if (auras.HasWhistleDrain && auras.BestWhistleDrain != null && HasWhistleBleed(unit))
                {
                    var best = auras.BestWhistleDrain;
                    ApplyOrStackBuff(unit, auras.WhistleDrainCaster ?? unit, best.BuffGuid, best.Int("max_ranks", 2), best.Int("rounds", 4));
                }
            }
        }
        public void HandleUnitControlChanged(UnitEntityData unit) { }
        public void HandleUnitNotSurprised(UnitEntityData unit, RuleSkillCheck perceptionCheck) { }

        public void HandleUnitRest(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null)
                return;

            if (DailyCounts.Count > 0)
            {
                List<(UnitEntityData, string)> keys = null;
                foreach (var k in DailyCounts.Keys)
                {
                    if (k.unit == unit)
                    {
                        if (keys == null) keys = new List<(UnitEntityData, string)>();
                        keys.Add(k);
                    }
                }
                if (keys != null)
                {
                    for (int i = 0; i < keys.Count; i++)
                        DailyCounts.Remove(keys[i]);
                }
            }

            if (SoulStates.TryGetValue(unit, out var st))
            {
                st.Charges = 0;
                st.CombatCount = 0;
                st.DailyUsed.Clear();
            }

            RestoreAllPerCombatResources();
            RemoveCooldownBuffs(rest: true);
        }

        private static void RemoveCooldownBuffs(bool rest)
        {
            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null || AllCooldownBuffGuids.Count == 0)
                return;

            for (int i = 0; i < party.Count; i++)
            {
                var u = party[i];
                if (u?.Buffs == null) continue;
                for (int j = 0; j < AllCooldownBuffGuids.Count; j++)
                {
                    var bp = GetBuffBp(AllCooldownBuffGuids[j]);
                    if (bp != null && u.Buffs.GetBuff(bp) != null)
                        GameHelper.RemoveBuff(u, bp);
                }
            }
        }

        public void HandleUnitSpawned(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null)
                return;
            if (unit.IsPlayerFaction || IsFriendlySummon(unit))
            {
                SyncUnitOrSummon(unit);
                SyncUndeadUnitBonuses(unit);
            }
        }

        public void HandleBuffDidAdded(Buff buff)
        {
            if (!Main.Enabled || buff?.Owner?.Unit == null || buff.Context == null)
                return;
            if (ExtendedBuffsGuard.Contains(buff))
                return;

            var target = buff.Owner.Unit;
            var caster = buff.Context.MaybeCaster;

            // 0.1.14c: Track every ally who benefited from Arcane Overcharge team aura (even if they leave early)
            if (buff.Blueprint != null && OverchargeEffectByGuid.TryGetValue(buff.Blueprint.AssetGuid, out var ocEff))
            {
                int tier = ocEff.Int("tier", 3);
                if (tier < 5)
                {
                    var ownerKey = caster ?? target;
                    var mapKey = (ownerKey, tier);
                    if (!OverchargeBeneficiaries.TryGetValue(mapKey, out var set))
                        OverchargeBeneficiaries[mapKey] = set = new HashSet<UnitEntityData>();
                    set.Add(target);
                }
            }
            if (buff.Blueprint != null && OverchargeCarrierByGuid.TryGetValue(buff.Blueprint.AssetGuid, out var ocCar))
            {
                int tier = ocCar.Int("tier", 3);
                if (tier < 5)
                {
                    var mapKey = (target, tier);
                    if (!OverchargeBeneficiaries.TryGetValue(mapKey, out var set))
                        OverchargeBeneficiaries[mapKey] = set = new HashSet<UnitEntityData>();
                    set.Add(target);
                }
            }

            // #18 Iron Feather T3-T5: downgrade strong control to Staggered 1 round (max 2/combat)
            if (!buff.Blueprint.IsFromSpell || caster == null || target.IsEnemy(caster))
            {
                if (IsStrongControlBuff(buff))
                {
                    var fe = GetBestActiveMech(target, "iron_feather_downgrade");
                    if (fe != null)
                    {
                        int maxC = fe.Int("max_per_combat", 2);
                        PerCombatCounts.TryGetValue((target, "fe_downgrade"), out int used);
                        if (used < maxC)
                        {
                            PerCombatCounts[(target, "fe_downgrade")] = used + 1;
                            var stagG = fe.GuidField("staggered_buff");
                            buff.Remove();
                            ApplyTimedBuff(target, target, stagG, 1);
                            return;
                        }
                    }
                }
            }

            // #27 Sar-Aggreth T3-T5 & #20 Heartrending T2+: extend helpful spell buff durations
            if (caster != null && buff.Context.SourceAbility != null && !buff.IsPermanent && buff.TimeLeft > TimeSpan.Zero)
            {
                if (caster.IsAlly(target) && IsHelpfulBuffSpell(buff.Context.SourceAbility, buff))
                {
                    float mult = 1.0f;
                    if (HasActiveKind(caster, "sar_double_duration"))
                        mult = 2.0f;
                    else
                    {
                        var dirge = GetBestActiveMech(caster, "dirge_hymn");
                        if (dirge != null && dirge.Stage >= 2 && SupportWhitelistSpellGuids.Contains(buff.Context.SourceAbility.AssetGuid))
                            mult = 1.5f;
                    }
                    if (mult > 1.05f)
                    {
                        ExtendedBuffsGuard.Add(buff);
                        try
                        {
                            var extraSec = TimeSpan.FromSeconds(buff.TimeLeft.TotalSeconds * (mult - 1.0f));
                            buff.IncreaseDuration(extraSec);
                        }
                        finally
                        {
                            ExtendedBuffsGuard.Remove(buff);
                        }
                    }
                }
            }

            // #26 Soulreaver: applying negative/control spell buff to enemy contributes Soul Echo stack
            if (caster != null && caster != target && caster.IsEnemy(target) && buff.Context.SourceAbility != null && IsControlOrDebuff(buff))
            {
                var srMech = GetBestActiveMech(caster, "soul_slot_refund");
                if (srMech != null)
                    RegisterSoulreaverTrigger(caster, srMech);
            }
        }

        public void HandleBuffDidRemoved(Buff buff)
        {
            if (buff != null)
                ExtendedBuffsGuard.Remove(buff);

            // 0.1.14c: When Arcane Overcharge 10-round aura carrier expires, apply delayed backlash
            // to every ally who benefited during the aura (T3: Exhausted + 2 temp neg levels; T4: Fatigued; T5: none)
            if (!Main.Enabled || buff?.Blueprint == null || buff.Owner?.Unit == null)
                return;
            if (!OverchargeCarrierByGuid.TryGetValue(buff.Blueprint.AssetGuid, out var oc))
                return;

            int tier = oc.Int("tier", 3);
            var carrierOwner = buff.Owner.Unit;
            var mapKey = (carrierOwner, tier);
            HashSet<UnitEntityData> beneficiaries;
            if (OverchargeBeneficiaries.TryGetValue(mapKey, out beneficiaries))
                OverchargeBeneficiaries.Remove(mapKey);
            else
                beneficiaries = new HashSet<UnitEntityData> { carrierOwner };
            beneficiaries.Add(carrierOwner);

            if (tier >= 5)
                return;

            var exhaustGuid = oc.GuidField("exhaust_buff");
            var fatigueGuid = oc.GuidField("fatigue_buff");
            int negLevels = oc.Int("neg_levels", tier == 3 ? 2 : 0);

            foreach (var u in beneficiaries)
            {
                if (u == null || u.Descriptor == null || u.Descriptor.State.IsDead)
                    continue;
                try
                {
                    if (tier == 3)
                    {
                        if (exhaustGuid != BlueprintGuid.Empty)
                            ApplyTimedBuff(u, carrierOwner, exhaustGuid, 100); // 10 minutes
                        if (negLevels > 0)
                            Rulebook.Trigger(new RuleDrainEnergy(u, u, EnergyDrainType.Temporary, TimeSpan.FromMinutes(10), DiceFormula.Zero, negLevels));
                    }
                    else if (tier == 4)
                    {
                        if (fatigueGuid != BlueprintGuid.Empty)
                            ApplyTimedBuff(u, carrierOwner, fatigueGuid, 50); // 5 minutes
                    }
                }
                catch (Exception ex)
                {
                    _entry?.Logger?.Warning("Overcharge backlash failed: " + ex.Message);
                }
            }
        }

        private static bool IsStrongControlBuff(Buff buff)
        {
            var desc = buff.Context?.SpellDescriptor ?? SpellDescriptor.None;
            if ((desc & (SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Petrified |
                         SpellDescriptor.Daze | SpellDescriptor.Confusion | SpellDescriptor.Compulsion |
                         SpellDescriptor.Fear | SpellDescriptor.Frightened)) != 0)
                return true;

            var name = buff.Blueprint?.name ?? "";
            return name.IndexOf("Stun", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Paraly", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Daze", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Dominate", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Confus", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Hold", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsControlOrDebuff(Buff buff)
        {
            var desc = buff.Context?.SpellDescriptor ?? SpellDescriptor.None;
            if ((desc & (SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Daze |
                         SpellDescriptor.Confusion | SpellDescriptor.Compulsion | SpellDescriptor.Fear |
                         SpellDescriptor.Frightened | SpellDescriptor.Shaken | SpellDescriptor.Charm |
                         SpellDescriptor.NegativeEmotion | SpellDescriptor.MindAffecting)) != 0)
                return true;
            return buff.Blueprint != null && !buff.Context.SourceAbility.NotOffensive;
        }

        private static bool IsHelpfulBuffSpell(BlueprintAbility abil, Buff buff = null)
        {
            if (abil == null || abil.Type != AbilityType.Spell)
                return false;
            if (SupportWhitelistSpellGuids.Contains(abil.AssetGuid))
                return true;
            return abil.EffectOnAlly == AbilityEffectOnUnit.Helpful || abil.NotOffensive;
        }

        // ------------------------- Spell & Ability Params / Summons -------------------------

        public void OnEventAboutToTrigger(RuleCalculateAbilityParams evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;

            if (_inAutoSpell)
            {
                if (_overrideAutoCl.HasValue) evt.ReplaceCasterLevel = _overrideAutoCl.Value;
                if (_overrideAutoDc.HasValue) evt.ReplaceDC = _overrideAutoDc.Value;
                return;
            }

            // Dynamic Ability scaling from manifest["dynamic_abilities"]
            var matchedDyn = ResolveDynamicAbility(evt);
            if (matchedDyn != null)
            {
                if (matchedDyn.ClMode == "dyn")
                    evt.ReplaceCasterLevel = Math.Max(1, evt.Initiator.Descriptor.Progression.CharacterLevel + matchedDyn.ClBonus);
                if (matchedDyn.DcMode == "dyn")
                {
                    evt.ReplaceDC = null;
                    evt.ReplaceStat = GetBestMentalStat(evt.Initiator);
                    if (matchedDyn.DcBonus != 0)
                        evt.AddBonusDC(matchedDyn.DcBonus);
                    if (!evt.ReplaceSpellLevel.HasValue && matchedDyn.SpellLevel >= 0)
                        evt.ReplaceSpellLevel = matchedDyn.SpellLevel;
                }
            }

            // #29 Crystal Rose Staff (T3-T5): direct auto-Empower on Abjuration/Transmutation/Illusion/Healing spells
            var caster = evt.Initiator;
            if (evt.Spell != null && evt.Spell.Type == AbilityType.Spell
                && (evt.Spell.AvailableMetamagic & Metamagic.Empower) != 0
                && !evt.HasMetamagic(Metamagic.Empower)
                && IsRoseEmpowerSpell(evt.Spell))
            {
                var rose = GetBestActiveMech(caster, "rose_school_pen");
                if (rose != null && rose.Bool("empower"))
                    evt.AddMetamagic(Metamagic.Empower);
            }

            // #27 Dragonbone T5: first 3 summoning casts per combat maximize count and duration
            if (evt.Spell != null && IsSummoningSpell(evt.Spell))
            {
                var sm = GetBestActiveMech(caster, "summon_max_3");
                if (sm != null)
                {
                    PerCombatCounts.TryGetValue((caster, "summon_max_3"), out int used);
                    if (used < sm.Int("max_casts", 3))
                    {
                        SummonMaxRemaining[caster] = sm.Int("max_casts", 3) - used;
                    }
                }
            }
        }

        public void OnEventDidTrigger(RuleCalculateAbilityParams evt) { }

        private static DynamicAbilityDef ResolveDynamicAbility(RuleCalculateAbilityParams evt)
        {
            if (_data?.DynamicAbilitiesByGuid == null)
                return null;
            if (evt.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(evt.Blueprint.AssetGuid, out var direct))
                return direct;
            var cur = evt.AbilityData;
            int guard = 0;
            while (cur != null && guard++ < 6)
            {
                if (cur.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(cur.Blueprint.AssetGuid, out var found))
                    return found;
                if (cur.Fact?.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(cur.Fact.Blueprint.AssetGuid, out var factFound))
                    return factFound;
                cur = cur.ConvertedFrom;
            }
            return null;
        }

        private static bool IsSummoningSpell(BlueprintAbility abil)
        {
            if (abil == null) return false;
            if ((abil.SpellDescriptor & SpellDescriptor.Summoning) != 0)
                return true;
            var n = abil.name ?? "";
            return n.IndexOf("Summon", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("AnimateDead", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsRoseSchoolSpell(BlueprintAbility abil)
        {
            if (abil == null) return false;
            var school = abil.School;
            return school == SpellSchool.Abjuration
                || school == SpellSchool.Transmutation
                || school == SpellSchool.Illusion;
        }

        private static bool IsRoseEmpowerSpell(BlueprintAbility abil)
        {
            if (abil == null) return false;
            if (IsRoseSchoolSpell(abil)) return true;
            return (abil.SpellDescriptor & (SpellDescriptor.Cure | SpellDescriptor.RestoreHP)) != 0;
        }

        private static bool IsRoseCleanseCondition(UnitCondition cond)
        {
            return cond == UnitCondition.Frightened
                || cond == UnitCondition.Shaken
                || cond == UnitCondition.Cowering
                || cond == UnitCondition.Fatigued
                || cond == UnitCondition.Exhausted
                || cond == UnitCondition.Sickened
                || cond == UnitCondition.Nauseated
                || cond == UnitCondition.Dazed;
        }

        private static void TryCleanseRoseConditions(UnitEntityData target)
        {
            if (target == null || target.Descriptor == null || target.Descriptor.State.IsDead || !target.IsPlayerFaction)
                return;
            var now = Game.Instance?.TimeController?.GameTime.TotalSeconds ?? 0.0;
            if (RoseCleanseLastTime.TryGetValue(target, out var last) && now - last < 6.0 && now >= last)
                return;

            const SpellDescriptor CleanseDescriptors =
                SpellDescriptor.Fear | SpellDescriptor.Frightened | SpellDescriptor.Shaken
                | SpellDescriptor.Fatigue | SpellDescriptor.Exhausted
                | SpellDescriptor.Sickened | SpellDescriptor.Nauseated
                | SpellDescriptor.Daze;

            RoseCleanseBuffer.Clear();
            var buffs = target.Buffs?.RawFacts;
            if (buffs != null)
            {
                for (int i = 0; i < buffs.Count; i++)
                {
                    var b = buffs[i];
                    if (b == null || !b.Active || b.Blueprint == null)
                        continue;
                    bool match = ((b.Context?.SpellDescriptor ?? SpellDescriptor.None) & CleanseDescriptors) != 0
                        || (b.Blueprint.SpellDescriptor & CleanseDescriptors) != 0;
                    if (!match)
                    {
                        var comps = b.Blueprint.ComponentsArray;
                        if (comps != null)
                        {
                            for (int j = 0; j < comps.Length; j++)
                            {
                                if (comps[j] is AddCondition ac && IsRoseCleanseCondition(ac.Condition))
                                {
                                    match = true;
                                    break;
                                }
                            }
                        }
                    }
                    if (match)
                        RoseCleanseBuffer.Add(b);
                }
            }

            bool removedAny = RoseCleanseBuffer.Count > 0;
            for (int i = 0; i < RoseCleanseBuffer.Count; i++)
                RoseCleanseBuffer[i].Remove();
            RoseCleanseBuffer.Clear();

            var st = target.Descriptor.State;
            if (st.HasCondition(UnitCondition.Frightened) || st.HasCondition(UnitCondition.Shaken)
                || st.HasCondition(UnitCondition.Cowering) || st.HasCondition(UnitCondition.Fatigued)
                || st.HasCondition(UnitCondition.Exhausted) || st.HasCondition(UnitCondition.Sickened)
                || st.HasCondition(UnitCondition.Nauseated) || st.HasCondition(UnitCondition.Dazed))
            {
                st.RemoveConditionAll(UnitCondition.Frightened);
                st.RemoveConditionAll(UnitCondition.Shaken);
                st.RemoveConditionAll(UnitCondition.Cowering);
                st.RemoveConditionAll(UnitCondition.Fatigued);
                st.RemoveConditionAll(UnitCondition.Exhausted);
                st.RemoveConditionAll(UnitCondition.Sickened);
                st.RemoveConditionAll(UnitCondition.Nauseated);
                st.RemoveConditionAll(UnitCondition.Dazed);
                removedAny = true;
            }

            if (removedAny)
                RoseCleanseLastTime[target] = now;
        }

        public void OnEventAboutToTrigger(RuleApplyMetamagic evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Spell == null)
                return;

            // #33 Urgash T3-T5: Fire spell Empower/Maximize metamagic cost -1
            if ((evt.Spell.SpellDescriptor & SpellDescriptor.Fire) != 0 && HasActiveKind(evt.Initiator, "urgash_fire_meta_cost"))
            {
                if (evt.AppliedMetamagics.Contains(Metamagic.Empower) || evt.AppliedMetamagics.Contains(Metamagic.Maximize))
                    evt.ReduceCost(1);
            }
        }

        public void OnEventDidTrigger(RuleApplyMetamagic evt) { }

        public void OnEventAboutToTrigger(RuleCheckConcentration evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;
            if (HasActiveKind(evt.Initiator, "cast_no_interrupt"))
                evt.CustomDC = -999;
        }

        public void OnEventDidTrigger(RuleCheckConcentration evt) { }

        public void OnEventAboutToTrigger(RuleSpellResistanceCheck evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;

            var caster = evt.Initiator;
            if (evt.Ability != null && evt.Ability.Type == AbilityType.Spell && IsRoseSchoolSpell(evt.Ability))
            {
                var activeRose = GetBestActiveMech(caster, "rose_school_pen");
                if (activeRose != null)
                    evt.AddSpellPenetration(activeRose.Int("pen", 1), ModifierDescriptor.UntypedStackable);
            }

            // Cursed Armor 4pc Sword debuff: effective -4 Spell Resistance on target (+4 spell pen against it)
            if (evt.Target != null && EnsurePartyAuras().HasAnyCursedSword
                && _data != null && _data.MechanicsByKind.TryGetValue("cursed_sword_strike", out var csList))
            {
                for (int i = 0; i < csList.Count; i++)
                {
                    var cs = csList[i];
                    var debBp = GetBuffBp(cs.BuffGuid);
                    if (debBp != null && evt.Target.Buffs.GetBuff(debBp) != null)
                    {
                        evt.AddSpellPenetration(cs.Int("sr_penalty", 4), ModifierDescriptor.UntypedStackable);
                        break;
                    }
                }
            }
        }

        public void OnEventDidTrigger(RuleSpellResistanceCheck evt) { }

        public void OnEventAboutToTrigger(RuleDispelMagic evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;
            var m = GetBestActiveMech(evt.Initiator, "cleansing_break_cl");
            if (m != null)
            {
                var abil = evt.Reason?.Ability?.Blueprint ?? evt.Context?.SourceAbility;
                if (abil != null && (abil.name.IndexOf("BreakEnchantment", StringComparison.OrdinalIgnoreCase) >= 0
                    || abil.name.IndexOf("cleansing", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    evt.MaxCasterLevel = null;
                    int minCl = m.Int("cl", 18);
                    int baseCl = evt.Reason?.Context?.Params?.CasterLevel ?? evt.Initiator.Descriptor.Progression.CharacterLevel;
                    if (minCl > baseCl)
                        evt.Bonus += (minCl - baseCl);
                }
            }
        }

        public void OnEventDidTrigger(RuleDispelMagic evt) { }

        public void OnEventAboutToTrigger(RuleSavingThrow evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;

            if (_inAutoSpell && _overrideAutoDc.HasValue)
            {
                int delta = _overrideAutoDc.Value - evt.DifficultyClass;
                if (delta != 0) evt.AddBonusDC(delta);
                return;
            }

            // #28 Nameless T5: Dispel success burst Will save uses dynamic Illusion DC
            var caster = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
            var factBp = evt.Reason?.Fact?.Blueprint ?? evt.Reason?.Context?.AssociatedBlueprint;
            if (caster != null && factBp != null && evt.Type == SavingThrowType.Will && evt.DifficultyClass == 25)
            {
                var nm = GetBestActiveMech(caster, "nameless_dispel_dyn_dc");
                if (nm != null && factBp.AssetGuid == nm.FeatureGuid)
                {
                    int dynDc = ComputeDynamicIllusionDc(caster);
                    evt.AddBonusDC(dynDc - evt.DifficultyClass);
                }
            }
        }

        public void OnEventDidTrigger(RuleSavingThrow evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;
            var target = evt.Initiator;
            var caster = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
            var srcAbil = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
            if (caster == null || srcAbil == null || !caster.IsEnemy(target))
                return;

            // #35 Batu Totem T3-T5: Sonic spell hits target even if saved
            if ((srcAbil.SpellDescriptor & SpellDescriptor.Sonic) != 0)
            {
                var sonicBuffMech = GetBestActiveMech(caster, "apply_buff_on_sonic_spell");
                if (sonicBuffMech != null)
                    ApplyTimedBuff(target, caster, sonicBuffMech.BuffGuid, sonicBuffMech.Int("rounds", 2));
            }

            // #23 Netherworld T3-T5: Ray of Enfeeblement applies no-save penalty
            var nether = GetBestActiveMech(caster, "nether_ray_no_save");
            if (nether != null && (srcAbil.AssetGuid == nether.GuidField("ray_guid")
                || srcAbil.name.IndexOf("RayOfEnfeeblement", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                ApplyTimedBuff(target, caster, nether.BuffGuid, nether.Int("rounds", 3));
            }

            // #26 Soulreaver shock on Necro/Illusion/Enchantment spell
            if (srcAbil.School == SpellSchool.Necromancy || srcAbil.School == SpellSchool.Illusion || srcAbil.School == SpellSchool.Enchantment)
            {
                var shock = GetBestActiveMech(caster, "soulreaver_shock");
                if (shock != null)
                    ApplyTimedBuff(target, caster, shock.BuffGuid, shock.Int("rounds", 2));
            }

            // LICH SET 4pc: Necromancy/Conjuration control spells (without damage) trigger 1d6/CL Unholy surge (uncapped) once per (context, target)
            if (!_inExtraDamage && evt.Reason?.Context != null && caster.IsPlayerFaction && caster.IsEnemy(target) && srcAbil.Type == AbilityType.Spell
                && (srcAbil.School == SpellSchool.Necromancy || srcAbil.School == SpellSchool.Conjuration))
            {
                var l4 = GetBestActiveMech(caster, "lich_4pc_spell_surge");
                if (l4 != null && Lich4pcSurgeTriggered.Add((evt.Reason.Context, target)))
                {
                    int cl = evt.Reason.Context.Params?.CasterLevel ?? caster.Descriptor.Progression.CharacterLevel;
                    if (cl <= 0) cl = caster.Descriptor.Progression.CharacterLevel;
                    int diceCount = Math.Max(1, cl * l4.Int("dice_per_cl", 1));
                    _inExtraDamage = true;
                    try
                    {
                        var ud = new EnergyDamage(new DiceFormula(diceCount, DiceType.D6), 0, DamageEnergyType.Unholy);
                        Rulebook.Trigger(new RuleDealDamage(caster, target, ud));
                    }
                    finally { _inExtraDamage = false; }
                }
            }

            // Target succeeded save checks:
            if (evt.Success)
            {
                // #30 The Oblivion T3-T5: target saved vs caster spell -> -2 AC for 3 rounds
                var obl = GetBestActiveMech(caster, "oblivion_fail_ac_2");
                if (obl != null)
                    ApplyTimedBuff(target, caster, obl.BuffGuid, obl.Int("rounds", 3));

                // #28 Nameless T3-T5: Illusion Death spell saved -> 4d6 direct mental backlash
                if (srcAbil.School == SpellSchool.Illusion && (srcAbil.SpellDescriptor & SpellDescriptor.Death) != 0)
                {
                    var backlash = GetBestActiveMech(caster, "nameless_illusion_backlash");
                    if (backlash != null && !_inExtraDamage)
                    {
                        _inExtraDamage = true;
                        try
                        {
                            var dd = new DirectDamage(new DiceFormula(backlash.Int("dice", 4), DiceType.D6), 0);
                            Rulebook.Trigger(new RuleDealDamage(caster, target, dd));
                        }
                        finally { _inExtraDamage = false; }
                    }
                }
            }
        }

        private static int ComputeDynamicIllusionDc(UnitEntityData caster)
        {
            var dummyIllusion = GetAbilityBp(WeirdSpellGuid);
            if (dummyIllusion != null)
            {
                var p = Rulebook.Trigger(new RuleCalculateAbilityParams(caster, dummyIllusion, null)
                {
                    ReplaceSpellLevel = 9,
                    ReplaceStat = GetBestMentalStat(caster),
                });
                return p.Result.DC;
            }
            return 10 + 9 + GetBestMentalBonus(caster);
        }

        public void OnEventAboutToTrigger(RuleCastSpell evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Spell?.Blueprint == null)
                return;
            var caster = evt.Initiator;
            var bp = evt.Spell.Blueprint;

            // #27 Dragonbone T5 summon_max_3 tracking per cast
            if (IsSummoningSpell(bp) && SummonMaxRemaining.ContainsKey(caster))
            {
                var sm = GetBestActiveMech(caster, "summon_max_3");
                if (sm != null)
                {
                    PerCombatCounts.TryGetValue((caster, "summon_max_3"), out int used);
                    if (used < sm.Int("max_casts", 3))
                    {
                        PerCombatCounts[(caster, "summon_max_3")] = used + 1;
                        if (evt.Context != null)
                            SummonMaximizeContexts[evt.Context] = true;
                    }
                }
            }
        }

        public void OnEventDidTrigger(RuleCastSpell evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Spell?.Blueprint == null)
                return;

            var caster = evt.Initiator;
            var bp = evt.Spell.Blueprint;
            var parentBp = evt.Spell.ConvertedFrom?.Blueprint ?? bp;

            // #8 Dragon Flame Tongue T5 Ash Dragon Storm active
            if (AshStormAbilityGuids.Contains(bp.AssetGuid) || AshStormAbilityGuids.Contains(parentBp.AssetGuid))
            {
                ExecuteAshDragonStorm(caster);
                return;
            }

            if (_inAutoSpell)
                return;

            // #29 Crystal Rose Staff (T3-T5): casting beneficial buff spells cleanses fear/fatigue/exhaustion/sickened/daze
            var rose = GetBestActiveMech(caster, "rose_school_pen");
            if (rose != null && rose.Bool("cleanse") && bp.Type == AbilityType.Spell && IsHelpfulBuffSpell(bp))
            {
                var singleTarget = evt.SpellTarget?.Unit;
                if (singleTarget != null && singleTarget.IsPlayerFaction)
                {
                    TryCleanseRoseConditions(singleTarget);
                }
                else
                {
                    float rMeters = 30.Feet().Meters;
                    foreach (var u in GameHelper.GetTargetsAround(caster.Position, rMeters, false, false))
                    {
                        if (u != null && u.IsPlayerFaction && !u.Descriptor.State.IsDead)
                            TryCleanseRoseConditions(u);
                    }
                }
            }

            // #20 Heartrending Song: Dirge Hymn (beneficial spells -> 30ft allies buff + enemies debuff)
            if (IsHelpfulBuffSpell(bp))
            {
                var hymn = GetBestActiveMech(caster, "dirge_hymn");
                if (hymn != null)
                {
                    float rMeters = hymn.Int("radius", 30).Feet().Meters;
                    int rounds = hymn.Int("rounds", 3);
                    var allyBuffG = hymn.GuidField("ally_buff");
                    var enemyBuffG = hymn.GuidField("enemy_buff");
                    int tempHp = hymn.Int("temp_hp");
                    foreach (var u in GameHelper.GetTargetsAround(caster.Position, rMeters, false, false))
                    {
                        if (u.Descriptor.State.IsDead) continue;
                        if (caster.IsAlly(u))
                        {
                            ApplyTimedBuff(u, caster, allyBuffG, rounds);
                            if (tempHp > 0) GrantTempHp(u, tempHp, "DirgeTempHp", rounds);
                        }
                        else if (caster.IsEnemy(u) && enemyBuffG != BlueprintGuid.Empty)
                        {
                            ApplyTimedBuff(u, caster, enemyBuffG, rounds);
                        }
                    }
                }

                // #27 Sar-Aggreth T5: Team shield 15 temp HP within 30ft
                var sar = GetBestActiveMech(caster, "sar_team_shield_15");
                if (sar != null)
                {
                    float rMeters = sar.Int("radius", 30).Feet().Meters;
                    int amt = sar.Int("amount", 15);
                    foreach (var u in GameHelper.GetTargetsAround(caster.Position, rMeters, false, false))
                    {
                        if (!u.Descriptor.State.IsDead && caster.IsAlly(u))
                            GrantTempHp(u, amt, "SarTeamShield", 10);
                    }
                }
            }

            // Grand Lich 4pc: Necromancy / Conjuration offensive or control spell -> temp HP 40 + Level*3
            if (caster.IsPlayerFaction && bp.Type == AbilityType.Spell
                && (bp.School == SpellSchool.Necromancy || bp.School == SpellSchool.Conjuration)
                && (bp.CanTargetEnemies || bp.CanTargetPoint))
            {
                var l4 = GetBestActiveMech(caster, "lich_4pc_spell_surge");
                if (l4 != null)
                {
                    int lv = caster.Descriptor.Progression.CharacterLevel;
                    int shield = l4.Int("temp_base", 40) + lv * l4.Int("temp_per_lv", 3);
                    GrantTempHp(caster, shield, "Lich4pcShield", 100);
                }
            }

            // Undead King 4pc: Casting 6th+ level Necromancy spell summons empowered Ravener
            if (caster.IsPlayerFaction && bp.Type == AbilityType.Spell && bp.School == SpellSchool.Necromancy && evt.Spell.SpellLevel >= 6)
            {
                var uk4 = GetBestActiveMech(caster, "undead_king_4pc_lord");
                if (uk4 != null)
                    TrySummonUndeadKingRavener(caster, uk4);
            }
        }

        private static void ExecuteAshDragonStorm(UnitEntityData caster)
        {
            var ash = GetBestActiveMech(caster, "ash_dragon_storm");
            if (ash == null || _inExtraDamage)
                return;
            var cl = ash.Int("cl", 20);
            var dc = ash.Int("dc", 32);
            var vulnG = ash.GuidField("vuln_buff");
            var blindG = ash.GuidField("blind_buff");

            Vector3 forward = caster.OrientationDirection;
            float range = 30.Feet().Meters;
            var targets = GameHelper.GetTargetsAround(caster.Position, range, false, false)
                .Where(u => u != null && !u.Descriptor.State.IsDead && !caster.IsAlly(u) && caster.IsEnemy(u))
                .Where(u => u.DistanceTo(caster.Position) <= 5.Feet().Meters || Vector3.Dot((u.Position - caster.Position).normalized, forward) >= 0.45f)
                .ToList();

            _inExtraDamage = true;
            try
            {
                foreach (var t in targets)
                {
                    var save = new RuleSavingThrow(t, SavingThrowType.Reflex, dc);
                    Rulebook.Trigger(save);
                    var ed = new EnergyDamage(new DiceFormula(15, DiceType.D6), 0, DamageEnergyType.Fire)
                    {
                        IgnoreReduction = true,
                        IgnoreImmunities = true,
                    };
                    var deal = new RuleDealDamage(caster, t, ed) { HalfBecauseSavingThrow = save.Success };
                    Rulebook.Trigger(deal);
                    ApplyTimedBuff(t, caster, vulnG, 3);
                    if (!save.Success)
                        ApplyTimedBuff(t, caster, blindG, 3);
                }
            }
            finally { _inExtraDamage = false; }
        }

        private static void DealForceAoe(UnitEntityData caster, Vector3 center, int radiusFeet, int diceCount)
        {
            if (caster == null || _inExtraDamage || diceCount <= 0)
                return;
            _inExtraDamage = true;
            try
            {
                float rMeters = radiusFeet.Feet().Meters;
                foreach (var u in GameHelper.GetTargetsAround(center, rMeters, false, false))
                {
                    if (u == null || u.Descriptor.State.IsDead || caster.IsAlly(u) || !caster.IsEnemy(u))
                        continue;
                    var fd = new ForceDamage(new ModifiableDiceFormula(new DiceFormula(diceCount, DiceType.D6)), 0);
                    Rulebook.Trigger(new RuleDealDamage(caster, u, fd));
                }
            }
            finally { _inExtraDamage = false; }
        }

        // ------------------------- Summon Count / Duration / Aura -------------------------

        public void HandleCalculateSummonUnitsCount(MechanicsContext mechanicsContext, ContextDiceValue contextDiceValue, ref int count)
        {
            if (!Main.Enabled || mechanicsContext?.MaybeCaster == null || contextDiceValue == null)
                return;
            var caster = mechanicsContext.MaybeCaster;
            if (!SummonMaximizeContexts.ContainsKey(mechanicsContext))
            {
                var sm = GetBestActiveMech(caster, "summon_max_3");
                if (sm == null || mechanicsContext.SourceAbility == null || !IsSummoningSpell(mechanicsContext.SourceAbility))
                    return;
                PerCombatCounts.TryGetValue((caster, "summon_max_3"), out int used);
                if (used > sm.Int("max_casts", 3))
                    return;
            }
            int diceCnt = contextDiceValue.DiceCountValue.Calculate(mechanicsContext);
            int sides = contextDiceValue.DiceType.Sides();
            int bonus = contextDiceValue.BonusValue.Calculate(mechanicsContext);
            int maxCnt = diceCnt * sides + bonus;
            if (maxCnt > count)
                count = maxCnt;
        }

        public void OnEventAboutToTrigger(RuleSummonUnit evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;
            if (evt.Context != null && SummonMaximizeContexts.ContainsKey(evt.Context))
                evt.BonusDuration += evt.Duration;
        }

        public void OnEventDidTrigger(RuleSummonUnit evt)
        {
            if (!Main.Enabled || evt?.SummonedUnit == null)
                return;
            SyncUnitOrSummon(evt.SummonedUnit);
            SyncUndeadUnitBonuses(evt.SummonedUnit);
        }

        private static bool IsFriendlySummon(UnitEntityData unit)
        {
            if (unit?.Descriptor == null || !unit.IsPlayerFaction)
                return false;
            return unit.Descriptor.Get<UnitPartSummonedMonster>() != null;
        }

        private static bool IsUndeadUnit(UnitEntityData unit)
        {
            if (unit?.Descriptor == null) return false;
            var undeadBp = GetFactBp(UndeadTypeGuid);
            if (undeadBp != null && unit.Descriptor.HasFact(undeadBp))
                return true;
            var bpName = unit.Blueprint?.name ?? "";
            return bpName.IndexOf("Skeleton", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Ravener", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Undead", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Zombie", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void SyncAllFriendlyUndeadUnits()
        {
            // Prune dead/gone entries first
            if (UndeadPartyModsApplied.Count > 0)
            {
                StaleUnitsBuffer.Clear();
                foreach (var u in UndeadPartyModsApplied.Keys)
                {
                    if (u == null || !u.IsInGame || u.Descriptor == null || u.Descriptor.State.IsDead)
                        StaleUnitsBuffer.Add(u);
                }
                for (int i = 0; i < StaleUnitsBuffer.Count; i++)
                    UndeadPartyModsApplied.Remove(StaleUnitsBuffer[i]);
            }

            var units = Game.Instance?.State?.Units;
            if (units == null) return;
            foreach (var u in units)
            {
                if (u != null && u.IsPlayerFaction && u.Descriptor != null && !u.Descriptor.State.IsDead && IsUndeadUnit(u))
                    SyncUndeadUnitBonuses(u);
            }
        }

        private static void SyncUndeadUnitBonuses(UnitEntityData unit)
        {
            if (unit?.Descriptor == null || !unit.IsPlayerFaction || !IsUndeadUnit(unit))
                return;

            var auras = EnsurePartyAuras();
            int ukLordActive = auras.HasAnyUndeadKing4pc ? 1 : 0;
            int amuletLv = auras.MaxUndeadSummonAmuletLv;
            int isEmpoweredRavener = 0;

            if (UndeadKingRavenerByCaster.Count > 0)
            {
                foreach (var rav in UndeadKingRavenerByCaster.Values)
                {
                    if (ReferenceEquals(rav, unit))
                    {
                        isEmpoweredRavener = 1;
                        break;
                    }
                }
            }

            bool isSummon = IsFriendlySummon(unit);
            int summonBonusLv = isSummon ? amuletLv : 0;
            int sig = ukLordActive * 10000 + summonBonusLv * 10 + isEmpoweredRavener;

            if (UndeadPartyModsApplied.TryGetValue(unit, out var existing))
            {
                if (existing.sig == sig)
                    return;
                for (int i = 0; i < existing.mods.Count; i++)
                    try { existing.mods[i].Stat.RemoveModifier(existing.mods[i].Mod); } catch { }
                UndeadPartyModsApplied.Remove(unit);
            }
            if (sig == 0)
                return;

            var added = new List<TrackedModifier>(12);
            AddTrackedStat(added, unit.Stats.Strength, ukLordActive > 0 ? 6 : 0, ModifierDescriptor.Profane, "UndeadLord");
            AddTrackedStat(added, unit.Stats.Dexterity, ukLordActive > 0 ? 6 : 0, ModifierDescriptor.Profane, "UndeadLord");
            AddTrackedStat(added, unit.Stats.Constitution, ukLordActive > 0 ? 6 : 0, ModifierDescriptor.Profane, "UndeadLord");
            AddTrackedStat(added, unit.Stats.Intelligence, ukLordActive > 0 ? 6 : 0, ModifierDescriptor.Profane, "UndeadLord");
            AddTrackedStat(added, unit.Stats.Wisdom, ukLordActive > 0 ? 6 : 0, ModifierDescriptor.Profane, "UndeadLord");
            AddTrackedStat(added, unit.Stats.Charisma, ukLordActive > 0 ? 6 : 0, ModifierDescriptor.Profane, "UndeadLord");

            if (summonBonusLv > 0)
            {
                int hpBonus = 30 + summonBonusLv * 2;
                AddTrackedStat(added, unit.Stats.HitPoints, hpBonus, ModifierDescriptor.UntypedStackable, "UndeadLord");
                AddTrackedStat(added, unit.Stats.AdditionalAttackBonus, 4, ModifierDescriptor.Profane, "UndeadLord");
                AddTrackedStat(added, unit.Stats.AdditionalDamage, 4, ModifierDescriptor.Profane, "UndeadLord");
            }
            if (isEmpoweredRavener > 0)
            {
                AddTrackedStat(added, unit.Stats.Strength, 6, ModifierDescriptor.UntypedStackable, "UndeadLord");
                AddTrackedStat(added, unit.Stats.Dexterity, 6, ModifierDescriptor.UntypedStackable, "UndeadLord");
                AddTrackedStat(added, unit.Stats.Charisma, 6, ModifierDescriptor.UntypedStackable, "UndeadLord");
                AddTrackedStat(added, unit.Stats.AC, 6, ModifierDescriptor.UntypedStackable, "UndeadLord");
            }
            UndeadPartyModsApplied[unit] = (sig, added);
        }

        private static void AddTrackedStat(List<TrackedModifier> list, ModifiableValue s, int val, ModifierDescriptor desc, string tag)
        {
            if (val <= 0 || s == null)
                return;
            var m = s.AddModifier(val, desc);
            list.Add(new TrackedModifier { Stat = s, Mod = m, Tag = tag });
        }

        private static void TrySummonUndeadKingRavener(UnitEntityData caster, MechanicDef uk4)
        {
            if (caster == null || uk4 == null)
                return;
            if (UndeadKingRavenerByCaster.TryGetValue(caster, out var existing)
                && existing != null && existing.IsInGame && !existing.Descriptor.State.IsDead)
                return;

            var ravBpGuid = uk4.GuidField("ravener_bp");
            if (ravBpGuid == BlueprintGuid.Empty)
                return;
            var ravBp = ResourcesLibrary.TryGetBlueprint<BlueprintUnit>(ravBpGuid);
            if (ravBp == null)
                return;

            try
            {
                int cl = Math.Max(10, caster.Descriptor.Progression.CharacterLevel);
                var rule = new RuleSummonUnit(caster, ravBp, caster.Position, new Rounds(10), cl);
                Rulebook.Trigger(rule);
                if (rule.SummonedUnit != null)
                {
                    UndeadKingRavenerByCaster[caster] = rule.SummonedUnit;
                    SyncUndeadUnitBonuses(rule.SummonedUnit);
                }
            }
            catch (Exception e)
            {
                _entry?.Logger?.Warning("UndeadKing ravener summon failed: " + e.Message);
            }
        }

        private static void SyncAllFriendlySummons()
        {
            if (SummonModsApplied.Count > 0)
            {
                StaleUnitsBuffer.Clear();
                foreach (var u in SummonModsApplied.Keys)
                {
                    if (u == null || !u.IsInGame || u.Descriptor == null || u.Descriptor.State.IsDead)
                        StaleUnitsBuffer.Add(u);
                }
                for (int i = 0; i < StaleUnitsBuffer.Count; i++)
                    SummonModsApplied.Remove(StaleUnitsBuffer[i]);
            }

            var units = Game.Instance?.State?.Units;
            if (units == null) return;
            foreach (var u in units)
            {
                if (u != null && u.Descriptor != null && !u.Descriptor.State.IsDead && IsFriendlySummon(u))
                    SyncUnitOrSummon(u);
            }
        }

        private static void SyncUnitOrSummon(UnitEntityData unit)
        {
            if (unit == null || !IsFriendlySummon(unit))
                return;
            var summonPart = unit.Descriptor.Get<UnitPartSummonedMonster>();
            UnitEntityData summoner = summonPart != null ? (UnitEntityData)summonPart.Summoner : null;
            MechanicDef bestSummon = null;
            if (summoner != null)
                bestSummon = GetBestActiveMech(summoner, "summon_aura_buff");
            if (bestSummon == null)
                bestSummon = EnsurePartyAuras().BestPartySummonAura;

            int desiredBonus = bestSummon?.Int("bonus", 0) ?? 0;
            int desiredStrCon = bestSummon?.Int("str_con", 0) ?? 0;
            int signature = desiredBonus * 100 + desiredStrCon;
            if (SummonModsApplied.TryGetValue(unit, out var existing))
            {
                if (existing.bonus == signature)
                    return;
                for (int i = 0; i < existing.mods.Count; i++)
                    try { existing.mods[i].Stat.RemoveModifier(existing.mods[i].Mod); } catch { }
                SummonModsApplied.Remove(unit);
            }
            if (signature == 0)
                return;

            var added = new List<TrackedModifier>(4);
            AddTrackedStat(added, unit.Stats.AdditionalAttackBonus, desiredBonus, ModifierDescriptor.UntypedStackable, "SummonAura");
            AddTrackedStat(added, unit.Stats.AC, desiredBonus, ModifierDescriptor.UntypedStackable, "SummonAura");
            AddTrackedStat(added, unit.Stats.Strength, desiredStrCon, ModifierDescriptor.UntypedStackable, "SummonAura");
            AddTrackedStat(added, unit.Stats.Constitution, desiredStrCon, ModifierDescriptor.UntypedStackable, "SummonAura");
            SummonModsApplied[unit] = (signature, added);
        }

        // ------------------------- Weapon & Combat Rules -------------------------

        public void OnEventAboutToTrigger(RuleCalculateAttacksCount evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;
            var attacker = evt.Initiator;
            var pm = GetBestActiveMech(attacker, "pirate_r1_extra_atk");
            if (pm != null && IsFirstRound(attacker))
            {
                var mh = attacker.Body?.PrimaryHand?.MaybeWeapon;
                if (WeaponMatches(mh, pm))
                    evt.Result.PrimaryHand.AdditionalAttacks += 1;
            }
        }

        public void OnEventDidTrigger(RuleCalculateAttacksCount evt) { }

        private static bool IsUnitHasted(UnitEntityData u)
        {
            if (u?.Buffs == null) return false;
            foreach (var b in u.Buffs.Enumerable)
                if (b.Blueprint?.name?.IndexOf("Haste", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        public void OnEventAboutToTrigger(RuleCalculateAttackBonus evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || !evt.Initiator.IsPlayerFaction)
                return;
            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.Weapon;

            // #6 Arachne T2-T5: +2 attack vs slowed, entangled or stat-penalized target
            if (HasActiveKind(atk, "arachne_debuff_atk_2"))
            {
                var am = GetBestActiveMech(atk, "arachne_debuff_atk_2");
                if (am != null && WeaponMatches(wpn, am) && HasSlowOrDebuff(dst, atk))
                    evt.AddModifier(2, GetUnitFact(atk, am.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }

            // #16 Griffin Mark +2 atk vs marked
            var gm = GetBestActiveMech(atk, "griffin_mark");
            if (gm != null && gm.Int("bonus_atk") > 0 && WeaponMatches(wpn, gm))
            {
                var markBp = GetBuffBp(gm.BuffGuid);
                if (markBp != null && dst.Buffs.GetBuff(markBp) != null)
                    evt.AddModifier(gm.Int("bonus_atk"), GetUnitFact(atk, gm.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }

            // #17 Wolf Flank (max bonus_atk from matching active wolf_flank mechs, avoiding duplicate +1 & +2 stacking)
            var wfList = GetActiveMechs(atk, "wolf_flank");
            if (wfList.Count > 0 && (evt.TargetIsFlanked || dst.CombatState.IsFlanked))
            {
                MechanicDef bestWf = null;
                foreach (var w in wfList)
                {
                    if (WeaponMatches(wpn, w) && (bestWf == null || w.Int("bonus_atk") > bestWf.Int("bonus_atk")))
                        bestWf = w;
                }
                if (bestWf != null && bestWf.Int("bonus_atk") > 0)
                    evt.AddModifier(bestWf.Int("bonus_atk"), GetUnitFact(atk, bestWf.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }

            // #13 Malathua Cleaver Combo (+2 atk starting from 2nd attack in same round)
            var clv = GetBestActiveMech(atk, "cleaver_combo");
            if (clv != null && WeaponMatches(wpn, clv))
            {
                CheckRoundRollover(atk);
                CleaverRoundHits.TryGetValue(atk, out int hits);
                if (hits >= 1)
                    evt.AddModifier(clv.Int("atk", 2), GetUnitFact(atk, clv.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }

            // #14 Pirate R1 +3 & Haste +2
            var pr1 = GetBestActiveMech(atk, "pirate_r1_atk_3");
            if (pr1 != null && WeaponMatches(wpn, pr1) && IsFirstRound(atk))
                evt.AddModifier(3, GetUnitFact(atk, pr1.FeatureGuid), ModifierDescriptor.UntypedStackable);

            var ph = GetBestActiveMech(atk, "pirate_haste_strip_2");
            if (ph != null && WeaponMatches(wpn, ph) && (IsUnitHasted(atk) || IsFirstRound(atk)))
                evt.AddModifier(2, GetUnitFact(atk, ph.FeatureGuid), ModifierDescriptor.UntypedStackable);

            // #22 Nemesis mark (+1 vs recent attacker of self or 15ft ally)
            var nm = GetBestActiveMech(atk, "nemesis_ally_mark");
            if (nm != null && WeaponMatches(wpn, nm))
            {
                if (NemesisAttackers.TryGetValue(atk, out var map) && map.TryGetValue(dst, out int r) && CurrentRound(atk) - r <= 1)
                    evt.AddModifier(1, GetUnitFact(atk, nm.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }

        public void OnEventDidTrigger(RuleCalculateAttackBonus evt) { }

        private static bool HasSlowOrDebuff(UnitEntityData dst, UnitEntityData atk)
        {
            if (dst?.Descriptor?.State == null) return false;
            if (dst.Descriptor.State.HasCondition(UnitCondition.Slowed) || dst.Descriptor.State.HasCondition(UnitCondition.Entangled))
                return true;
            var arach = GetBestActiveMech(atk, "apply_buff_on_hit");
            if (arach != null && arach.Slug == "arachne")
            {
                var bp = GetBuffBp(arach.BuffGuid);
                if (bp != null && dst.Buffs.GetBuff(bp) != null)
                    return true;
            }
            if (dst.Stats.Dexterity.Bonus < dst.Stats.Dexterity.BaseValue / 2 - 5)
                return true;
            foreach (var b in dst.Buffs.Enumerable)
            {
                if (b?.Blueprint?.name != null && b.Blueprint.name.IndexOf("Slow", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public void OnEventAboutToTrigger(RuleAttackWithWeapon evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Weapon == null || !evt.Initiator.IsPlayerFaction)
                return;
            var atk = evt.Initiator;
            var wpn = evt.Weapon;

            // #13 Cleaver combo count track (per attack launched)
            var clv = GetBestActiveMech(atk, "cleaver_combo");
            if (clv != null && WeaponMatches(wpn, clv))
            {
                CheckRoundRollover(atk);
                CleaverRoundHits.TryGetValue(atk, out int hits);
                CleaverRoundHits[atk] = hits + 1;
            }

            // #16 Griffin T5: AoO uses melee Touch AC
            if (evt.IsAttackOfOpportunity)
            {
                var ga = GetBestActiveMech(atk, "griffin_aoo_touch_trip");
                if (ga != null && WeaponMatches(wpn, ga))
                {
                    evt.ReplaceAttackType = true;
                    evt.AttackTypeReplacement = AttackType.Touch;
                }
            }

            // #5 Shadow Axe / #9 Perfect Silksword / #32 Dwarven Crossbow touch buff
            var tb = GetBestActiveMech(atk, "touch_attack_buff");
            if (tb != null && WeaponMatches(wpn, tb))
            {
                var bp = GetBuffBp(tb.BuffGuid);
                if (bp != null && atk.Buffs.GetBuff(bp) != null)
                {
                    evt.ReplaceAttackType = true;
                    evt.AttackTypeReplacement = AttackType.Touch;
                }
            }
            var sa = GetBestActiveMech(atk, "shadow_axe_crit_invis_touch");
            if (sa != null && WeaponMatches(wpn, sa))
            {
                var tbp = GetBuffBp(sa.GuidField("touch_buff"));
                if (tbp != null && atk.Buffs.GetBuff(tbp) != null)
                {
                    evt.ReplaceAttackType = true;
                    evt.AttackTypeReplacement = AttackType.Touch;
                }
            }

            // #10 Assassin Blade: first sneak attack per round targets Touch AC
            var ap = GetBestActiveMech(atk, "assassin_pierce_imm");
            if (ap != null && WeaponMatches(wpn, ap) && (evt.Target.CombatState.IsFlanked || IsTargetDisabledOrDebuffed(evt.Target)))
            {
                if (ConsumePerRoundFlag(atk, "assassin_touch_used"))
                {
                    evt.ReplaceAttackType = true;
                    evt.AttackTypeReplacement = AttackType.Touch;
                }
            }

            // #10 Assassin Blade T5 opener auto crit
            var aac = GetBestActiveMech(atk, "assassin_auto_crit_opener");
            if (aac != null && WeaponMatches(wpn, aac))
            {
                bool stealthOrOpener = (IsFirstRound(atk) && ConsumePerRoundFlag(atk, "assassin_r1_crit"))
                    || atk.Descriptor.State.HasCondition(UnitCondition.Invisible);
                if (stealthOrOpener)
                {
                    evt.AutoCriticalThreat = true;
                    evt.AutoCriticalConfirmation = true;
                }
            }
        }

        public void OnEventDidTrigger(RuleAttackWithWeapon evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || evt.Weapon == null || !evt.Initiator.IsPlayerFaction)
                return;
            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.Weapon;
            var roll = evt.AttackRoll;

            // Consume Shadow Axe one-shot touch buff
            if (roll != null && !_inExtraAttack)
            {
                var sa = GetBestActiveMech(atk, "shadow_axe_crit_invis_touch");
                if (sa != null && WeaponMatches(wpn, sa))
                {
                    var tbp = GetBuffBp(sa.GuidField("touch_buff"));
                    if (tbp != null && atk.Buffs.GetBuff(tbp) != null)
                        GameHelper.RemoveBuff(atk, tbp);
                }
            }

            if (roll != null && roll.IsHit)
            {
                // #2 Blade of Binding T5: extra attack after charge
                if (evt.IsCharge && !_inExtraAttack)
                {
                    var ce = GetBestActiveMech(atk, "charge_extra_attack");
                    if (ce != null && WeaponMatches(wpn, ce) && ConsumePerRoundFlag(atk, "charge_extra_used"))
                        TriggerFreeExtraAttack(atk, dst, wpn);
                }

                // #17 Wolf Flank T5: confirmed crit triggers immediate bonus attack
                if (roll.IsCriticalConfirmed && !_inExtraAttack)
                {
                    var wf5 = GetBestActiveMech(atk, "wolf_flank_5");
                    if (wf5 != null && wf5.Bool("crit_bite") && WeaponMatches(wpn, wf5) && ConsumePerRoundFlag(atk, "wolf_crit_bite"))
                        TriggerFreeExtraAttack(atk, dst, wpn);
                }
            }
        }

        private static bool IsTargetDisabledOrDebuffed(UnitEntityData dst)
        {
            if (dst?.Descriptor?.State == null) return false;
            return dst.Descriptor.State.HasCondition(UnitCondition.CantAct)
                || dst.Descriptor.State.HasCondition(UnitCondition.Stunned)
                || dst.Descriptor.State.HasCondition(UnitCondition.Blindness)
                || dst.Descriptor.State.HasCondition(UnitCondition.Paralyzed)
                || dst.Descriptor.State.HasCondition(UnitCondition.Slowed)
                || dst.Descriptor.State.HasCondition(UnitCondition.Staggered)
                || dst.Descriptor.State.HasCondition(UnitCondition.Entangled);
        }

        public void OnEventAboutToTrigger(RuleCalculateAC evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            // #4 Edge of Chaos: unbalance buff forces flat-footed
            if (EnsurePartyAuras().HasAnyChaosUnbalance && _data != null && _data.MechanicsByKind.TryGetValue("chaos_unbalance", out var chaosList))
            {
                for (int i = 0; i < chaosList.Count; i++)
                {
                    var bp = GetBuffBp(chaosList[i].BuffGuid);
                    if (bp != null && evt.Target.Buffs.GetBuff(bp) != null)
                    {
                        evt.ForceFlatFooted = true;
                        break;
                    }
                }
            }

            if (!evt.Initiator.IsPlayerFaction)
                return;

            // #32 Dwarven Crossbow: ignore up to 5 armor & shield AC on non-touch attacks
            if (!evt.AttackType.IsTouch())
            {
                var dw = GetBestActiveMech(evt.Initiator, "dwarven_ignore_armor_5");
                if (dw != null)
                {
                    int armorShield = 0;
                    foreach (var m in evt.Target.Stats.AC.Modifiers)
                    {
                        if (m.ModDescriptor == ModifierDescriptor.Armor || m.ModDescriptor == ModifierDescriptor.ArmorEnhancement
                            || m.ModDescriptor == ModifierDescriptor.ArmorFocus || m.ModDescriptor == ModifierDescriptor.Shield
                            || m.ModDescriptor == ModifierDescriptor.ShieldEnhancement)
                            armorShield += m.ModValue;
                    }
                    int ignore = Math.Min(dw.Int("ignore_ac", 5), Math.Max(0, armorShield));
                    if (ignore > 0)
                        evt.AddModifier(-ignore, GetUnitFact(evt.Initiator, dw.FeatureGuid), ModifierDescriptor.UntypedStackable);
                }
            }

            // Cloak of Darkness (N14): while invisible, concealed, or in combat round 1, resolve against flat-footed AC
            if (HasActiveKind(evt.Initiator, "attack_target_flatfooted_conceal"))
            {
                var atk = evt.Initiator;
                bool r1 = IsFirstRound(atk);
                bool invis = atk.Descriptor.State.HasCondition(UnitCondition.Invisible);
                if (!invis)
                {
                    foreach (var b in atk.Buffs.Enumerable)
                    {
                        if (b?.Blueprint?.name != null && b.Blueprint.name.IndexOf("Invisibility", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            invis = true;
                            break;
                        }
                    }
                }
                var conc = atk.Descriptor.Get<UnitPartConcealment>();
                bool concealed = conc != null && !conc.Disable
                    && UnitPartConcealment.Calculate(evt.Target, atk, true) != Concealment.None;
                if (r1 || invis || concealed)
                    evt.ForceFlatFooted = true;
            }
        }

        public void OnEventDidTrigger(RuleCalculateAC evt) { }

        public void OnEventAboutToTrigger(RuleAttackRoll evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || !evt.Initiator.IsPlayerFaction)
                return;

            // #10 Assassin Blade: 50% pierce sneak/crit immunity
            var ap = GetBestActiveMech(evt.Initiator, "assassin_pierce_imm");
            if (ap != null && WeaponMatches(evt.Weapon, ap))
            {
                if (UnityEngine.Random.value < 0.5f)
                {
                    evt.ImmuneToSneakAttack = false;
                    evt.ImmuneToCriticalHit = false;
                }
            }
        }

        public void OnEventDidTrigger(RuleAttackRoll evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;
            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.Weapon;

            // 0.1.14c: Dynasty melee III-V miss-sunder (-2/-3/-4 AC for 2 rounds even when the swing misses)
            if (!evt.IsHit && atk.IsPlayerFaction && atk.IsEnemy(dst) && wpn != null && evt.AttackType.IsMelee())
            {
                var ms = GetBestActiveMech(atk, "melee_miss_sunder");
                if (ms != null && WeaponMatches(wpn, ms) && ms.BuffGuid != BlueprintGuid.Empty)
                    ApplyTimedBuff(dst, atk, ms.BuffGuid, ms.Int("rounds", 2));
            }

            // Track attackers on self / allies for Nemesis #22 & Griffin Mark #16 & Iron Feather #18
            if (evt.AttackType.IsMelee())
            {
                // #16 Griffin Mark on melee attackers against bearer (hit or miss)
                var gm = GetBestActiveMech(dst, "griffin_mark");
                if (gm != null)
                    ApplyTimedBuff(atk, dst, gm.BuffGuid, gm.Int("rounds", 3));

                // #16 Griffin Counter: 1/round free counter slash when first melee-attacked
                if (!_inExtraAttack && evt.RuleAttackWithWeapon?.IsAttackOfOpportunity != true)
                {
                    var gc = GetBestActiveMech(dst, "griffin_counter");
                    if (gc != null && ConsumePerRoundFlag(dst, "griffin_counter_slash"))
                    {
                        var mainWpn = dst.Body?.PrimaryHand?.MaybeWeapon;
                        if (WeaponMatches(mainWpn, gc))
                            TriggerFreeExtraAttack(dst, atk, mainWpn);
                    }
                }

                // #18 Iron Feather: stun attacker on attack & T4+ parry counter
                if (evt.IsHit)
                {
                    var ifs = GetBestActiveMech(dst, "iron_feather_stun");
                    if (ifs != null)
                        ApplyTimedBuff(atk, dst, ifs.BuffGuid, ifs.Int("rounds", 1));
                }
                if (!_inExtraAttack && !evt.IsHit)
                {
                    var ifp = GetBestActiveMech(dst, "iron_feather_parry");
                    if (ifp != null && ConsumePerRoundFlag(dst, "iron_feather_parry"))
                    {
                        var mainWpn = dst.Body?.PrimaryHand?.MaybeWeapon;
                        if (WeaponMatches(mainWpn, ifp))
                            TriggerFreeExtraAttack(dst, atk, mainWpn);
                    }
                }
            }

            // #22 Nemesis: record recent enemy attacks on party allies (short-circuited when nobody wears Nemesis)
            if (dst.IsPlayerFaction && atk.IsEnemy(dst) && EnsurePartyAuras().HasAnyNemesis)
            {
                foreach (var ally in GameHelper.GetTargetsAround(dst.Position, 32.Feet().Meters, false, false))
                {
                    if (!ally.IsPlayerFaction || ally.Descriptor.State.IsDead) continue;
                    bool within15 = ally.DistanceTo(dst.Position) <= 16.Feet().Meters;
                    if (within15 && HasActiveKind(ally, "nemesis_ally_mark"))
                    {
                        if (!NemesisAttackers.TryGetValue(ally, out var map))
                            NemesisAttackers[ally] = map = new Dictionary<UnitEntityData, int>();
                        map[atk] = CurrentRound(ally);
                    }
                    var fury = GetBestActiveMech(ally, "nemesis_fury");
                    if (fury != null)
                    {
                        ApplyOrStackBuff(ally, ally, fury.BuffGuid, fury.Int("max_ranks", 4), fury.Int("rounds", 4));
                        if (fury.Bool("retaliate_arc") && !_inExtraDamage && evt.AttackType.IsMelee())
                        {
                            _inExtraDamage = true;
                            try
                            {
                                var ed = new EnergyDamage(new DiceFormula(2, DiceType.D6), 0, DamageEnergyType.Electricity)
                                {
                                    IgnoreReduction = true,
                                    IgnoreImmunities = true,
                                };
                                Rulebook.Trigger(new RuleDealDamage(ally, atk, ed));
                            }
                            finally { _inExtraDamage = false; }
                        }
                    }
                }
            }

            if (!evt.IsHit || wpn == null || !atk.IsPlayerFaction)
                return;

            // #14 Pirate Haste strip -2 Dodge AC on hit
            var ph = GetBestActiveMech(atk, "pirate_haste_strip_2");
            if (ph != null && WeaponMatches(wpn, ph) && (IsUnitHasted(atk) || IsFirstRound(atk)))
            {
                if (!HasteStripTargets.ContainsKey(dst))
                {
                    HasteStripTargets[dst] = 1;
                    var mod = dst.Stats.AC.AddModifier(-2, ModifierDescriptor.Dodge);
                    RecordTrackedMod(dst, dst.Stats.AC, mod, "PirateStrip", new Rounds(2).Seconds);
                }
            }

            // #16 Griffin Counter: AoO sunder + T4+ AoO ally followup
            if (evt.RuleAttackWithWeapon?.IsAttackOfOpportunity == true)
            {
                var gc = GetBestActiveMech(atk, "griffin_counter");
                if (gc != null && WeaponMatches(wpn, gc))
                {
                    ApplyOrStackBuff(dst, atk, gc.GuidField("sunder_buff"), 2, gc.Int("rounds", 2));
                    if (gc.Bool("ally_aoo_followup") && !_inExtraAttack)
                    {
                        _inExtraAttack = true;
                        try
                        {
                            foreach (var ally in GameHelper.GetTargetsAround(dst.Position, 15.Feet().Meters, false, false))
                            {
                                if (ally != atk && atk.IsAlly(ally) && !ally.Descriptor.State.IsDead && ally.CombatState.IsEngage(dst))
                                {
                                    if (ally.CombatState.AttackOfOpportunity(dst))
                                        break;
                                }
                            }
                        }
                        finally { _inExtraAttack = false; }
                    }
                }

                // #16 Griffin T5: AoO hit grants free non-spending Trip attempt
                var ga = GetBestActiveMech(atk, "griffin_aoo_touch_trip");
                if (ga != null && WeaponMatches(wpn, ga) && !dst.Descriptor.State.Prone.Active)
                    Rulebook.Trigger(new RuleCombatManeuver(atk, dst, CombatManeuver.Trip));
            }

            // #9 Perfect Silksword T5: extend touch_attack_buff on crit
            if (evt.IsCriticalConfirmed)
            {
                var tb = GetBestActiveMech(atk, "touch_attack_buff");
                if (tb != null && tb.Bool("extend_on_crit") && WeaponMatches(wpn, tb))
                {
                    var bp = GetBuffBp(tb.BuffGuid);
                    if (bp != null && atk.Buffs.GetBuff(bp) != null)
                        ApplyTimedBuff(atk, atk, tb.BuffGuid, tb.Int("rounds", 3));
                }

                // #17 Wolf Flank T3+: crit attempts Trip using weapon total AB
                MechanicDef wf3 = null;
                var wfAll = GetActiveMechs(atk, "wolf_flank");
                for (int i = 0; i < wfAll.Count; i++)
                {
                    if (wfAll[i].Bool("trip") && WeaponMatches(wpn, wfAll[i]))
                    {
                        wf3 = wfAll[i];
                        break;
                    }
                }
                if (wf3 != null && !dst.Descriptor.State.Prone.Active)
                {
                    int ab = evt.AttackBonusRule?.Result ?? atk.Stats.BaseAttackBonus;
                    Rulebook.Trigger(new RuleCombatManeuver(atk, dst, CombatManeuver.Trip) { OverrideBonus = ab });
                }

                // #6 Arachne crit effects: Web (DC 26), Slow (DC 28 + 2d4 Dex/Str), Paralyze/Staggered
                var aw = GetBestActiveMech(atk, "arachne_crit_web");
                if (aw != null && WeaponMatches(wpn, aw))
                {
                    var save = Rulebook.Trigger(new RuleSavingThrow(dst, SavingThrowType.Reflex, aw.Int("dc", 26)));
                    if (!save.Success) ApplyTimedBuff(dst, atk, aw.GuidField("entangle"), 3);
                }
                var aslow = GetBestActiveMech(atk, "arachne_crit_slow_28");
                if (aslow != null && WeaponMatches(wpn, aslow))
                {
                    var save = Rulebook.Trigger(new RuleSavingThrow(dst, SavingThrowType.Fortitude, aslow.Int("dc", 28)));
                    if (!save.Success)
                    {
                        ApplyTimedBuff(dst, atk, aslow.GuidField("slow_buff"), 3);
                        Rulebook.Trigger(new RuleDealStatDamage(atk, dst, StatType.Dexterity, new DiceFormula(2, DiceType.D4), 0));
                        Rulebook.Trigger(new RuleDealStatDamage(atk, dst, StatType.Strength, new DiceFormula(2, DiceType.D4), 0));
                    }
                }
                var apara = GetBestActiveMech(atk, "arachne_crit_paralyze");
                if (apara != null && WeaponMatches(wpn, apara))
                {
                    if (dst.Descriptor.State.HasConditionImmunity(UnitCondition.Paralyzed) || dst.Descriptor.State.HasConditionImmunity(UnitCondition.Stunned))
                        ApplyTimedBuff(dst, atk, apara.GuidField("stag_buff"), 3);
                    else
                        ApplyTimedBuff(dst, atk, apara.GuidField("para_buff"), 1);
                }
            }
        }

        // ------------------------- Damage Pipeline -------------------------

        private static void AddForceDmg(RulePrepareDamage evt, int dice, DiceType dt = DiceType.D6)
            => evt.Add(new ForceDamage(new ModifiableDiceFormula(new DiceFormula(dice, dt)), 0));

        private static void AddDirectDmg(RulePrepareDamage evt, int dice, DiceType dt = DiceType.D6)
            => evt.Add(new DirectDamage(new DiceFormula(dice, dt), 0));

        private static void AddEnergyDmg(RulePrepareDamage evt, int dice, DiceType dt, DamageEnergyType eType, bool igRes, bool igImm)
            => evt.Add(new EnergyDamage(new DiceFormula(dice, dt), 0, eType) { IgnoreReduction = igRes, IgnoreImmunities = igImm });

        private static void AddSlashingDmg(RulePrepareDamage evt, int dice, DiceType dt = DiceType.D6)
            => evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(dice, dt)), 0, PhysicalDamageForm.Slashing));

        public void OnEventAboutToTrigger(RulePrepareDamage evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            var roll = evt.ParentRule?.AttackRoll;
            var wpn = roll?.WeaponStats?.Weapon ?? roll?.RuleAttackWithWeapon?.Weapon;

            // Summon Cold Iron material (O(1) party aura check)
            if (atk.IsPlayerFaction && EnsurePartyAuras().HasAnySummonColdIron && IsFriendlySummon(atk))
            {
                foreach (var d in evt.DamageBundle)
                    if (d is PhysicalDamage pd) pd.AddMaterial(PhysicalDamageMaterial.ColdIron);
            }

            // Spell damage triggers (before weapon guard)
            var srcAbil = evt.ParentRule?.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
            if (!_inExtraDamage && srcAbil != null && srcAbil.Type == AbilityType.Spell && atk.IsPlayerFaction)
            {
                // Per-die school bonus (N06 Ring of the Unrepentant & Cursed Armor 4pc Staff: Necromancy +2 Unholy per die)
                var dieMechs = GetActiveMechs(atk, "school_die_bonus");
                if (dieMechs.Count > 0)
                {
                    int bonusPerDie = 0;
                    for (int i = 0; i < dieMechs.Count; i++)
                    {
                        var dm = dieMechs[i];
                        if (dm.HasParsedSchool && srcAbil.School == dm.ParsedSchool)
                            bonusPerDie += dm.Int("bonus", 2);
                    }
                    if (bonusPerDie > 0)
                    {
                        int totalDice = 0;
                        foreach (var bd in evt.DamageBundle)
                            totalDice += bd.Dice.ModifiedValue.Rolls;
                        if (totalDice > 0)
                            evt.Add(new EnergyDamage(Kingmaker.RuleSystem.DiceFormula.Zero, totalDice * bonusPerDie, DamageEnergyType.Unholy));
                    }
                }

                // Grand Lich 4pc: Necromancy / Conjuration offensive spell deals +1d6/CL Unholy (uncapped) once per (context, target)
                if (srcAbil.School == SpellSchool.Necromancy || srcAbil.School == SpellSchool.Conjuration)
                {
                    var l4 = GetBestActiveMech(atk, "lich_4pc_spell_surge");
                    var ctx = evt.Reason?.Context;
                    if (l4 != null && ctx != null && atk.IsEnemy(dst) && Lich4pcSurgeTriggered.Add((ctx, dst)))
                    {
                        int cl = ctx.Params?.CasterLevel ?? atk.Descriptor.Progression.CharacterLevel;
                        if (cl <= 0) cl = atk.Descriptor.Progression.CharacterLevel;
                        int diceCount = Math.Max(1, cl * l4.Int("dice_per_cl", 1));
                        evt.Add(new EnergyDamage(new DiceFormula(diceCount, DiceType.D6), 0, DamageEnergyType.Unholy));
                    }
                }
            }

            if (wpn == null || roll == null || _inExtraDamage || !atk.IsPlayerFaction)
                return;

            // Cursed Armor 4pc Sword: melee attacks add 4d6 Unholy damage
            if (roll.AttackType.IsMelee())
            {
                var csw = GetBestActiveMech(atk, "cursed_sword_strike");
                if (csw != null)
                    AddEnergyDmg(evt, csw.Int("dice", 4), DiceType.D6, DamageEnergyType.Unholy, false, false);
            }

            // #4 Chaos T1-T5 1d4 Direct
            var hd = GetBestActiveMech(atk, "hit_direct_dice");
            if (hd != null && WeaponMatches(wpn, hd))
                AddDirectDmg(evt, hd.Int("dice", 1), (DiceType)hd.Int("sides", 4));

            // #11 Souldrinker T1 1d4 Neg
            var hn = GetBestActiveMech(atk, "hit_neg_dice");
            if (hn != null && WeaponMatches(wpn, hn))
                AddEnergyDmg(evt, hn.Int("dice", 1), (DiceType)hn.Int("sides", 4), DamageEnergyType.NegativeEnergy, false, false);

            // #10 Assassin sneak force bonus 3d6/5d6
            var sf = GetBestActiveMech(atk, "sneak_force_bonus");
            if (sf != null && WeaponMatches(wpn, sf) && (roll.IsSneakAttack || HasActiveKind(atk, "assassin_pierce_imm") && (dst.CombatState.IsFlanked || IsTargetDisabledOrDebuffed(dst))))
                AddForceDmg(evt, sf.Int("dice", 3));

            // #2 Blade of Binding T3-T5 charge or round-first 3d6 Force
            var bf = GetBestActiveMech(atk, "binding_first_force");
            if (bf != null && WeaponMatches(wpn, bf))
            {
                if (roll.RuleAttackWithWeapon?.IsCharge == true || ConsumePerRoundFlag(atk, "binding_first"))
                    AddForceDmg(evt, bf.Int("dice", 3));
            }

            // #8 Dragon Flame Tongue burn 2d6 + first-hit 4d6
            var fp = GetBestActiveMech(atk, "flame_pierce_damage");
            if (fp != null && WeaponMatches(wpn, fp) && fp.Int("burn_dice") > 0)
                AddEnergyDmg(evt, fp.Int("burn_dice"), DiceType.D6, DamageEnergyType.Fire, true, fp.Bool("ignore_imm"));

            var ff = GetBestActiveMech(atk, "flame_first_hit_4d6");
            if (ff != null && WeaponMatches(wpn, ff) && ConsumePerRoundFlag(atk, "flame_first_hit"))
                AddEnergyDmg(evt, 4, DiceType.D6, DamageEnergyType.Fire, true, fp != null && fp.Bool("ignore_imm"));

            // #13 Cleaver Combo 2d6 bludgeoning from 2nd hit
            var clv = GetBestActiveMech(atk, "cleaver_combo");
            if (clv != null && WeaponMatches(wpn, clv))
            {
                CleaverRoundHits.TryGetValue(atk, out int hits);
                if (hits >= 2)
                    evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(clv.Int("dice", 2), DiceType.D6)), 0, PhysicalDamageForm.Bludgeoning));
            }

            // #14 Pirate King opening 1d6 direct
            var po = GetBestActiveMech(atk, "pirate_opening_1d6");
            if (po != null && WeaponMatches(wpn, po) && ConsumePerRoundFlag(atk, "pirate_open_1d6"))
                AddDirectDmg(evt, 1);

            // #15 Kirin Cold Strike 2d6 / 4d6 / 6d6 ignore-imm cold
            var kc = GetBestActiveMech(atk, "kirin_cold_strike");
            if (kc != null && WeaponMatches(wpn, kc))
            {
                bool surge = roll.RuleAttackWithWeapon?.IsCharge == true || roll.RuleAttackWithWeapon?.IsAttackOfOpportunity == true;
                int dice = surge ? kc.Int("surge_dice", 4) : kc.Int("base_dice", 2);
                AddEnergyDmg(evt, dice, DiceType.D6, DamageEnergyType.Cold, true, true);
            }

            // #16 Griffin Mark +dice slashing + T5 inherit T4 +2d6 AoO slashing
            var gm = GetBestActiveMech(atk, "griffin_mark");
            if (gm != null && gm.Int("bonus_dice") > 0 && WeaponMatches(wpn, gm))
            {
                var bp = GetBuffBp(gm.BuffGuid);
                if (bp != null && dst.Buffs.GetBuff(bp) != null)
                    AddSlashingDmg(evt, gm.Int("bonus_dice"));
            }
            if (roll.RuleAttackWithWeapon?.IsAttackOfOpportunity == true)
            {
                var ga = GetBestActiveMech(atk, "griffin_aoo_touch_trip");
                if (ga != null && WeaponMatches(wpn, ga))
                    AddSlashingDmg(evt, 2);
            }

            // #17 Wolf first flank +2d6/+4d6 slashing & T5 team +2d6 slashing
            var wff = GetBestActiveMech(atk, "wolf_flank_first");
            if (wff != null && WeaponMatches(wpn, wff) && (dst.CombatState.IsFlanked || roll.AttackBonusRule?.TargetIsFlanked == true))
            {
                if (ConsumePerRoundFlag(atk, "wolf_first_dice"))
                    AddSlashingDmg(evt, wff.Int("dice", 2));
            }
            if (dst.CombatState.IsFlanked && EnsurePartyAuras().HasAnyWolfFlank5)
            {
                var party = Game.Instance?.Player?.PartyAndPets;
                if (party != null)
                {
                    for (int i = 0; i < party.Count; i++)
                    {
                        var ally = party[i];
                        var wf5 = GetBestActiveMech(ally, "wolf_flank_5");
                        if (wf5 != null && WeaponMatches(ally.Body?.PrimaryHand?.MaybeWeapon, wf5) && ally.CombatState.IsEngage(dst))
                        {
                            AddSlashingDmg(evt, wf5.Int("team_dice", 2));
                            break;
                        }
                    }
                }
            }

            // #22 Nemesis Fury extra lightning dice + T5 max-stack 6d6 burst & DC 32 stun
            var nf = GetBestActiveMech(atk, "nemesis_fury");
            if (nf != null && WeaponMatches(wpn, nf))
            {
                var fbp = GetBuffBp(nf.BuffGuid);
                var fbuff = fbp != null ? atk.Buffs.GetBuff(fbp) : null;
                if (fbuff != null)
                {
                    if (nf.Bool("finish_stun") && fbuff.Rank >= nf.Int("max_ranks", 5))
                    {
                        fbuff.Remove();
                        AddEnergyDmg(evt, 3, DiceType.D6, DamageEnergyType.Electricity, true, true);
                        AddForceDmg(evt, 3);
                        var save = Rulebook.Trigger(new RuleSavingThrow(dst, SavingThrowType.Fortitude, 32));
                        if (!save.Success)
                            ApplyTimedBuff(dst, atk, nf.GuidField("stun_buff"), 1);
                    }
                    else
                    {
                        int d4 = nf.Int("d4_per_stack", 0);
                        if (d4 > 0)
                            AddEnergyDmg(evt, fbuff.Rank * d4, DiceType.D4, DamageEnergyType.Electricity, true, true);
                        else if (nf.Bool("flat_max"))
                            AddEnergyDmg(evt, Math.Max(1, Math.Min(2, (fbuff.Rank + 1) / 2)), DiceType.D6, DamageEnergyType.Electricity, true, true);
                    }
                }
            }

            // #13 / #1 Physical double damage on crit or active Smite buff (non-stacking)
            bool didDoublePhys = false;
            var cb = GetBestActiveMech(atk, "consume_buff_double_phys");
            if (cb != null && WeaponMatches(wpn, cb))
            {
                var b = GetBuffBp(cb.BuffGuid);
                if (b != null && atk.Buffs.GetBuff(b) != null)
                {
                    GameHelper.RemoveBuff(atk, b);
                    didDoublePhys = true;
                }
            }
            if (!didDoublePhys && roll.IsCriticalConfirmed)
            {
                var cp = GetBestActiveMech(atk, "crit_smiting_phys");
                if (cp != null && WeaponMatches(wpn, cp))
                    didDoublePhys = true;
                else
                {
                    var cs = GetBestActiveMech(atk, "crit_smiting");
                    if (cs != null && WeaponMatches(wpn, cs))
                        didDoublePhys = true;
                }
            }
            if (didDoublePhys)
            {
                foreach (var d in evt.DamageBundle)
                    if (d is PhysicalDamage) d.BonusPercent += 100;
            }
        }

        public void OnEventDidTrigger(RulePrepareDamage evt) { }

        public void OnEventAboutToTrigger(RuleCalculateDamage evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            var auras = EnsurePartyAuras();

            // #9 Perfect Silksword T5: Reroll damage and take best
            if (atk.IsPlayerFaction)
            {
                var roll = evt.ParentRule?.AttackRoll;
                var wpn = roll?.WeaponStats?.Weapon ?? roll?.RuleAttackWithWeapon?.Weapon;
                var rr = GetBestActiveMech(atk, "reroll_damage_take_best");
                if (rr != null && (wpn == null || WeaponMatches(wpn, rr)))
                    evt.RerollAndTakeBest = true;
            }

            // Element penetration / Flame Mark / Urgash Scorch / Summon DR
            List<MechanicDef> halfList = null;
            var firePierce = atk.IsPlayerFaction ? GetBestActiveMech(atk, "flame_pierce_damage") : null;
            var piercers = atk.IsPlayerFaction ? GetActiveMechs(atk, "element_pierce_res") : EmptyMechList;
            var atkFm = atk.IsPlayerFaction ? GetBestActiveMech(atk, "flame_mark_3") : null;
            var flameMarkList = auras.HasAnyFlameMark && _data?.MechanicsByKind.TryGetValue("flame_mark_3", out var fmList) == true ? fmList : null;
            var urgList = auras.HasAnyUrgashScorch && _data?.MechanicsByKind.TryGetValue("urgash_scorch", out var uList) == true ? uList : null;
            bool checkSummonDr = dst.IsPlayerFaction && auras.HasAnySummonDr && IsFriendlySummon(dst);
            bool checkUndeadDr = dst.IsPlayerFaction && auras.HasAnyUndeadKing4pc && IsUndeadUnit(dst);

            foreach (var d in evt.DamageBundle)
            {
                // Summon physical DR 10/— on target if friendly summon has aura
                if (checkSummonDr && d is PhysicalDamage pd)
                    pd.ReductionBecauseResistance.Add(ModifierDescriptor.UntypedStackable, 10);

                // Undead King 4pc: Allied undead get DR 10/Good
                if (checkUndeadDr && d is PhysicalDamage pdUk && (pdUk.AlignmentsMask & DamageAlignment.Good) == 0)
                    pdUk.ReductionBecauseResistance.Add(ModifierDescriptor.UntypedStackable, 10);

                if (!(d is EnergyDamage ed))
                    continue;

                // Element pierce rules (pre-parsed element enum, zero Enum.TryParse)
                for (int i = 0; i < piercers.Count; i++)
                {
                    var ep = piercers[i];
                    if (!ep.HasParsedElement || ed.EnergyType != ep.ParsedElement)
                        continue;
                    if (ep.Bool("ignore_res"))
                        ed.IgnoreReduction = true;
                    if (ep.Bool("ignore_imm"))
                    {
                        ed.IgnoreImmunities = true;
                        ed.AddDecline(new DamageDecline(DamageDeclineType.None, GetUnitFact(atk, ep.FeatureGuid)) { AscendantElement = true });
                    }
                    else if (ep.Bool("imm_half"))
                    {
                        if (halfList == null) halfList = new List<MechanicDef>(2);
                        halfList.Add(ep);
                    }
                }

                if (ed.EnergyType == DamageEnergyType.Fire)
                {
                    int resPen = 0;
                    if (flameMarkList != null)
                    {
                        for (int i = 0; i < flameMarkList.Count; i++)
                        {
                            var bp = GetBuffBp(flameMarkList[i].BuffGuid);
                            var b = bp != null ? dst.Buffs.GetBuff(bp) : null;
                            if (b != null) resPen = Math.Max(resPen, b.Rank * 5);
                        }
                    }
                    if (atkFm != null && atkFm.Bool("pierce_base_15"))
                        resPen += 15;

                    if (urgList != null)
                    {
                        for (int i = 0; i < urgList.Count; i++)
                        {
                            var um = urgList[i];
                            var bp = GetBuffBp(um.BuffGuid);
                            if (bp != null && dst.Buffs.GetBuff(bp) != null)
                            {
                                resPen += 10;
                                if (um.Float("vuln") > 1.0f)
                                    ed.Vulnerability = Math.Max(ed.Vulnerability, um.Float("vuln"));
                                break;
                            }
                        }
                    }
                    if (resPen > 0)
                        ed.ReductionPenalty.Add(ModifierDescriptor.UntypedStackable, resPen);

                    if (firePierce != null)
                    {
                        ed.IgnoreReduction = true;
                        if (firePierce.Bool("ignore_imm"))
                        {
                            ed.IgnoreImmunities = true;
                            ed.AddDecline(new DamageDecline(DamageDeclineType.None, GetUnitFact(atk, firePierce.FeatureGuid)) { AscendantElement = true });
                        }
                        if (firePierce.Float("vuln") > 1.0f)
                            ed.Vulnerability = Math.Max(ed.Vulnerability, firePierce.Float("vuln"));
                    }
                }
            }

            if (halfList != null && halfList.Count > 0)
                PendingHalfColdImmunity[evt] = halfList;
        }

        public void OnEventDidTrigger(RuleCalculateDamage evt)
        {
            if (!Main.Enabled || evt?.Target == null || evt.ParentRule == null)
                return;

            // Tides T3/T4 50% Cold Immunity Penetration fallback
            if (PendingHalfColdImmunity.Count > 0 && PendingHalfColdImmunity.Remove(evt))
            {
                for (int i = 0; i < evt.CalculatedDamage.Count; i++)
                {
                    var dv = evt.CalculatedDamage[i];
                    if (dv.Source is EnergyDamage ed && ed.EnergyType == DamageEnergyType.Cold
                        && !ed.IgnoreImmunities && dv.ValueWithoutReduction == 0 && dv.RollAndBonusValue > 0)
                    {
                        int half = Math.Max(1, dv.RollAndBonusValue / 2);
                        evt.CalculatedDamage[i] = new DamageValue(dv.Source, half, dv.RollAndBonusValue, dv.RollResult, dv.TacticalCombatDRModifier);
                    }
                }
            }

            // Negative Energy Absorption (Heart of Darkness N08 & Lich Set 2pc: 50% per piece, up to 100%)
            var absorbMechs = GetActiveMechs(evt.Target, "neg_energy_absorb");
            if (absorbMechs.Count > 0 && evt.ParentRule != null && !evt.ParentRule.IsFake)
            {
                int absorbPct = 0;
                for (int i = 0; i < absorbMechs.Count; i++)
                    absorbPct += absorbMechs[i].Int("pct", 50);
                if (absorbPct > 100) absorbPct = 100;
                if (absorbPct > 0)
                {
                    int healAcc = 0;
                    for (int i = 0; i < evt.CalculatedDamage.Count; i++)
                    {
                        var dv = evt.CalculatedDamage[i];
                        if (dv.Source is EnergyDamage ed && ed.EnergyType == DamageEnergyType.NegativeEnergy
                            && !ed.IgnoreReduction && dv.FinalValue > 0)
                        {
                            int absorbed = Math.Max(1, dv.FinalValue * absorbPct / 100);
                            int rem = Math.Max(0, dv.FinalValue - absorbed);
                            evt.CalculatedDamage[i] = new DamageValue(dv.Source, rem, dv.RollAndBonusValue, dv.RollResult, dv.TacticalCombatDRModifier);
                            healAcc += absorbed;
                        }
                    }
                    if (healAcc > 0)
                        PendingNegAbsorbHeal[evt.ParentRule] = healAcc;
                }
            }

            // Predict total expected incoming damage vs effective HP to safely trigger lethal-prevention shields / guards
            var dst = evt.Target;
            if (!dst.IsPlayerFaction || dst.Descriptor.State.IsDead || evt.ParentRule.IsFake)
                return;

            int rawSum = 0;
            for (int i = 0; i < evt.CalculatedDamage.Count; i++)
                rawSum += evt.CalculatedDamage[i].FinalValue;

            if (rawSum <= 0)
                return;

            float diffMult = 1f;
            if (evt.Initiator != null && evt.Initiator.IsPlayersEnemy)
                diffMult = SettingsRoot.Difficulty.DamageToParty;
            int predictedDmg = (int)(rawSum * diffMult);
            int effHp = dst.HPLeft + (int)dst.Stats.TemporaryHitPoints;
            var auras = EnsurePartyAuras();

            // #20 Dirge Guard T3: <= 25% HP remaining or lethal -> 15 temp HP shield + clear fear/stagger (max 3/combat)
            if (auras.HasAnyDirgeGuard && effHp - predictedDmg <= Math.Max(0, (int)(dst.MaxHP * 0.25f)))
            {
                foreach (var ally in GameHelper.GetTargetsAround(dst.Position, 32.Feet().Meters, false, false))
                {
                    if (!ally.IsPlayerFaction || ally.Descriptor.State.IsDead) continue;
                    var dg = GetBestActiveMech(ally, "dirge_guard_t3");
                    if (dg == null || ally.DistanceTo(dst.Position) > dg.Int("radius", 30).Feet().Meters)
                        continue;
                    PerCombatCounts.TryGetValue((ally, "dirge_guard"), out int used);
                    if (used < dg.Int("max_per_combat", 3))
                    {
                        PerCombatCounts[(ally, "dirge_guard")] = used + 1;
                        GrantTempHp(dst, dg.Int("shield", 15), "DirgeGuard", 5);
                        dst.Descriptor.State.RemoveConditionAll(UnitCondition.Shaken);
                        dst.Descriptor.State.RemoveConditionAll(UnitCondition.Frightened);
                        dst.Descriptor.State.RemoveConditionAll(UnitCondition.Cowering);
                        dst.Descriptor.State.RemoveConditionAll(UnitCondition.Staggered);
                        dst.Descriptor.State.RemoveConditionAll(UnitCondition.Dazed);
                        break;
                    }
                }
            }

            effHp = dst.HPLeft + (int)dst.Stats.TemporaryHitPoints;
            if (predictedDmg < effHp)
                return;

            // 0. Grand Lich Set 6pc: Demi-Lich Last Stand (1/combat, 1-round UnitHealthGuard + 100 HP heal)
            // Apply guard_buff BEFORE RuleDealDamage applies difficulty multiplier & damage so 2.0x Unfair cannot bypass MinHPAfterDamage.
            var lls = GetBestActiveMech(dst, "lich_last_stand");
            if (lls != null)
            {
                var cdBp = GetBuffBp(lls.GuidField("cd_buff"));
                var guardBp = GetBuffBp(lls.GuidField("guard_buff"));
                bool onCd = cdBp != null && dst.Buffs.GetBuff(cdBp) != null;
                bool activeGuard = guardBp != null && dst.Buffs.GetBuff(guardBp) != null;
                if (!onCd && !activeGuard)
                {
                    ApplyTimedBuff(dst, dst, lls.GuidField("cd_buff"), 99);
                    ApplyTimedBuff(dst, dst, lls.GuidField("guard_buff"), lls.Int("rounds", 1));
                    evt.ParentRule.MinHPAfterDamage = dst.Damage + 1;
                    PendingLethalSaveRules.Add(evt.ParentRule);
                    PendingLethalAction[evt.ParentRule] = ("lich_last_stand", lls, dst);
                    return;
                }
            }

            // 1. Iron Feather T5 lethal reflect (1/combat)
            var ifr = GetBestActiveMech(dst, "iron_feather_reflect_lethal");
            if (ifr != null)
            {
                var cdBp = GetBuffBp(ifr.GuidField("cd_buff"));
                if (cdBp == null || dst.Buffs.GetBuff(cdBp) == null)
                {
                    evt.ParentRule.MinHPAfterDamage = dst.Damage + 1;
                    PendingLethalSaveRules.Add(evt.ParentRule);
                    PendingLethalAction[evt.ParentRule] = ("iron_feather_reflect_lethal", ifr, dst);
                    return;
                }
            }

            // 2. Rose Staff T5 death ward (1/combat)
            var rdw = GetBestActiveMech(dst, "rose_death_ward");
            if (rdw != null)
            {
                var cdBp = GetBuffBp(rdw.GuidField("cd_buff"));
                if (cdBp == null || dst.Buffs.GetBuff(cdBp) == null)
                {
                    evt.ParentRule.MinHPAfterDamage = dst.Damage + 1;
                    PendingLethalSaveRules.Add(evt.ParentRule);
                    PendingLethalAction[evt.ParentRule] = ("rose_death_ward", rdw, dst);
                    return;
                }
            }

            // 3. Angelic Alliance T4-T5 Breath of Life rescue (1/day)
            var bol = GetBestActiveMech(dst, "breath_of_life_rescue");
            if (bol != null)
            {
                DailyCounts.TryGetValue((dst, "bol_rescue"), out int used);
                if (used == 0)
                {
                    evt.ParentRule.MinHPAfterDamage = dst.Damage + 1;
                    PendingLethalSaveRules.Add(evt.ParentRule);
                    PendingLethalAction[evt.ParentRule] = ("breath_of_life_rescue", bol, dst);
                    return;
                }
            }

            // 4. Staff of Heaven T1 Celestial Save Ally (30ft radius, 1/combat)
            if (auras.HasAnyCelestialSave)
            {
                foreach (var ally in GameHelper.GetTargetsAround(dst.Position, 32.Feet().Meters, false, false))
                {
                    if (!ally.IsPlayerFaction || ally.Descriptor.State.IsDead) continue;
                    var cs = GetBestActiveMech(ally, "celestial_save_ally");
                    if (cs == null || ally.DistanceTo(dst.Position) > cs.Int("radius", 30).Feet().Meters) continue;
                    var cdBp = GetBuffBp(cs.GuidField("cd_buff"));
                    if (cdBp == null || ally.Buffs.GetBuff(cdBp) == null)
                    {
                        evt.ParentRule.MinHPAfterDamage = dst.Damage + 1;
                        PendingLethalSaveRules.Add(evt.ParentRule);
                        PendingLethalAction[evt.ParentRule] = ("celestial_save_ally", cs, ally);
                        return;
                    }
                }
            }
        }

        public void OnEventAboutToTrigger(RuleDealDamage evt) { }

        public void OnEventDidTrigger(RuleDealDamage evt)
        {
            if (!Main.Enabled || evt?.Target == null)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.AttackRoll?.WeaponStats?.Weapon ?? evt.AttackRoll?.RuleAttackWithWeapon?.Weapon;
            var srcAbil = evt.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;

            // Apply Negative Energy Absorption healing
            if (PendingNegAbsorbHeal.TryGetValue(evt, out int negHeal))
            {
                PendingNegAbsorbHeal.Remove(evt);
                if (negHeal > 0 && !dst.Descriptor.State.IsDead)
                    GameHelper.HealDamage(dst, dst, negHeal, null);
            }

            // Execute post-damage lethal rescues
            if (PendingLethalSaveRules.Remove(evt) && PendingLethalAction.TryGetValue(evt, out var saveInfo))
            {
                PendingLethalAction.Remove(evt);
                var m = saveInfo.mech;
                var owner = saveInfo.saviour;
                if (saveInfo.kind == "lich_last_stand")
                {
                    // cd_buff & guard_buff were already applied pre-damage in RuleCalculateDamage; heal post-damage
                    if (dst.Damage >= (int)dst.Stats.HitPoints)
                        dst.Damage = Math.Max(0, (int)dst.Stats.HitPoints - 1);
                    GameHelper.HealDamage(dst, dst, m.Int("heal", 100), GetUnitFact(dst, m.FeatureGuid));
                }
                else if (saveInfo.kind == "iron_feather_reflect_lethal")
                {
                    ApplyTimedBuff(dst, dst, m.GuidField("cd_buff"), 99);
                    dst.Damage = Math.Min(dst.Damage, Math.Max(0, (int)dst.Stats.HitPoints - 1));
                    if (atk != null && atk != dst && evt.RawResult > 0 && !_inExtraDamage)
                    {
                        _inExtraDamage = true;
                        try { GameHelper.DealDirectDamage(dst, atk, Math.Max(1, evt.RawResult / 2)); }
                        finally { _inExtraDamage = false; }
                    }
                }
                else if (saveInfo.kind == "rose_death_ward")
                {
                    ApplyTimedBuff(dst, dst, m.GuidField("cd_buff"), 99);
                    GrantTempHp(dst, Math.Max(50, dst.MaxHP / 2), "RoseWardImm", 1);
                    DealForceAoe(dst, dst.Position, m.Int("radius", 15), m.Int("thorn_dice", 10));
                }
                else if (saveInfo.kind == "breath_of_life_rescue")
                {
                    DailyCounts[(dst, "bol_rescue")] = 1;
                    GameHelper.HealDamage(dst, dst, Math.Max(60, dst.MaxHP / 2), GetUnitFact(dst, m.FeatureGuid));
                }
                else if (saveInfo.kind == "celestial_save_ally")
                {
                    ApplyTimedBuff(owner, owner, m.GuidField("cd_buff"), 99);
                    int heal = Math.Max(1, dst.MaxHP * m.Int("heal_pct", 50) / 100);
                    GameHelper.HealDamage(owner, dst, heal, GetUnitFact(owner, m.FeatureGuid));
                }
            }

            if (atk == null)
                return;

            // Weapon hit / damage triggers
            if (atk.IsPlayerFaction && evt.AttackRoll != null && evt.AttackRoll.IsHit && wpn != null)
            {
                // Generic apply_buff_on_hit (Binding slow, Arachne silk, Edge of Balance unbalance)
                foreach (var ab in GetActiveMechs(atk, "apply_buff_on_hit"))
                {
                    if (WeaponMatches(wpn, ab))
                        ApplyTimedBuff(dst, atk, ab.BuffGuid, ab.Int("rounds", 2));
                }

                // Generic apply_stack_on_hit (Cleaver sunder, Perfect Silksword flaw)
                foreach (var st in GetActiveMechs(atk, "apply_stack_on_hit"))
                {
                    if (WeaponMatches(wpn, st))
                        ApplyOrStackBuff(dst, atk, st.BuffGuid, st.Int("max_ranks", 6), st.Int("rounds", 4));
                }

                // #2 Blade of Binding shackle & team resonance
                var bs = GetBestActiveMech(atk, "binding_shackle");
                if (bs != null && WeaponMatches(wpn, bs))
                {
                    ApplyTimedBuff(dst, atk, bs.GuidField("anchor"), bs.Int("rounds", 2));
                    ApplyTimedBuff(dst, atk, bs.GuidField("shackle"), bs.Int("rounds", 2));
                }
                var btr = GetBestActiveMech(atk, "binding_team_res_2d6");
                if (btr != null && WeaponMatches(wpn, btr))
                    ApplyTimedBuff(dst, atk, btr.BuffGuid, 3);

                // #8 Flame mark
                var fm = GetBestActiveMech(atk, "flame_mark_3");
                if (fm != null && WeaponMatches(wpn, fm))
                    ApplyOrStackBuff(dst, atk, fm.BuffGuid, 3, fm.Int("rounds", 3));

                // #33 Urgash scorch on weapon hit
                var uw = GetBestActiveMech(atk, "urgash_scorch");
                if (uw != null && WeaponMatches(wpn, uw))
                    ApplyTimedBuff(dst, atk, uw.BuffGuid, uw.Int("rounds", 3));

                // #11 Souldrinker neg level & shield steal & drain
                var sn = GetBestActiveMech(atk, "soul_neg_level");
                if (sn != null && WeaponMatches(wpn, sn) && (evt.AttackRoll.IsCriticalConfirmed || ConsumePerRoundFlag(atk, "soul_neg_lvl")))
                    ApplyOrStackBuff(dst, atk, sn.BuffGuid, sn.Int("max_ranks", 3), sn.Int("rounds", 5));

                var sd = GetBestActiveMech(atk, "soul_shield_drain");
                if (sd != null && WeaponMatches(wpn, sd))
                {
                    if (sd.Bool("per_hit") && sd.Int("heal_dice") > 0 && ConsumePerRoundFlag(atk, "soul_drain_heal"))
                    {
                        int h = UnityEngine.Random.Range(sd.Int("heal_dice"), sd.Int("heal_dice") * 6 + 1);
                        int preDmg = atk.Damage;
                        GameHelper.HealDamage(atk, atk, h, GetUnitFact(atk, sd.FeatureGuid));
                        int overflow = Math.Max(0, h - preDmg);
                        if (overflow > 0) GrantTempHp(atk, overflow, "SouldrinkerShield", 10);
                    }
                    else
                    {
                        int negOut = SumEnergyDamageResult(evt.ResultList, DamageEnergyType.NegativeEnergy);
                        if (negOut > 0) GrantTempHp(atk, Math.Max(2, negOut / 2), "SouldrinkerShield", 10);
                    }
                }

                var sss = GetBestActiveMech(atk, "soul_steal_shield");
                if (sss != null && WeaponMatches(wpn, sss))
                {
                    bool hasDefense = dst.Stats.TemporaryHitPoints > 0 || dst.Body?.SecondaryHand?.MaybeItem != null;
                    if (!hasDefense)
                    {
                        foreach (var b in dst.Buffs.Enumerable)
                        {
                            var bname = b?.Blueprint?.name;
                            if (bname != null && (bname.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0
                                || bname.IndexOf("Resist", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                hasDefense = true;
                                break;
                            }
                        }
                    }
                    if (hasDefense)
                    {
                        int amt = UnityEngine.Random.Range(sss.Int("dice", 4), sss.Int("dice", 4) * 6 + 1);
                        GrantTempHp(atk, amt, "SoulStealShield", 10);
                    }
                }

                // #9 Perfect Silksword T4+: round-first hit leaves ally +6d6 true damage bonus? Checked via ally resonance
                // #12 Whistlebone crit detonation
                if (evt.AttackRoll.IsCriticalConfirmed)
                {
                    var wcd = GetBestActiveMech(atk, "whistle_crit_detonate");
                    if (wcd != null && WeaponMatches(wpn, wcd) && !_inExtraDamage)
                    {
                        int totalDice = 0;
                        var toRemove = new List<Buff>();
                        foreach (var b in dst.Buffs.Enumerable)
                        {
                            if (IsWhistleBleedBuff(b))
                            {
                                int roundsLeft = b.IsPermanent ? 2 : Math.Max(1, (int)Math.Ceiling(b.TimeLeft.TotalSeconds / 6.0));
                                totalDice += roundsLeft * wcd.Int("dice_per_round", 5);
                                toRemove.Add(b);
                            }
                        }
                        if (totalDice > 0)
                        {
                            foreach (var b in toRemove) b.Remove();
                            _inExtraDamage = true;
                            try
                            {
                                Rulebook.Trigger(new RuleDealDamage(atk, dst, new DirectDamage(new DiceFormula(totalDice, DiceType.D6), 0)));
                            }
                            finally { _inExtraDamage = false; }
                        }
                    }

                    // #14 Pirate King crit team buff
                    var ptb = GetBestActiveMech(atk, "crit_team_buff");
                    if (ptb != null && WeaponMatches(wpn, ptb))
                    {
                        float r = ptb.Int("radius", 30).Feet().Meters;
                        foreach (var ally in GameHelper.GetTargetsAround(atk.Position, r, false, false))
                            if (!ally.Descriptor.State.IsDead && atk.IsAlly(ally))
                                ApplyTimedBuff(ally, atk, ptb.BuffGuid, ptb.Int("rounds", 1));
                    }

                    // #1 Angelic Alliance T5 crit dispel (fixed CL 25, count 3)
                    var cs = GetBestActiveMech(atk, "crit_smiting");
                    if (cs != null && WeaponMatches(wpn, cs))
                        DispelTargetBuffs(atk, dst, cs.Int("dispel_cl", 25), cs.Int("dispel_count", 3), clone: false);
                }

                // #3 Edge of Balance dispel (normal 1/round vs crit 2 buffs + clone)
                var bdList = GetActiveMechs(atk, "balance_dispel");
                foreach (var bd in bdList)
                {
                    if (!WeaponMatches(wpn, bd)) continue;
                    bool onlyCrit = bd.Bool("only_crit");
                    if (onlyCrit && evt.AttackRoll.IsCriticalConfirmed)
                        DispelTargetBuffs(atk, dst, bd.Int("cl", 23), bd.Int("count", 2), bd.Bool("clone"));
                    else if (!onlyCrit && ConsumePerRoundFlag(atk, "balance_dispel_norm"))
                        DispelTargetBuffs(atk, dst, bd.Int("cl", 18), bd.Int("count", 1), false);
                }

                // #8 Flame tongue crit or kill Fireball (CL 15 / DC 26)
                if (evt.AttackRoll.IsCriticalConfirmed || dst.HPLeft <= 0)
                {
                    var fcf = GetBestActiveMech(atk, "flame_crit_kill_fireball");
                    if (fcf != null && WeaponMatches(wpn, fcf))
                    {
                        var fb = GetAbilityBp(fcf.GuidField("spell"));
                        TriggerSafeAutoSpell(atk, dst, fb, fcf.Int("cl", 15), fcf.Int("dc", 26));
                    }

                    // #4 Edge of Chaos T5 crit Chaos Hammer (CL 20 / DC 30) + steal buff + surge buff
                    if (evt.AttackRoll.IsCriticalConfirmed)
                    {
                        var cch = GetBestActiveMech(atk, "chaos_crit_hammer_steal");
                        if (cch != null && WeaponMatches(wpn, cch))
                        {
                            var ch = GetAbilityBp(cch.GuidField("spell"));
                            TriggerSafeAutoSpell(atk, dst, ch, cch.Int("cl", 20), cch.Int("dc", 30));
                            DispelTargetBuffs(atk, dst, 25, 1, clone: true);
                            ApplyTimedBuff(atk, atk, cch.BuffGuid, cch.Int("rounds", 3));
                        }
                    }

                    // #5 Shadow Axe crit or kill -> 1rd Greater Invisibility + next attack Touch AC
                    var sa = GetBestActiveMech(atk, "shadow_axe_crit_invis_touch");
                    if (sa != null && WeaponMatches(wpn, sa))
                    {
                        ApplyTimedBuff(atk, atk, sa.GuidField("invis_buff"), 1);
                        ApplyTimedBuff(atk, atk, sa.GuidField("touch_buff"), 3);
                    }
                }

                // #15 Kirin T5 Ice Prison burst (once per combat on hit/crit)
                var kib = GetBestActiveMech(atk, "kirin_ice_prison_burst");
                if (kib != null && WeaponMatches(wpn, kib))
                {
                    var cdBp = GetBuffBp(kib.GuidField("cd_buff"));
                    if (cdBp == null || atk.Buffs.GetBuff(cdBp) == null)
                    {
                        ApplyTimedBuff(atk, atk, kib.GuidField("cd_buff"), 99);
                        float r = 15.Feet().Meters;
                        int dc = kib.Int("dc", 32);
                        foreach (var e in GameHelper.GetTargetsAround(dst.Position, r, false, false))
                        {
                            if (e.Descriptor.State.IsDead || atk.IsAlly(e) || !atk.IsEnemy(e))
                                continue;
                            ApplyTimedBuff(e, atk, kib.GuidField("pen_buff"), 2);
                            var save = Rulebook.Trigger(new RuleSavingThrow(e, SavingThrowType.Fortitude, dc));
                            if (!save.Success)
                                ApplyTimedBuff(e, atk, kib.GuidField("para_buff"), 1);
                        }
                    }
                }
            }

            // #2 Blade of Binding T5 Ally detonation check (ally hits enemy carrying shackle-resonance buff)
            if (evt.AttackRoll != null && evt.AttackRoll.IsHit && !_inExtraDamage && EnsurePartyAuras().HasAnyBindingTeamRes
                && _data != null && _data.MechanicsByKind.TryGetValue("binding_team_res_2d6", out var btList))
            {
                for (int i = 0; i < btList.Count; i++)
                {
                    var btr = btList[i];
                    var bp = GetBuffBp(btr.BuffGuid);
                    if (bp != null && dst.Buffs.GetBuff(bp) != null)
                    {
                        GameHelper.RemoveBuff(dst, bp);
                        _inExtraDamage = true;
                        try
                        {
                            var fd = new ForceDamage(new ModifiableDiceFormula(new DiceFormula(btr.Int("dice", 2), DiceType.D6)), 0);
                            Rulebook.Trigger(new RuleDealDamage(atk, dst, fd));
                        }
                        finally { _inExtraDamage = false; }
                        break;
                    }
                }
            }

            // #22 Nemesis T3+: Kill immediately maximizes Fury stacks
            if (dst.HPLeft <= 0 && atk.IsPlayerFaction)
            {
                var fury = GetBestActiveMech(atk, "nemesis_fury");
                if (fury != null)
                {
                    int maxR = fury.Int("max_ranks", 5);
                    for (int i = 0; i < maxR; i++)
                        ApplyOrStackBuff(atk, atk, fury.BuffGuid, maxR, fury.Int("rounds", 4));
                }
            }

            // #31 Titan Trident & #25 Thunder Staff T5 lightning bounce
            if (!_inExtraDamage && atk.IsPlayerFaction && atk.IsEnemy(dst))
            {
                var ta = GetBestActiveMech(atk, "thunder_arc_bounce");
                if (ta != null)
                {
                    bool isElecSpell = srcAbil != null && srcAbil.Type == AbilityType.Spell && (srcAbil.SpellDescriptor & SpellDescriptor.Electricity) != 0;
                    bool isElecHit = HasEnergyDamageResult(evt.ResultList, DamageEnergyType.Electricity);
                    if (isElecSpell || isElecHit || (wpn != null && WeaponMatches(wpn, ta)))
                        BounceLightning(atk, dst, ta.Int("dice", 4), ignoreImm: true);
                }
                else
                {
                    var tt = GetBestActiveMech(atk, "titan_lightning_2d6_bounce");
                    if (tt != null && wpn != null && WeaponMatches(wpn, tt))
                        BounceLightning(atk, dst, tt.Int("dice", 2), ignoreImm: false);
                }
            }

            // Spell damage triggers (cold/sonic/scorch/sandro/soulreaver/batu)
            if (atk.IsPlayerFaction && srcAbil != null && srcAbil.Type == AbilityType.Spell && atk.IsEnemy(dst))
            {
                // #27/Tides Cold armor sunder
                if ((srcAbil.SpellDescriptor & SpellDescriptor.Cold) != 0 || HasEnergyDamageResult(evt.ResultList, DamageEnergyType.Cold))
                {
                    var acs = GetBestActiveMech(atk, "apply_buff_on_cold_spell");
                    if (acs != null) ApplyTimedBuff(dst, atk, acs.BuffGuid, acs.Int("rounds", 2));
                }

                // #35 Batu Sonic debuff + T5 >= 50 dmg or crit stun
                int sonicDmg = SumEnergyDamageResult(evt.ResultList, DamageEnergyType.Sonic);
                if ((srcAbil.SpellDescriptor & SpellDescriptor.Sonic) != 0 || sonicDmg > 0)
                {
                    var ass = GetBestActiveMech(atk, "apply_buff_on_sonic_spell");
                    if (ass != null) ApplyTimedBuff(dst, atk, ass.BuffGuid, ass.Int("rounds", 2));

                    var bs50 = GetBestActiveMech(atk, "batu_sonic_stun_50");
                    if (bs50 != null && (sonicDmg >= bs50.Int("threshold", 50) || evt.AttackRoll?.IsCriticalConfirmed == true))
                    {
                        bool stImm = dst.Descriptor.State.HasConditionImmunity(UnitCondition.Stunned);
                        ApplyTimedBuff(dst, atk, stImm ? bs50.GuidField("fallback_buff") : bs50.GuidField("stun_buff"), 1);
                    }
                }

                // #33 Urgash Fire Scorch
                if ((srcAbil.SpellDescriptor & SpellDescriptor.Fire) != 0)
                {
                    var uf = GetBestActiveMech(atk, "urgash_scorch");
                    if (uf != null) ApplyTimedBuff(dst, atk, uf.BuffGuid, uf.Int("rounds", 3));
                }

                // #26 Soulreaver shock & Echo stacks
                if (srcAbil.School == SpellSchool.Necromancy || srcAbil.School == SpellSchool.Illusion || srcAbil.School == SpellSchool.Enchantment)
                {
                    var srs = GetBestActiveMech(atk, "soulreaver_shock");
                    if (srs != null) ApplyTimedBuff(dst, atk, srs.BuffGuid, srs.Int("rounds", 2));
                }

                var srMech = GetBestActiveMech(atk, "soul_slot_refund");
                if (srMech != null && evt.Result > 0)
                    RegisterSoulreaverTrigger(atk, srMech);

                // #24 Sandro Staff necro shield & #34 Cloak of Sandro drain
                if (srcAbil.School == SpellSchool.Necromancy && evt.Result > 0)
                {
                    var svs = GetBestActiveMech(atk, "sandro_vamp_shield");
                    if (svs != null && svs.Int("necro_shield_pct") > 0)
                    {
                        int shield = Math.Max(2, evt.Result * svs.Int("necro_shield_pct") / 100);
                        GrantTempHp(atk, shield, "SandroStaffShield", 10);
                    }
                }

                if ((srcAbil.School == SpellSchool.Necromancy || (srcAbil.SpellDescriptor & SpellDescriptor.MindAffecting) != 0) && evt.Result > 0)
                {
                    var scd = GetBestActiveMech(atk, "sandro_cloak_drain");
                    if (scd != null)
                    {
                        int sl = evt.Reason?.Context?.Params?.SpellLevel ?? 1;
                        if (sl <= 0) sl = Math.Max(1, evt.Reason?.Ability?.SpellLevel ?? 1);
                        GrantTempHp(atk, sl * scd.Int("mult", 4), "SandroCloakShield", 10);
                    }
                }
            }

            // N11 Bone Spaulders: melee hit against wearer triggers 4d6 Unholy thorns + -2 Fortitude for 2 rounds
            if (!_inExtraDamage && dst != atk && !atk.Descriptor.State.IsDead
                && evt.AttackRoll != null && evt.AttackRoll.IsHit && evt.AttackRoll.AttackType.IsMelee())
            {
                var thorns = GetBestActiveMech(dst, "melee_thorns_unholy");
                if (thorns != null)
                {
                    _inExtraDamage = true;
                    try
                    {
                        var ud = new EnergyDamage(new DiceFormula(thorns.Int("dice", 4), DiceType.D6), 0, DamageEnergyType.Unholy);
                        Rulebook.Trigger(new RuleDealDamage(dst, atk, ud));
                    }
                    finally { _inExtraDamage = false; }
                    ApplyTimedBuff(atk, dst, thorns.GuidField("debuff"), thorns.Int("rounds", 2));
                }
            }

            // Cursed Armor 4pc Sword: melee hit applies -4 AC & -4 effective SR debuff for 2 rounds
            if (evt.AttackRoll != null && evt.AttackRoll.IsHit && evt.AttackRoll.AttackType.IsMelee() && atk.IsEnemy(dst))
            {
                var csw = GetBestActiveMech(atk, "cursed_sword_strike");
                if (csw != null)
                    ApplyTimedBuff(dst, atk, csw.GuidField("debuff"), csw.Int("rounds", 2));
            }

            // N09 Blood Scarf: 20% of Necromancy spell OR melee/touch attack damage converted into temp HP
            if (atk.IsPlayerFaction && !atk.Descriptor.State.IsDead && evt.Result > 0)
            {
                bool isNecroSpell = srcAbil != null && srcAbil.Type == AbilityType.Spell && srcAbil.School == SpellSchool.Necromancy;
                bool isMeleeOrTouch = evt.AttackRoll != null && evt.AttackRoll.IsHit
                    && (evt.AttackRoll.AttackType.IsMelee() || evt.AttackRoll.AttackType.IsTouch());
                if (isNecroSpell || isMeleeOrTouch)
                {
                    var bsc = GetBestActiveMech(atk, "necro_melee_temp_hp_pct");
                    if (bsc != null)
                    {
                        int shield = Math.Max(1, evt.Result * bsc.Int("pct", 20) / 100);
                        GrantTempHp(atk, shield, "BloodScarfShield", 10);
                    }
                }
            }

            // Undead King 4pc: killing an enemy triggers empowered Ravener summon
            if (atk.IsPlayerFaction && atk.IsEnemy(dst) && (dst.HPLeft <= 0 || dst.Descriptor.State.IsDead))
            {
                var uk4 = GetBestActiveMech(atk, "undead_king_4pc_lord");
                if (uk4 != null)
                    TrySummonUndeadKingRavener(atk, uk4);
            }
        }

        private static void BounceLightning(UnitEntityData atk, UnitEntityData primaryTarget, int dice, bool ignoreImm)
        {
            if (atk == null || primaryTarget == null || dice <= 0)
                return;
            var secondary = GameHelper.GetTargetsAround(primaryTarget.Position, 15.Feet().Meters, false, false)
                .Where(u => u != primaryTarget && u != atk && !u.Descriptor.State.IsDead && atk.IsEnemy(u) && !atk.IsAlly(u))
                .OrderBy(u => u.DistanceTo(primaryTarget.Position))
                .FirstOrDefault();
            if (secondary == null)
                return;

            _inExtraDamage = true;
            try
            {
                var ed = new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, DamageEnergyType.Electricity)
                {
                    IgnoreReduction = true,
                    IgnoreImmunities = ignoreImm,
                };
                Rulebook.Trigger(new RuleDealDamage(atk, secondary, ed));
            }
            finally { _inExtraDamage = false; }
        }

        private static void DispelTargetBuffs(UnitEntityData caster, UnitEntityData target, int fixedCl, int maxCount, bool clone)
        {
            if (caster == null || target?.Buffs == null || maxCount <= 0)
                return;
            var buffs = target.Buffs.Enumerable
                .Where(b => !b.IsNotDispelable && !b.HiddenInInspector && b.IsFromSpell && b.Context?.MaybeCaster == null || (b.Context.MaybeCaster.IsAlly(target) && b.Blueprint != null))
                .OrderByDescending(b => b.Context?.Params?.CasterLevel ?? 0)
                .ToList();

            int dispelled = 0;
            int baseCl = caster.Descriptor.Progression.CharacterLevel;
            for (int i = 0; i < buffs.Count && dispelled < maxCount; i++)
            {
                var b = buffs[i];
                if (b.IsNotDispelable || b.HiddenInInspector || !b.IsFromSpell) continue;
                var rule = new RuleDispelMagic(caster, target, b, RuleDispelMagic.CheckType.CasterLevel, StatType.Unknown, clone ? caster : null);
                if (fixedCl > baseCl) rule.Bonus += (fixedCl - baseCl);
                else if (fixedCl < baseCl) rule.Bonus -= (baseCl - fixedCl);
                if (Rulebook.Trigger(rule).Success)
                    dispelled++;
            }
        }

        private static bool HasEnergyDamageResult(IReadOnlyList<DamageValue> list, DamageEnergyType energyType)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Source is EnergyDamage ed && ed.EnergyType == energyType)
                    return true;
            }
            return false;
        }

        private static int SumEnergyDamageResult(IReadOnlyList<DamageValue> list, DamageEnergyType energyType)
        {
            if (list == null) return 0;
            int sum = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Source is EnergyDamage ed && ed.EnergyType == energyType)
                    sum += list[i].FinalValue;
            }
            return sum;
        }

        // ------------------------- Healing Rules -------------------------

        public void OnEventAboutToTrigger(RuleHealDamage evt)
        {
            if (!Main.Enabled || evt?.Target == null)
                return;

            if (evt.Initiator != null && evt.Initiator == evt.Target && HasActiveKind(evt.Initiator, "sandro_vamp_shield"))
                UnitPreHealDamage[evt.Target] = evt.Target.Damage;

            // #12 Whistlebone regen half (O(1) party aura short-circuit)
            var auras = EnsurePartyAuras();
            if (auras.HasWhistleRegenHalf && auras.BestWhistleRegenHalf != null && HasWhistleBleed(evt.Target))
            {
                evt.HealResistance.Set(0.5f, GetUnitFact(auras.WhistleRegenHalfCaster, auras.BestWhistleRegenHalf.FeatureGuid));
            }
        }

        public void OnEventDidTrigger(RuleHealDamage evt)
        {
            if (!Main.Enabled || evt?.Target == null)
                return;

            UnitPreHealDamage.TryGetValue(evt.Target, out int preDmg);
            UnitPreHealDamage.Remove(evt.Target);

            var caster = evt.Initiator;
            var target = evt.Target;
            var abil = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;

            // #29 Crystal Rose Staff (T3-T5): healing spell cleanses fear/fatigue/exhaustion/sickened/daze on target
            if (caster != null && abil != null && abil.Type == AbilityType.Spell && target.IsPlayerFaction)
            {
                var rose = GetBestActiveMech(caster, "rose_school_pen");
                if (rose != null && rose.Bool("cleanse"))
                    TryCleanseRoseConditions(target);
            }

            // #24 Sandro Staff T3-T5: Vampiric Touch overflow -> 1-min temp HP shield
            if (caster != null && target == caster && abil != null)
            {
                var svs = GetBestActiveMech(caster, "sandro_vamp_shield");
                if (svs != null && (abil.AssetGuid == svs.GuidField("vamp_guid")
                    || abil.name.IndexOf("VampiricTouch", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    int actualHealed = Math.Max(0, preDmg - target.Damage);
                    int expected = evt.Value;
                    int overflow = Math.Max(0, expected - actualHealed);
                    if (overflow > 0)
                        GrantTempHp(caster, overflow, "SandroVampShield", 10);
                }
            }
        }

        private static bool HasWhistleBleed(UnitEntityData unit)
        {
            if (unit?.Buffs == null) return false;
            foreach (var b in unit.Buffs.Enumerable)
                if (IsWhistleBleedBuff(b)) return true;
            return false;
        }

        private static bool IsWhistleBleedBuff(Buff b)
        {
            if (b?.Blueprint == null) return false;
            var n = b.Blueprint.name ?? "";
            return n.IndexOf("whistlebone_bleed", StringComparison.OrdinalIgnoreCase) >= 0
                || ((b.Context?.SpellDescriptor ?? SpellDescriptor.None) & SpellDescriptor.Bleed) != 0;
        }

        // ------------------------- Soulreaver Refund Engine -------------------------

        private static void RegisterSoulreaverTrigger(UnitEntityData caster, MechanicDef m)
        {
            if (caster?.Descriptor == null || m == null)
                return;
            if (!SoulStates.TryGetValue(caster, out var state))
                SoulStates[caster] = state = new SoulState();

            int maxLevel = m.Int("max_level", 4);
            int maxCombat = m.Int("max_combat_refunds", 2);
            if (state.CombatCount >= maxCombat)
                return;

            int round = CurrentRound(caster);
            if (maxLevel >= 10)
            {
                if (state.LastChargeRound == round)
                    return;
                // Only accumulate if at least one slot level 1..10 is currently refundable
                if (FindBestRefundableLevel(caster, state, SoulHigh) < 0
                    && FindBestRefundableLevel(caster, state, SoulMid) < 0
                    && FindBestRefundableLevel(caster, state, SoulLow) < 0)
                    return;
                state.LastChargeRound = round;
                state.Charges++;
                TryRedeemSoulreaver(caster, state, settling: false);
            }
            else
            {
                if (state.LastChargeRound == round)
                    return;
                int[] pool = maxLevel >= 6 ? SoulMidPool : SoulLow;
                int lvl = FindBestRefundableLevel(caster, state, pool);
                if (lvl > 0 && RefundOneSpellSlot(caster, lvl))
                {
                    state.LastChargeRound = round;
                    state.CombatCount++;
                    state.DailyUsed[lvl] = state.DailyUsed.TryGetValue(lvl, out int u) ? u + 1 : 1;
                }
            }
        }

        private static void TryRedeemSoulreaver(UnitEntityData caster, SoulState state, bool settling)
        {
            if (caster == null || state == null || state.Charges <= 0)
                return;

            int high = FindBestRefundableLevel(caster, state, SoulHigh);
            int mid = FindBestRefundableLevel(caster, state, SoulMid);
            int low = FindBestRefundableLevel(caster, state, SoulLow);

            if (high > 0)
            {
                if (state.Charges >= 3 && RefundOneSpellSlot(caster, high))
                {
                    state.Charges -= 3;
                    state.DailyUsed[high] = state.DailyUsed.TryGetValue(high, out int u) ? u + 1 : 1;
                    return;
                }
                if (!settling)
                    return;
            }
            if (mid > 0)
            {
                if (state.Charges >= 2 && RefundOneSpellSlot(caster, mid))
                {
                    state.Charges -= 2;
                    state.DailyUsed[mid] = state.DailyUsed.TryGetValue(mid, out int u) ? u + 1 : 1;
                    return;
                }
                if (!settling)
                    return;
            }
            if (low > 0 && state.Charges >= 1 && RefundOneSpellSlot(caster, low))
            {
                state.Charges -= 1;
                state.DailyUsed[low] = state.DailyUsed.TryGetValue(low, out int u) ? u + 1 : 1;
            }
        }

        private static int FindBestRefundableLevel(UnitEntityData caster, SoulState state, int[] levels)
        {
            foreach (int lvl in levels)
            {
                int cap = lvl == 10 ? 1 : lvl == 9 ? 2 : lvl == 8 ? 3 : 4;
                state.DailyUsed.TryGetValue(lvl, out int used);
                if (used >= cap)
                    continue;
                if (CanRefundLevel(caster, lvl))
                    return lvl;
            }
            return -1;
        }

        private static bool CanRefundLevel(UnitEntityData unit, int level)
        {
            foreach (var sb in unit.Descriptor.Spellbooks)
            {
                if (sb == null) continue;
                if (sb.Blueprint.Spontaneous)
                {
                    if (sb.GetSpontaneousSlots(level) < sb.GetSpellsPerDay(level))
                        return true;
                }
                else if (sb.Blueprint.MemorizeSpells)
                {
                    foreach (var slot in sb.GetMemorizedSpells(level))
                        if (!slot.Available) return true;
                }
            }
            return false;
        }

        private static bool RefundOneSpellSlot(UnitEntityData unit, int level)
        {
            foreach (var sb in unit.Descriptor.Spellbooks)
            {
                if (sb == null) continue;
                if (sb.Blueprint.Spontaneous && sb.GetSpontaneousSlots(level) < sb.GetSpellsPerDay(level))
                {
                    sb.RestoreSpontaneousSlots(level, 1);
                    return true;
                }
                if (sb.Blueprint.MemorizeSpells)
                {
                    var slots = sb.GetMemorizedSpells(level).ToList();
                    for (int i = slots.Count - 1; i >= 0; i--)
                    {
                        if (!slots[i].Available)
                        {
                            slots[i].Available = true;
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
