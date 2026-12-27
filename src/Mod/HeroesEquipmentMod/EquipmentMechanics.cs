using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Facts;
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
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using Kingmaker.Visual.Particles;
using TurnBased.Controllers;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentMod;

internal sealed class EquipmentMechanics : ISubscriber, ICalculateSummonUnitsCount, IGlobalSubscriber, IUnitSpawnHandler, IPartyCombatHandler, ITurnBasedModeHandler, IUnitRestHandler
{
    private sealed class UnitMechCache
    {
        internal int FactCount;
        public readonly Dictionary<string, MechanicDef> BestByKind = new Dictionary<string, MechanicDef>(StringComparer.Ordinal);

        public readonly Dictionary<string, List<MechanicDef>> ActiveByKind = new Dictionary<string, List<MechanicDef>>(StringComparer.Ordinal);

        public readonly Dictionary<BlueprintGuid, EntityFact> FactByGuid = new Dictionary<BlueprintGuid, EntityFact>();

        public bool Dirty = true;

        public void Clear()
        {
            BestByKind.Clear();
            foreach (KeyValuePair<string, List<MechanicDef>> item in ActiveByKind)
            {
                item.Value.Clear();
            }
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

    private sealed class SoulState
    {
        public int Charges;

        public int CombatCount;

        public int LastChargeRound = -1;

        public readonly Dictionary<int, int> DailyUsed = new Dictionary<int, int>();
    }

    private static EquipmentMechanics _instance;
    internal static EquipmentMechanics Handler => _instance;

    private static ModData _data;

    private static ModEntry _entry;

    private static bool _subscribed;

    private static readonly BlueprintGuid WeirdSpellGuid = BlueprintGuid.Parse("870af83be6572594d84d276d7fc583e0");

    private static readonly BlueprintGuid GreaterInvisSpellGuid = BlueprintGuid.Parse("ecaa0def35b38f949bd1976a6c9539e0");

    private static readonly BlueprintGuid UndeadTypeGuid = BlueprintGuid.Parse("734a29b693e9ec346ba2951b27987e33");

    private static readonly Dictionary<BlueprintGuid, BlueprintUnitFact> FactCache = new Dictionary<BlueprintGuid, BlueprintUnitFact>();

    private static readonly Dictionary<BlueprintGuid, BlueprintBuff> BuffCache = new Dictionary<BlueprintGuid, BlueprintBuff>();

    private static readonly Dictionary<BlueprintGuid, BlueprintAbility> AbilityCache = new Dictionary<BlueprintGuid, BlueprintAbility>();

    private static readonly Dictionary<BlueprintGuid, BlueprintAbilityResource> ResourceCache = new Dictionary<BlueprintGuid, BlueprintAbilityResource>();

    private static readonly List<BlueprintGuid> AllPerCombatResourceGuids = new List<BlueprintGuid>();

    private static readonly List<BlueprintGuid> AllCooldownBuffGuids = new List<BlueprintGuid>();

    private static readonly HashSet<BlueprintGuid> SupportWhitelistSpellGuids = new HashSet<BlueprintGuid>();

    private static readonly HashSet<BlueprintGuid> AshStormAbilityGuids = new HashSet<BlueprintGuid>();

    private static readonly Dictionary<BlueprintGuid, MechanicDef> AshStormBySelfBuff = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<BlueprintGuid, MechanicDef> WhistleBleedToFeature = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<UnitEntityData, UnitMechCache> UnitCaches = new Dictionary<UnitEntityData, UnitMechCache>();

    private static readonly PartyAuraIndex PartyAuras = new PartyAuraIndex();

    private static readonly List<MechanicDef> EmptyMechList = new List<MechanicDef>(0);

    private static readonly List<UnitEntityData> StaleUnitsBuffer = new List<UnitEntityData>();

    private static readonly int[] SoulMidPool = new int[6] { 6, 5, 4, 3, 2, 1 };

    private static readonly string[] CooldownBuffKinds = new string[5] { "rose_death_ward", "kirin_ice_prison_burst", "iron_feather_reflect_lethal", "celestial_save_ally", "lich_last_stand" };

    private static int _combatId = 1;

    private static int _tbmRound;

    private static TimeSpan _combatStartTime;

    private static bool _inExtraAttack;

    private static bool _inExtraDamage;
    internal static bool InExtraDamage => _inExtraDamage;

    private static bool _inAutoSpell;

    private static int? _overrideAutoCl;

    private static int? _overrideAutoDc;

    private static SpellSchool? _overrideAutoSchool;

    private static readonly Dictionary<UnitEntityData, int> RoundTracker = new Dictionary<UnitEntityData, int>();

    private static readonly RoundFlags<UnitEntityData> PerRoundFlags = new();

    private static readonly Dictionary<(UnitEntityData unit, string key), int> PerCombatCounts = new Dictionary<(UnitEntityData, string), int>();

    private static readonly Dictionary<(UnitEntityData unit, string key), int> DailyCounts = new Dictionary<(UnitEntityData, string), int>();

    private static readonly Dictionary<UnitEntityData, int> CleaverRoundHits = new Dictionary<UnitEntityData, int>();

    private static readonly Dictionary<UnitEntityData, Dictionary<UnitEntityData, int>> NemesisAttackers = new Dictionary<UnitEntityData, Dictionary<UnitEntityData, int>>();

    private static readonly Dictionary<UnitEntityData, int> HasteStripTargets = new Dictionary<UnitEntityData, int>();

    private static readonly int[] SoulHigh = new int[3] { 10, 9, 8 };

    private static readonly int[] SoulMid = new int[3] { 7, 6, 5 };

    private static readonly int[] SoulLow = new int[4] { 4, 3, 2, 1 };

    private static readonly Dictionary<UnitEntityData, SoulState> SoulStates = new Dictionary<UnitEntityData, SoulState>();

    private static readonly Dictionary<UnitEntityData, List<TrackedModifier>> UnitTrackedMods = new Dictionary<UnitEntityData, List<TrackedModifier>>();

    private static readonly Dictionary<UnitEntityData, int> AoOExtraApplied = new Dictionary<UnitEntityData, int>();

    private static readonly Dictionary<UnitEntityData, (int bonus, List<TrackedModifier> mods)> SummonModsApplied = new Dictionary<UnitEntityData, (int, List<TrackedModifier>)>();

    private static readonly Dictionary<UnitEntityData, int> UndeadPartyModsApplied = new();


    private static readonly Dictionary<UnitEntityData, (int id, int sr)> CleansingSrApplied = new Dictionary<UnitEntityData, (int, int)>();

    private static readonly HashSet<RuleDealDamage> PendingConsumedDoublePhys = new HashSet<RuleDealDamage>();

    private static readonly HashSet<RuleDealDamage> PendingLethalSaveRules = new HashSet<RuleDealDamage>();

    private static readonly Dictionary<RuleDealDamage, (string kind, MechanicDef mech, UnitEntityData saviour)> PendingLethalAction = new Dictionary<RuleDealDamage, (string, MechanicDef, UnitEntityData)>();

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

    private static readonly Dictionary<BlueprintGuid, MechanicDef> OverchargeCarrierByGuid = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<BlueprintGuid, MechanicDef> OverchargeEffectByGuid = new Dictionary<BlueprintGuid, MechanicDef>();

    private static readonly Dictionary<(UnitEntityData caster, int tier), HashSet<UnitEntityData>> OverchargeBeneficiaries = new Dictionary<(UnitEntityData, int), HashSet<UnitEntityData>>();

    internal static void Init(ModData data, ModEntry entry)
    {
        _data = data;
        _entry = entry;
        BuildSupportWhitelist();
        IndexManifestMechanics();
        if (_instance == null)
        {
            _instance = new EquipmentMechanics();
        }
        if (!_subscribed)
        {
            EventBus.Subscribe(_instance);
            _subscribed = true;
        }
    }

    // Cross-unit effects can apply even when neither participant wears the item.
    internal static bool NeedsSharedRule(RulebookEvent rule)
    {
        if (!Main.Enabled || rule == null) return false;
        var a = PartyAuras;
        switch (rule)
        {
            case RuleCalculateAbilityParams p: return _inAutoSpell || ResolveDynamicAbility(p) != null;
            case RuleSavingThrow: return _inAutoSpell;
            case RuleCastSpell c:
                return c.Spell?.Blueprint != null && (AshStormAbilityGuids.Contains(c.Spell.Blueprint.AssetGuid) ||
                    (c.Spell.ConvertedFrom?.Blueprint != null && AshStormAbilityGuids.Contains(c.Spell.ConvertedFrom.Blueprint.AssetGuid)));
            case RuleSummonUnit summon: return summon.SummonedUnit?.IsPlayerFaction == true ||
                (summon.Context != null && SummonMaximizeContexts.ContainsKey(summon.Context));
            case RuleSpellResistanceCheck: return a.Dirty || a.HasAnyCursedSword;
            case RuleCalculateAC: return a.Dirty || a.HasAnyChaosUnbalance;
            case RuleAttackRoll attack: return attack.Target?.IsPlayerFaction == true && (a.Dirty || a.HasAnyNemesis);
            case RulePrepareDamage hit: return hit.Initiator?.IsPlayerFaction == true &&
                (a.Dirty || a.HasAnySummonColdIron || a.HasAnyWolfFlank5);
            case RuleCalculateDamage calc:
                return a.Dirty || a.HasAnyFlameMark || a.HasAnyUrgashScorch || PendingHalfColdImmunity.ContainsKey(calc) ||
                    (calc.Target?.IsPlayerFaction == true &&
                        (a.HasAnySummonDr || a.HasAnyUndeadKing4pc || a.HasAnyDirgeGuard || a.HasAnyCelestialSave));
            case RuleDealDamage hit:
                return a.Dirty || a.HasAnyBindingTeamRes || PendingLethalSaveRules.Contains(hit) ||
                    PendingNegAbsorbHeal.ContainsKey(hit) || PendingConsumedDoublePhys.Contains(hit) ||
                    FlameKills.TryGetValue(hit, out _);
            case RuleHealDamage heal: return a.Dirty || a.HasWhistleRegenHalf ||
                (heal.Target != null && UnitPreHealDamage.ContainsKey(heal.Target));
            default: return false;
        }
    }

    internal static bool TracksBuff(BlueprintGuid id) =>
        OverchargeEffectByGuid.ContainsKey(id) || OverchargeCarrierByGuid.ContainsKey(id);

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
        {
            return;
        }
        HashSet<BlueprintGuid> hashSet = new HashSet<BlueprintGuid>();
        HashSet<BlueprintGuid> hashSet2 = new HashSet<BlueprintGuid>();
        HashSet<string> hashSet3 = new HashSet<string>(CooldownBuffKinds, StringComparer.Ordinal);
        foreach (MechanicDef mechanic in _data.Mechanics)
        {
            if (mechanic.PerCombatResGuid != BlueprintGuid.Empty && hashSet.Add(mechanic.PerCombatResGuid))
            {
                AllPerCombatResourceGuids.Add(mechanic.PerCombatResGuid);
            }
            if (hashSet3.Contains(mechanic.Kind))
            {
                BlueprintGuid blueprintGuid = mechanic.GuidField("cd_buff");
                if (blueprintGuid != BlueprintGuid.Empty && hashSet2.Add(blueprintGuid))
                {
                    AllCooldownBuffGuids.Add(blueprintGuid);
                }
            }
            if (mechanic.Kind == "ash_dragon_storm")
            {
                BlueprintGuid blueprintGuid2 = mechanic.GuidField("abil");
                if (blueprintGuid2 != BlueprintGuid.Empty)
                {
                    AshStormAbilityGuids.Add(blueprintGuid2);
                }
            }
            else if (mechanic.Kind == "staff_overcharge")
            {
                BlueprintGuid blueprintGuid3 = mechanic.GuidField("carrier_buff");
                BlueprintGuid blueprintGuid4 = mechanic.GuidField("effect_buff");
                if (blueprintGuid3 != BlueprintGuid.Empty)
                {
                    OverchargeCarrierByGuid[blueprintGuid3] = mechanic;
                }
                if (blueprintGuid4 != BlueprintGuid.Empty)
                {
                    OverchargeEffectByGuid[blueprintGuid4] = mechanic;
                }
            }
        }
    }

    private static void BuildSupportWhitelist()
    {
        SupportWhitelistSpellGuids.Clear();
        string[] array = new string[13]
        {
            "faabd2cc67efa4646ac58c7bb3e40fcc", "0413915f355a38146bc6ad40cdf27b3f", "4c349361d720e844e846ad8c19959b1e", "e15e5e7045fda2244b98c8f010adfe31", "55a037e514c0ee14a8e3ed14b47061de", "03a9630394d10164a9410882d31572f0", "7a5b5bf845779a941a67251539545762", "dc6af3b4fd149f841912d8a3ce0983de", "5b77d7cc65b8ab74688e74a37fc2f553", "c66e86905f7606c4eaa5c774f0357b2b",
            "ff8f1534f66559c478448723e16b6624", "d5847cad0b0e54c4d82d6c59a3cda6b0", "5d3d689392e4ff740a761ef346815074"
        };
        for (int i = 0; i < array.Length; i++)
        {
            if (ModData.TryParseGuid(array[i], out var guid))
            {
                SupportWhitelistSpellGuids.Add(guid);
            }
        }
    }

    internal static void InvalidateUnit(UnitEntityData unit)
    {
        if (unit != null && UnitCaches.TryGetValue(unit, out var value))
        {
            value.Dirty = true;
        }
        PartyAuras.Dirty = true;
    }

    internal static void InvalidateAllCaches()
    {
        foreach (KeyValuePair<UnitEntityData, UnitMechCache> unitCache in UnitCaches)
        {
            unitCache.Value.Dirty = true;
        }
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
        _restoreUndead = true;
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
        {
            return null;
        }
        if (UnitCaches.TryGetValue(unit, out var value))
        {
            if (!value.Dirty && value.FactCount == (unit.Facts?.List?.Count ?? -1))
            {
                return value;
            }
            value.Clear();
        }
        else
        {
            value = new UnitMechCache();
            UnitCaches[unit] = value;
        }
        value.Dirty = false;
        List<EntityFact> list = unit.Facts?.List;
        value.FactCount = list?.Count ?? -1;
        if (list == null || _data.MechanicsByFeatureGuid.Count == 0)
        {
            return value;
        }
        for (int i = 0; i < list.Count; i++)
        {
            EntityFact entityFact = list[i];
            BlueprintFact blueprintFact = entityFact?.Blueprint;
            if (blueprintFact == null || !entityFact.IsActive || entityFact.IsDisposed)
            {
                continue;
            }
            BlueprintGuid assetGuid = blueprintFact.AssetGuid;
            if (!_data.MechanicsByFeatureGuid.TryGetValue(assetGuid, out var value2))
            {
                continue;
            }
            if (!value.FactByGuid.ContainsKey(assetGuid))
            {
                value.FactByGuid[assetGuid] = entityFact;
            }
            for (int j = 0; j < value2.Count; j++)
            {
                MechanicDef mechanicDef = value2[j];
                if (!value.ActiveByKind.TryGetValue(mechanicDef.Kind, out var value3))
                {
                    value3 = (value.ActiveByKind[mechanicDef.Kind] = new List<MechanicDef>(2));
                }
                value3.Add(mechanicDef);
                if (!value.BestByKind.TryGetValue(mechanicDef.Kind, out var value4) || mechanicDef.Stage >= value4.Stage)
                {
                    value.BestByKind[mechanicDef.Kind] = mechanicDef;
                }
            }
        }
        return value;
    }

    private static PartyAuraIndex EnsurePartyAuras()
    {
        if (!PartyAuras.Dirty)
        {
            return PartyAuras;
        }
        PartyAuras.Reset();
        PartyAuras.Dirty = false;
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return PartyAuras;
        }
        for (int i = 0; i < list.Count; i++)
        {
            UnitEntityData unitEntityData = list[i];
            if (unitEntityData == null || unitEntityData.Descriptor == null || unitEntityData.Descriptor.State.IsDead)
            {
                continue;
            }
            UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unitEntityData);
            if (orBuildUnitCache == null || orBuildUnitCache.BestByKind.Count == 0)
            {
                continue;
            }
            if (orBuildUnitCache.BestByKind.TryGetValue("whistle_fort_ac_drain", out var value) && (!PartyAuras.HasWhistleDrain || value.Stage >= PartyAuras.BestWhistleDrain.Stage))
            {
                PartyAuras.HasWhistleDrain = true;
                PartyAuras.BestWhistleDrain = value;
                PartyAuras.WhistleDrainCaster = unitEntityData;
            }
            if (orBuildUnitCache.BestByKind.TryGetValue("whistle_regen_half", out var value2) && (!PartyAuras.HasWhistleRegenHalf || value2.Stage >= PartyAuras.BestWhistleRegenHalf.Stage))
            {
                PartyAuras.HasWhistleRegenHalf = true;
                PartyAuras.BestWhistleRegenHalf = value2;
                PartyAuras.WhistleRegenHalfCaster = unitEntityData;
            }
            if (!PartyAuras.HasAnyNemesis && (orBuildUnitCache.BestByKind.ContainsKey("nemesis_ally_mark") || orBuildUnitCache.BestByKind.ContainsKey("nemesis_fury")))
            {
                PartyAuras.HasAnyNemesis = true;
            }
            if (!PartyAuras.HasAnyWolfFlank5 && orBuildUnitCache.BestByKind.ContainsKey("wolf_flank_5"))
            {
                PartyAuras.HasAnyWolfFlank5 = true;
            }
            if (!PartyAuras.HasAnyDirgeGuard && orBuildUnitCache.BestByKind.ContainsKey("dirge_guard_t3"))
            {
                PartyAuras.HasAnyDirgeGuard = true;
            }
            if (!PartyAuras.HasAnyCelestialSave && orBuildUnitCache.BestByKind.ContainsKey("celestial_save_ally"))
            {
                PartyAuras.HasAnyCelestialSave = true;
            }
            if (!PartyAuras.HasAnyUndeadKing4pc && orBuildUnitCache.BestByKind.ContainsKey("undead_king_4pc_lord"))
            {
                PartyAuras.HasAnyUndeadKing4pc = true;
            }
            if (!PartyAuras.HasAnyCleansingSr && orBuildUnitCache.BestByKind.ContainsKey("cleansing_aura_sr"))
            {
                PartyAuras.HasAnyCleansingSr = true;
            }
            if (orBuildUnitCache.BestByKind.ContainsKey("undead_summon_aura"))
            {
                PartyAuras.MaxUndeadSummonAmuletLv = Math.Max(PartyAuras.MaxUndeadSummonAmuletLv, unitEntityData.Descriptor.Progression.CharacterLevel);
            }
            if (orBuildUnitCache.ActiveByKind.TryGetValue("summon_aura_buff", out var value3) && value3.Count > 0)
            {
                PartyAuras.HasAnySummonAura = true;
                for (int j = 0; j < value3.Count; j++)
                {
                    MechanicDef mechanicDef = value3[j];
                    if (mechanicDef.Bool("cold_iron"))
                    {
                        PartyAuras.HasAnySummonColdIron = true;
                    }
                    if (mechanicDef.Int("dr") > 0)
                    {
                        PartyAuras.HasAnySummonDr = true;
                    }
                    if (PartyAuras.BestPartySummonAura == null || mechanicDef.Int("bonus") > PartyAuras.BestPartySummonAura.Int("bonus"))
                    {
                        PartyAuras.BestPartySummonAura = mechanicDef;
                    }
                }
            }
            if (!PartyAuras.HasAnyChaosUnbalance && orBuildUnitCache.BestByKind.ContainsKey("chaos_unbalance"))
            {
                PartyAuras.HasAnyChaosUnbalance = true;
            }
            if (!PartyAuras.HasAnyFlameMark && orBuildUnitCache.BestByKind.ContainsKey("flame_mark_3"))
            {
                PartyAuras.HasAnyFlameMark = true;
            }
            if (!PartyAuras.HasAnyUrgashScorch && orBuildUnitCache.BestByKind.ContainsKey("urgash_scorch"))
            {
                PartyAuras.HasAnyUrgashScorch = true;
            }
            if (!PartyAuras.HasAnyCursedSword && orBuildUnitCache.BestByKind.ContainsKey("cursed_sword_strike"))
            {
                PartyAuras.HasAnyCursedSword = true;
            }
            if (!PartyAuras.HasAnyBindingTeamRes && orBuildUnitCache.BestByKind.ContainsKey("binding_team_res_2d6"))
            {
                PartyAuras.HasAnyBindingTeamRes = true;
            }
        }
        return PartyAuras;
    }

    internal static void SyncUnit(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null || unit.Descriptor == null || _data == null)
        {
            return;
        }
        InvalidateUnit(unit);
        GetOrBuildUnitCache(unit);
        int num = 0;
        List<MechanicDef> activeMechs = GetActiveMechs(unit, "griffin_aoo_touch_trip");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            num = Math.Max(num, activeMechs[i].Int("extra_aoo"));
        }
        AoOExtraApplied.TryGetValue(unit, out var value);
        if (value != num)
        {
            RemoveTrackedByTag(unit, "AoOExtra");
            if (num > 0)
            {
                ModifiableValue.Modifier mod = unit.Stats.AttackOfOpportunityCount.AddModifier(num, ModifierDescriptor.UntypedStackable);
                RecordTrackedMod(unit, unit.Stats.AttackOfOpportunityCount, mod, "AoOExtra", null);
            }
            AoOExtraApplied[unit] = num;
        }
        CleanupExpiredTrackedMods(unit);
    }

    internal static void SyncPartyWide()
    {
        if (Main.Enabled && _data != null)
        {
            PartyBenefits.SyncPartyWide();
            // Party membership and deaths can change without an equipment event.
            PartyAuras.Dirty = true;
            PartyAuraIndex partyAuraIndex = EnsurePartyAuras();
            if (partyAuraIndex.HasAnyCleansingSr || CleansingSrApplied.Count > 0)
            {
                SyncCleansingAuraSr();
            }
            bool summons = partyAuraIndex.HasAnySummonAura || SummonModsApplied.Count > 0;
            bool undead = _restoreUndead || partyAuraIndex.HasAnyUndeadKing4pc || partyAuraIndex.MaxUndeadSummonAmuletLv > 0 ||
                UndeadPartyModsApplied.Count > 0;
            if (summons || undead) SyncFriendlyUnits(summons, undead);
            PruneStaleUnitReferences();
        }
    }

    private static void SyncCleansingAuraSr()
    {
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return;
        }
        Dictionary<UnitEntityData, int> dictionary = new Dictionary<UnitEntityData, int>();
        for (int i = 0; i < list.Count; i++)
        {
            UnitEntityData unitEntityData = list[i];
            if (unitEntityData == null || unitEntityData.Descriptor == null || unitEntityData.Descriptor.State.IsDead || !unitEntityData.IsInGame || !HasActiveKind(unitEntityData, "cleansing_aura_sr"))
            {
                continue;
            }
            int num = 15 + unitEntityData.Descriptor.Progression.CharacterLevel / 2;
            for (int j = 0; j < list.Count; j++)
            {
                UnitEntityData unitEntityData2 = list[j];
                if (!(unitEntityData2 == null) && unitEntityData2.Descriptor != null && !unitEntityData2.Descriptor.State.IsDead && (!dictionary.TryGetValue(unitEntityData2, out var value) || num > value))
                {
                    dictionary[unitEntityData2] = num;
                }
            }
        }
        StaleUnitsBuffer.Clear();
        foreach (KeyValuePair<UnitEntityData, (int, int)> item3 in CleansingSrApplied)
        {
            if (item3.Key == null || !dictionary.ContainsKey(item3.Key))
            {
                StaleUnitsBuffer.Add(item3.Key);
            }
        }
        for (int k = 0; k < StaleUnitsBuffer.Count; k++)
        {
            UnitEntityData unitEntityData3 = StaleUnitsBuffer[k];
            if (CleansingSrApplied.TryGetValue(unitEntityData3, out (int, int) value2))
            {
                try
                {
                    unitEntityData3?.Get<UnitPartSpellResistance>()?.Remove(value2.Item1);
                }
                catch
                {
                }
                CleansingSrApplied.Remove(unitEntityData3);
            }
        }
        foreach (KeyValuePair<UnitEntityData, int> item4 in dictionary)
        {
            UnitEntityData key = item4.Key;
            int value3 = item4.Value;
            UnitPartSpellResistance unitPartSpellResistance = key.Ensure<UnitPartSpellResistance>();
            if (CleansingSrApplied.TryGetValue(key, out (int, int) value4))
            {
                if (value4.Item2 != value3)
                {
                    unitPartSpellResistance.Remove(value4.Item1);
                    int item = unitPartSpellResistance.AddResistance(value3, "HEM_CleansingAura_SR", null, null, null);
                    CleansingSrApplied[key] = (item, value3);
                }
            }
            else
            {
                int item2 = unitPartSpellResistance.AddResistance(value3, "HEM_CleansingAura_SR", null, null, null);
                CleansingSrApplied[key] = (item2, value3);
            }
        }
    }

    private static void PruneStaleUnitReferences()
    {
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return;
        }
        if (UnitCaches.Count > list.Count + 4)
        {
            StaleUnitsBuffer.Clear();
            foreach (UnitEntityData key in UnitCaches.Keys)
            {
                if (!(key == null) && key.IsInGame)
                {
                    if (list.Contains(key))
                    {
                        continue;
                    }
                    UnitDescriptor descriptor = key.Descriptor;
                    if (descriptor == null || !(descriptor.State?.IsDead).GetValueOrDefault())
                    {
                        continue;
                    }
                }
                StaleUnitsBuffer.Add(key);
            }
            for (int i = 0; i < StaleUnitsBuffer.Count; i++)
            {
                UnitCaches.Remove(StaleUnitsBuffer[i]);
            }
        }
        if (SoulStates.Count > 0)
        {
            StaleUnitsBuffer.Clear();
            foreach (UnitEntityData key2 in SoulStates.Keys)
            {
                if (key2 == null || !list.Contains(key2))
                {
                    StaleUnitsBuffer.Add(key2);
                }
            }
            for (int j = 0; j < StaleUnitsBuffer.Count; j++)
            {
                SoulStates.Remove(StaleUnitsBuffer[j]);
            }
        }
        if (DailyCounts.Count <= 0)
        {
            return;
        }
        List<(UnitEntityData, string)> list2 = null;
        foreach (var key3 in DailyCounts.Keys)
        {
            if (key3.unit == null || !list.Contains(key3.unit))
            {
                if (list2 == null)
                {
                    list2 = new List<(UnitEntityData, string)>();
                }
                list2.Add(key3);
            }
        }
        if (list2 != null)
        {
            for (int k = 0; k < list2.Count; k++)
            {
                DailyCounts.Remove(list2[k]);
            }
        }
    }

    private static BlueprintUnitFact GetFactBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (FactCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(g);
        if (value != null)
        {
            FactCache[g] = value;
        }
        return value;
    }

    private static EntityFact GetUnitFact(UnitEntityData unit, BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty || unit == null)
        {
            return null;
        }
        UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unit);
        if (orBuildUnitCache != null && orBuildUnitCache.FactByGuid.TryGetValue(g, out var value) &&
            value != null && value.IsActive && !value.IsDisposed)
        {
            return value;
        }
        List<EntityFact> list = unit.Facts?.List;
        if (list == null)
        {
            return null;
        }
        for (int i = 0; i < list.Count; i++)
        {
            BlueprintFact blueprint = list[i]?.Blueprint;
            if (blueprint != null && blueprint.AssetGuid == g && list[i].IsActive && !list[i].IsDisposed)
            {
                return list[i];
            }
        }
        return null;
    }

    private static BlueprintBuff GetBuffBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (BuffCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintBuff>(g);
        if (value != null)
        {
            BuffCache[g] = value;
        }
        return value;
    }

    private static BlueprintAbility GetAbilityBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (AbilityCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(g);
        if (value != null)
        {
            AbilityCache[g] = value;
        }
        return value;
    }

    private static BlueprintAbilityResource GetResourceBp(BlueprintGuid g)
    {
        if (g == BlueprintGuid.Empty)
        {
            return null;
        }
        if (ResourceCache.TryGetValue(g, out var value))
        {
            return value;
        }
        value = ResourcesLibrary.TryGetBlueprint<BlueprintAbilityResource>(g);
        if (value != null)
        {
            ResourceCache[g] = value;
        }
        return value;
    }

    private static bool HasActiveKind(UnitEntityData unit, string kind)
    {
        return GetOrBuildUnitCache(unit)?.BestByKind.ContainsKey(kind) ?? false;
    }

    private static List<MechanicDef> GetActiveMechs(UnitEntityData unit, string kind)
    {
        UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unit);
        if (orBuildUnitCache != null && orBuildUnitCache.ActiveByKind.TryGetValue(kind, out var value) && value.Count > 0)
        {
            return value;
        }
        return EmptyMechList;
    }

    private static MechanicDef GetBestActiveMech(UnitEntityData unit, string kind)
    {
        UnitMechCache orBuildUnitCache = GetOrBuildUnitCache(unit);
        if (orBuildUnitCache != null && orBuildUnitCache.BestByKind.TryGetValue(kind, out var value))
        {
            return value;
        }
        return null;
    }

    private static bool WeaponMatches(ItemEntityWeapon weapon, MechanicDef m)
    {
        if (weapon?.Blueprint == null || m == null)
        {
            return false;
        }
        if (m.WeaponGuid != BlueprintGuid.Empty)
        {
            return weapon.Blueprint.AssetGuid == m.WeaponGuid;
        }
        return false;
    }

    private static int CurrentRound(UnitEntityData unit)
    {
        if (_tbmRound > 0)
        {
            return _tbmRound;
        }
        TimeSpan timeSpan = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
        double num = Math.Max(0.0, (timeSpan - _combatStartTime).TotalSeconds);
        return 1 + (int)(num / 6.0);
    }

    private static void CheckRoundRollover(UnitEntityData unit)
    {
        int num = CurrentRound(unit);
        if (RoundTracker.TryGetValue(unit, out var value) && value == num)
        {
            return;
        }
        RoundTracker[unit] = num;
        PerRoundFlags.Reset(unit);
        CleaverRoundHits[unit] = 0;
    }

    private static bool ConsumePerRoundFlag(UnitEntityData unit, string key, string slug = null, int index = -1)
    {
        CheckRoundRollover(unit);
        return PerRoundFlags.Add(unit, new PerRoundKey(key, slug, index));
    }

    private static bool IsFirstRound(UnitEntityData unit)
    {
        if (unit == null || !unit.IsInCombat)
        {
            return false;
        }
        if (CombatController.IsInTurnBasedCombat())
        {
            return _tbmRound <= 1;
        }
        return ((Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero) - _combatStartTime).TotalSeconds < 6.0;
    }

    private static StatType GetBestMentalStat(UnitEntityData unit)
    {
        if (unit?.Stats == null)
        {
            return StatType.Charisma;
        }
        int num = unit.Stats.Intelligence;
        int num2 = unit.Stats.Wisdom;
        int num3 = unit.Stats.Charisma;
        if (num3 >= num && num3 >= num2)
        {
            return StatType.Charisma;
        }
        if (num2 < num)
        {
            return StatType.Intelligence;
        }
        return StatType.Wisdom;
    }

    private static int GetBestMentalBonus(UnitEntityData unit)
    {
        StatType bestMentalStat = GetBestMentalStat(unit);
        return (unit?.Stats?.GetStat<ModifiableValueAttributeStat>(bestMentalStat)?.Bonus).GetValueOrDefault();
    }

    private static Buff ApplyTimedBuff(UnitEntityData target, UnitEntityData caster, BlueprintGuid buffGuid, int rounds)
    {
        if (target?.Descriptor == null || buffGuid == BlueprintGuid.Empty)
        {
            return null;
        }
        BlueprintBuff buffBp = GetBuffBp(buffGuid);
        if (buffBp == null)
        {
            return null;
        }
        TimeSpan? duration = ((rounds > 0) ? new TimeSpan?(new Rounds(rounds).Seconds) : null);
        return target.Descriptor.AddBuff(buffBp, caster ?? target, duration);
    }

    private static Buff ApplyOrStackBuff(UnitEntityData target, UnitEntityData caster, BlueprintGuid buffGuid, int maxRanks, int rounds)
    {
        if (target?.Descriptor == null || buffGuid == BlueprintGuid.Empty)
        {
            return null;
        }
        BlueprintBuff buffBp = GetBuffBp(buffGuid);
        if (buffBp == null)
        {
            return null;
        }
        Buff buff = target.Buffs.GetBuff(buffBp);
        if (buff != null)
        {
            if (buff.Rank < maxRanks)
            {
                buff.AddRank();
            }
            if (rounds > 0)
            {
                buff.SetDuration(new Rounds(rounds).Seconds);
            }
            return buff;
        }
        TimeSpan? duration = ((rounds > 0) ? new TimeSpan?(new Rounds(rounds).Seconds) : null);
        return target.Descriptor.AddBuff(buffBp, caster ?? target, duration);
    }

    private static void RecordTrackedMod(UnitEntityData unit, ModifiableValue stat, ModifiableValue.Modifier mod, string tag, TimeSpan? dur)
    {
        if (!(unit == null) && stat != null && mod != null)
        {
            if (!UnitTrackedMods.TryGetValue(unit, out var value))
            {
                value = (UnitTrackedMods[unit] = new List<TrackedModifier>());
            }
            DateTime? expireGameTime = (dur.HasValue ? new DateTime?(new DateTime(((Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero) + dur.Value).Ticks)) : null);
            value.Add(new TrackedModifier
            {
                Stat = stat,
                Mod = mod,
                ExpireGameTime = expireGameTime,
                Tag = tag
            });
        }
    }

    private static void RemoveTrackedByTag(UnitEntityData unit, string tag)
    {
        if (unit == null || !UnitTrackedMods.TryGetValue(unit, out var value))
        {
            return;
        }
        for (int num = value.Count - 1; num >= 0; num--)
        {
            if (value[num].Tag == tag)
            {
                try
                {
                    value[num].Stat?.RemoveModifier(value[num].Mod);
                }
                catch
                {
                }
                value.RemoveAt(num);
            }
        }
    }

    internal static void CleanupExpiredTrackedMods(UnitEntityData unit)
    {
        if (unit == null || !UnitTrackedMods.TryGetValue(unit, out var value))
        {
            return;
        }
        long ticks = (Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero).Ticks;
        for (int num = value.Count - 1; num >= 0; num--)
        {
            if (value[num].ExpireGameTime.HasValue && ticks >= value[num].ExpireGameTime.Value.Ticks)
            {
                try
                {
                    value[num].Stat?.RemoveModifier(value[num].Mod);
                }
                catch
                {
                }
                value.RemoveAt(num);
            }
        }
    }

    internal static void GrantTempHp(UnitEntityData unit, int amount, string tag)
    {
        if (unit?.Stats == null || amount <= 0) return;
        CleanupExpiredTrackedMods(unit);
        if (UnitTrackedMods.TryGetValue(unit, out var entries) &&
            TemporaryHealth.Renew(entries, tag, amount, (int)unit.Stats.TemporaryHitPoints,
                Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero)) return;
        RemoveTrackedByTag(unit, tag);
        var mod = unit.Stats.TemporaryHitPoints.AddModifier(amount, ModifierDescriptor.UntypedStackable);
        RecordTrackedMod(unit, unit.Stats.TemporaryHitPoints, mod, tag, TemporaryHealth.Duration(tag));
    }

    private static void TriggerSafeAutoSpell(UnitEntityData caster, UnitEntityData target, BlueprintAbility spell, int cl, int dc, SpellSchool? schoolOverride = null)
    {
        if (caster == null || target == null || spell == null || _inAutoSpell)
        {
            return;
        }
        _inAutoSpell = true;
        _overrideAutoCl = cl;
        _overrideAutoDc = dc;
        _overrideAutoSchool = schoolOverride;
        try
        {
            AbilityData abilityData = new AbilityData(spell, caster.Descriptor)
            {
                OverrideCasterLevel = cl,
                OverrideDC = dc,
                IsChildSpell = true
            };
            if (abilityData.CanTarget(target))
            {
                Rulebook.Trigger(new RuleCastSpell(abilityData, target)
                {
                    IsDuplicateSpellApplied = true
                });
            }
        }
        catch (Exception ex)
        {
            ModEntry entry = _entry;
            if (entry != null)
            {
                ModLogger logger = entry.Logger;
                if (logger != null)
                {
                    logger.Warning("EquipmentMechanics auto spell error: " + ex.Message);
                }
            }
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
        {
            return;
        }
        _inExtraAttack = true;
        try
        {
            Rulebook.Trigger(new RuleAttackWithWeapon(attacker, target, weapon, 0)
            {
                ExtraAttack = true,
                IsFirstAttack = false,
                IsFullAttack = false
            });
        }
        catch (Exception ex)
        {
            ModEntry entry = _entry;
            if (entry != null)
            {
                ModLogger logger = entry.Logger;
                if (logger != null)
                {
                    logger.Warning("EquipmentMechanics extra attack error: " + ex.Message);
                }
            }
        }
        finally
        {
            _inExtraAttack = false;
        }
    }

    private static void RestoreAllPerCombatResources()
    {
        if (_data == null || AllPerCombatResourceGuids.Count == 0)
        {
            return;
        }
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null)
        {
            return;
        }
        for (int i = 0; i < AllPerCombatResourceGuids.Count; i++)
        {
            BlueprintAbilityResource resourceBp = GetResourceBp(AllPerCombatResourceGuids[i]);
            if (resourceBp == null)
            {
                continue;
            }
            for (int j = 0; j < list.Count; j++)
            {
                UnitEntityData unitEntityData = list[j];
                if (unitEntityData?.Resources != null && unitEntityData.Resources.ContainsResource(resourceBp))
                {
                    unitEntityData.Resources.Restore(resourceBp);
                }
            }
        }
    }

    public void HandlePartyCombatStateChanged(bool inCombat)
    {
        if (!Main.Enabled)
        {
            return;
        }
        _combatId++;
        _tbmRound = (CombatController.IsInTurnBasedCombat() ? 1 : 0);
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
            foreach (KeyValuePair<UnitEntityData, SoulState> soulState in SoulStates)
            {
                TryRedeemSoulreaver(soulState.Key, soulState.Value, settling: true);
                soulState.Value.Charges = 0;
                soulState.Value.CombatCount = 0;
                soulState.Value.LastChargeRound = -1;
            }
            PerCombatCounts.Clear();
            RestoreAllPerCombatResources();
            RemoveCooldownBuffs(rest: false);
            return;
        }
        PerCombatCounts.Clear();
        foreach (SoulState value in SoulStates.Values)
        {
            value.Charges = 0;
            value.CombatCount = 0;
            value.LastChargeRound = -1;
        }
    }

    public void HandleSurpriseRoundStarted()
    {
        _tbmRound = 0;
    }

    public void HandleRoundStarted(int round)
    {
        _tbmRound = round;
    }

    public void HandleTurnStarted(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null)
        {
            return;
        }
        if (unit.IsPlayerFaction)
        {
            CheckRoundRollover(unit);
        }
        CleanupExpiredTrackedMods(unit);
        if (unit.IsInCombat)
        {
            PartyAuraIndex partyAuraIndex = EnsurePartyAuras();
            if (partyAuraIndex.HasWhistleDrain && partyAuraIndex.BestWhistleDrain != null && HasWhistleBleed(unit))
            {
                MechanicDef bestWhistleDrain = partyAuraIndex.BestWhistleDrain;
                ApplyOrStackBuff(unit, partyAuraIndex.WhistleDrainCaster ?? unit, bestWhistleDrain.BuffGuid, bestWhistleDrain.Int("max_ranks", 2), bestWhistleDrain.Int("rounds", 4));
            }
        }
    }

    public void HandleUnitControlChanged(UnitEntityData unit)
    {
    }

    public void HandleUnitNotSurprised(UnitEntityData unit, RuleSkillCheck perceptionCheck)
    {
    }

    public void HandleUnitRest(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null)
        {
            return;
        }
        WitheringDomain.Rest(unit);
        ChainCasting.Rest(unit);
        if (DailyCounts.Count > 0)
        {
            List<(UnitEntityData, string)> list = null;
            foreach (var key in DailyCounts.Keys)
            {
                if (key.unit == unit)
                {
                    if (list == null)
                    {
                        list = new List<(UnitEntityData, string)>();
                    }
                    list.Add(key);
                }
            }
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DailyCounts.Remove(list[i]);
                }
            }
        }
        if (SoulStates.TryGetValue(unit, out var value))
        {
            value.Charges = 0;
            value.CombatCount = 0;
            value.DailyUsed.Clear();
        }
        RestoreAllPerCombatResources();
        RemoveCooldownBuffs(rest: true);
    }

    private static void RemoveCooldownBuffs(bool rest)
    {
        List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
        if (list == null || AllCooldownBuffGuids.Count == 0)
        {
            return;
        }
        for (int i = 0; i < list.Count; i++)
        {
            UnitEntityData unitEntityData = list[i];
            if (unitEntityData?.Buffs == null)
            {
                continue;
            }
            for (int j = 0; j < AllCooldownBuffGuids.Count; j++)
            {
                BlueprintBuff buffBp = GetBuffBp(AllCooldownBuffGuids[j]);
                if (buffBp != null && unitEntityData.Buffs.GetBuff(buffBp) != null)
                {
                    GameHelper.RemoveBuff(unitEntityData, buffBp);
                }
            }
        }
    }

    public void HandleUnitSpawned(UnitEntityData unit)
    {
        if (Main.Enabled && !(unit == null) && (unit.IsPlayerFaction || IsFriendlySummon(unit)))
        {
            SyncUnitOrSummon(unit);
            SyncUndeadUnitBonuses(unit);
        }
    }

    public void HandleBuffDidAdded(Buff buff)
    {
        if (!Main.Enabled || buff?.Owner?.Unit == null || buff.Context == null || ExtendedBuffsGuard.Contains(buff))
        {
            return;
        }
        UnitEntityData unit = buff.Owner.Unit;
        UnitEntityData maybeCaster = buff.Context.MaybeCaster;
        if (buff.Blueprint != null && OverchargeEffectByGuid.TryGetValue(buff.Blueprint.AssetGuid, out var value))
        {
            int num = value.Int("tier", 3);
            if (num < 5)
            {
                UnitEntityData item = maybeCaster ?? unit;
                (UnitEntityData, int) key = (item, num);
                if (!OverchargeBeneficiaries.TryGetValue(key, out var value2))
                {
                    value2 = (OverchargeBeneficiaries[key] = new HashSet<UnitEntityData>());
                }
                value2.Add(unit);
            }
        }
        if (buff.Blueprint != null && OverchargeCarrierByGuid.TryGetValue(buff.Blueprint.AssetGuid, out var value3))
        {
            int num2 = value3.Int("tier", 3);
            if (num2 < 5)
            {
                (UnitEntityData, int) key2 = (unit, num2);
                if (!OverchargeBeneficiaries.TryGetValue(key2, out var value4))
                {
                    value4 = (OverchargeBeneficiaries[key2] = new HashSet<UnitEntityData>());
                }
                value4.Add(unit);
            }
        }
        if ((!buff.Blueprint.IsFromSpell || maybeCaster == null || unit.IsEnemy(maybeCaster)) && IsStrongControlBuff(buff))
        {
            MechanicDef bestActiveMech = GetBestActiveMech(unit, "iron_feather_downgrade");
            if (bestActiveMech != null)
            {
                int num3 = bestActiveMech.Int("max_per_combat", 2);
                PerCombatCounts.TryGetValue((unit, "fe_downgrade"), out var value5);
                if (value5 < num3)
                {
                    PerCombatCounts[(unit, "fe_downgrade")] = value5 + 1;
                    BlueprintGuid buffGuid = bestActiveMech.GuidField("staggered_buff");
                    buff.Remove();
                    ApplyTimedBuff(unit, unit, buffGuid, 1);
                    return;
                }
            }
        }
        if (maybeCaster != null && buff.Context.SourceAbility != null && !buff.IsPermanent && buff.TimeLeft > TimeSpan.Zero && maybeCaster.IsAlly(unit) && IsHelpfulBuffSpell(buff.Context.SourceAbility, buff))
        {
            float num4 = 1f;
            if (HasActiveKind(maybeCaster, "sar_double_duration"))
            {
                num4 = 2f;
            }
            else
            {
                MechanicDef bestActiveMech2 = GetBestActiveMech(maybeCaster, "dirge_hymn");
                if (bestActiveMech2 != null && bestActiveMech2.Stage >= 2 && SupportWhitelistSpellGuids.Contains(buff.Context.SourceAbility.AssetGuid))
                {
                    num4 = 1.5f;
                }
            }
            if (num4 > 1.05f)
            {
                ExtendedBuffsGuard.Add(buff);
                try
                {
                    TimeSpan dt = TimeSpan.FromSeconds(buff.TimeLeft.TotalSeconds * (double)(num4 - 1f));
                    buff.IncreaseDuration(dt);
                }
                finally
                {
                    ExtendedBuffsGuard.Remove(buff);
                }
            }
        }
        if (maybeCaster != null && maybeCaster != unit && maybeCaster.IsEnemy(unit) && buff.Context.SourceAbility != null && IsControlOrDebuff(buff))
        {
            MechanicDef bestActiveMech3 = GetBestActiveMech(maybeCaster, "soul_slot_refund");
            if (bestActiveMech3 != null)
            {
                RegisterSoulreaverTrigger(maybeCaster, bestActiveMech3);
            }
        }
    }

    public void HandleBuffDidRemoved(Buff buff)
    {
        if (buff != null)
        {
            ExtendedBuffsGuard.Remove(buff);
        }
        if (!Main.Enabled || buff?.Blueprint == null || buff.Owner?.Unit == null || !OverchargeCarrierByGuid.TryGetValue(buff.Blueprint.AssetGuid, out var value))
        {
            return;
        }
        int num = value.Int("tier", 3);
        UnitEntityData unit = buff.Owner.Unit;
        (UnitEntityData, int) key = (unit, num);
        if (OverchargeBeneficiaries.TryGetValue(key, out var value2))
        {
            OverchargeBeneficiaries.Remove(key);
        }
        else
        {
            value2 = new HashSet<UnitEntityData> { unit };
        }
        value2.Add(unit);
        if (num >= 5)
        {
            return;
        }
        BlueprintGuid blueprintGuid = value.GuidField("exhaust_buff");
        BlueprintGuid blueprintGuid2 = value.GuidField("fatigue_buff");
        int num2 = value.Int("neg_levels", (num == 3) ? 2 : 0);
        foreach (UnitEntityData item in value2)
        {
            if (item == null || item.Descriptor == null || item.Descriptor.State.IsDead)
            {
                continue;
            }
            try
            {
                switch (num)
                {
                    case 3:
                        if (blueprintGuid != BlueprintGuid.Empty)
                        {
                            ApplyTimedBuff(item, unit, blueprintGuid, 100);
                        }
                        if (num2 > 0)
                        {
                            Rulebook.Trigger(new RuleDrainEnergy(item, item, EnergyDrainType.Temporary, TimeSpan.FromMinutes(10.0), DiceFormula.Zero, num2));
                        }
                        break;
                    case 4:
                        if (blueprintGuid2 != BlueprintGuid.Empty)
                        {
                            ApplyTimedBuff(item, unit, blueprintGuid2, 50);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                ModEntry entry = _entry;
                if (entry != null)
                {
                    ModLogger logger = entry.Logger;
                    if (logger != null)
                    {
                        logger.Warning("Overcharge backlash failed: " + ex.Message);
                    }
                }
            }
        }
    }

    private static bool IsStrongControlBuff(Buff buff)
    {
        if (((buff.Context?.SpellDescriptor ?? SpellDescriptor.None) & (SpellDescriptor.Fear | SpellDescriptor.Compulsion | SpellDescriptor.Daze | SpellDescriptor.Frightened | SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Confusion | SpellDescriptor.Petrified)) != SpellDescriptor.None)
        {
            return true;
        }
        string text = buff.Blueprint?.name ?? "";
        if (text.IndexOf("Stun", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Paraly", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Daze", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Dominate", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Confus", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text.IndexOf("Hold", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return true;
    }

    private static bool IsControlOrDebuff(Buff buff)
    {
        if (((buff.Context?.SpellDescriptor ?? SpellDescriptor.None) & (SpellDescriptor.MindAffecting | SpellDescriptor.Fear | SpellDescriptor.Compulsion | SpellDescriptor.Charm | SpellDescriptor.Daze | SpellDescriptor.Shaken | SpellDescriptor.Frightened | SpellDescriptor.Stun | SpellDescriptor.Paralysis | SpellDescriptor.Confusion | SpellDescriptor.NegativeEmotion)) != SpellDescriptor.None)
        {
            return true;
        }
        if (buff.Blueprint != null)
        {
            return !buff.Context.SourceAbility.NotOffensive;
        }
        return false;
    }

    private static bool IsHelpfulBuffSpell(BlueprintAbility abil, Buff buff = null)
    {
        if (abil == null || abil.Type != 0)
        {
            return false;
        }
        if (SupportWhitelistSpellGuids.Contains(abil.AssetGuid))
        {
            return true;
        }
        if (abil.EffectOnAlly != AbilityEffectOnUnit.Helpful)
        {
            return abil.NotOffensive;
        }
        return true;
    }

    public void OnEventAboutToTrigger(RuleCalculateAbilityParams evt)
    {
        if (!Main.Enabled || evt?.Initiator == null)
        {
            return;
        }
        if (_inAutoSpell)
        {
            if (_overrideAutoCl.HasValue)
            {
                evt.ReplaceCasterLevel = _overrideAutoCl.Value;
            }
            if (_overrideAutoDc.HasValue)
            {
                evt.ReplaceDC = _overrideAutoDc.Value;
            }
            return;
        }
        DynamicAbilityDef dynamicAbilityDef = ResolveDynamicAbility(evt);
        if (dynamicAbilityDef != null)
        {
            if (dynamicAbilityDef.ClMode == "dyn")
            {
                evt.ReplaceCasterLevel = Math.Max(1, evt.Initiator.Descriptor.Progression.CharacterLevel + dynamicAbilityDef.ClBonus);
            }
            if (dynamicAbilityDef.DcMode == "dyn")
            {
                evt.ReplaceDC = null;
                evt.ReplaceStat = GetBestMentalStat(evt.Initiator);
                if (dynamicAbilityDef.DcBonus != 0)
                {
                    evt.AddBonusDC(dynamicAbilityDef.DcBonus);
                }
                if (!evt.ReplaceSpellLevel.HasValue && dynamicAbilityDef.SpellLevel >= 0)
                {
                    evt.ReplaceSpellLevel = dynamicAbilityDef.SpellLevel;
                }
            }
        }
        UnitEntityData initiator = evt.Initiator;
        if (evt.Spell != null && evt.Spell.Type == AbilityType.Spell && (evt.Spell.AvailableMetamagic & Metamagic.Empower) != 0 && !evt.HasMetamagic(Metamagic.Empower) && IsRoseEmpowerSpell(evt.Spell))
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "rose_school_pen");
            if (bestActiveMech != null && bestActiveMech.Bool("empower"))
            {
                evt.AddMetamagic(Metamagic.Empower);
            }
        }
        if (evt.Spell == null || !IsSummoningSpell(evt.Spell))
        {
            return;
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "summon_max_3");
        if (bestActiveMech2 != null)
        {
            PerCombatCounts.TryGetValue((initiator, "summon_max_3"), out var value);
            if (value < bestActiveMech2.Int("max_casts", 3))
            {
                SummonMaxRemaining[initiator] = bestActiveMech2.Int("max_casts", 3) - value;
            }
        }
    }

    private static DynamicAbilityDef ResolveDynamicAbility(RuleCalculateAbilityParams evt)
    {
        if (_data?.DynamicAbilitiesByGuid == null)
        {
            return null;
        }
        if (evt.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(evt.Blueprint.AssetGuid, out var value))
        {
            return value;
        }
        AbilityData abilityData = evt.AbilityData;
        int num = 0;
        while (abilityData != null && num++ < 6)
        {
            if (abilityData.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(abilityData.Blueprint.AssetGuid, out var value2))
            {
                return value2;
            }
            if (abilityData.Fact?.Blueprint != null && _data.DynamicAbilitiesByGuid.TryGetValue(abilityData.Fact.Blueprint.AssetGuid, out var value3))
            {
                return value3;
            }
            abilityData = abilityData.ConvertedFrom;
        }
        return null;
    }

    private static bool IsSummoningSpell(BlueprintAbility abil)
    {
        if (abil == null)
        {
            return false;
        }
        if ((abil.SpellDescriptor & SpellDescriptor.Summoning) != SpellDescriptor.None)
        {
            return true;
        }
        string text = abil.name ?? "";
        if (text.IndexOf("Summon", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text.IndexOf("AnimateDead", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return true;
    }

    private static bool IsRoseSchoolSpell(BlueprintAbility abil)
    {
        if (abil == null)
        {
            return false;
        }
        SpellSchool school = abil.School;
        if (school != SpellSchool.Abjuration && school != SpellSchool.Transmutation)
        {
            return school == SpellSchool.Illusion;
        }
        return true;
    }

    private static bool IsRoseEmpowerSpell(BlueprintAbility abil)
    {
        if (abil == null)
        {
            return false;
        }
        if (IsRoseSchoolSpell(abil))
        {
            return true;
        }
        return (abil.SpellDescriptor & (SpellDescriptor.Cure | SpellDescriptor.RestoreHP)) != 0;
    }

    private static bool IsRoseCleanseCondition(UnitCondition cond)
    {
        if (cond != UnitCondition.Frightened && cond != UnitCondition.Shaken && cond != UnitCondition.Cowering && cond != UnitCondition.Fatigued && cond != UnitCondition.Exhausted && cond != UnitCondition.Sickened && cond != UnitCondition.Nauseated)
        {
            return cond == UnitCondition.Dazed;
        }
        return true;
    }

    private static void TryCleanseRoseConditions(UnitEntityData target)
    {
        if (target == null || target.Descriptor == null || target.Descriptor.State.IsDead || !target.IsPlayerFaction)
        {
            return;
        }
        double valueOrDefault = (Game.Instance?.TimeController?.GameTime.TotalSeconds).GetValueOrDefault();
        if (RoseCleanseLastTime.TryGetValue(target, out var value) && valueOrDefault - value < 6.0 && valueOrDefault >= value)
        {
            return;
        }
        RoseCleanseBuffer.Clear();
        List<Buff> list = target.Buffs?.RawFacts;
        if (list != null)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Buff buff = list[i];
                if (buff == null || !buff.Active || buff.Blueprint == null)
                {
                    continue;
                }
                bool flag = ((buff.Context?.SpellDescriptor ?? SpellDescriptor.None) & (SpellDescriptor.Fear | SpellDescriptor.Daze | SpellDescriptor.Sickened | SpellDescriptor.Shaken | SpellDescriptor.Fatigue | SpellDescriptor.Nauseated | SpellDescriptor.Frightened | SpellDescriptor.Exhausted)) != SpellDescriptor.None || (buff.Blueprint.SpellDescriptor & (SpellDescriptor.Fear | SpellDescriptor.Daze | SpellDescriptor.Sickened | SpellDescriptor.Shaken | SpellDescriptor.Fatigue | SpellDescriptor.Nauseated | SpellDescriptor.Frightened | SpellDescriptor.Exhausted)) != 0;
                if (!flag)
                {
                    BlueprintComponent[] componentsArray = buff.Blueprint.ComponentsArray;
                    if (componentsArray != null)
                    {
                        for (int j = 0; j < componentsArray.Length; j++)
                        {
                            if (componentsArray[j] is AddCondition addCondition && IsRoseCleanseCondition(addCondition.Condition))
                            {
                                flag = true;
                                break;
                            }
                        }
                    }
                }
                if (flag)
                {
                    RoseCleanseBuffer.Add(buff);
                }
            }
        }
        bool flag2 = RoseCleanseBuffer.Count > 0;
        for (int k = 0; k < RoseCleanseBuffer.Count; k++)
        {
            RoseCleanseBuffer[k].Remove();
        }
        RoseCleanseBuffer.Clear();
        UnitState state = target.Descriptor.State;
        if (state.HasCondition(UnitCondition.Frightened) || state.HasCondition(UnitCondition.Shaken) || state.HasCondition(UnitCondition.Cowering) || state.HasCondition(UnitCondition.Fatigued) || state.HasCondition(UnitCondition.Exhausted) || state.HasCondition(UnitCondition.Sickened) || state.HasCondition(UnitCondition.Nauseated) || state.HasCondition(UnitCondition.Dazed))
        {
            state.RemoveConditionAll(UnitCondition.Frightened);
            state.RemoveConditionAll(UnitCondition.Shaken);
            state.RemoveConditionAll(UnitCondition.Cowering);
            state.RemoveConditionAll(UnitCondition.Fatigued);
            state.RemoveConditionAll(UnitCondition.Exhausted);
            state.RemoveConditionAll(UnitCondition.Sickened);
            state.RemoveConditionAll(UnitCondition.Nauseated);
            state.RemoveConditionAll(UnitCondition.Dazed);
            flag2 = true;
        }
        if (flag2)
        {
            RoseCleanseLastTime[target] = valueOrDefault;
        }
    }

    public void OnEventAboutToTrigger(RuleApplyMetamagic evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null) && evt.Spell != null && (evt.Spell.SpellDescriptor & SpellDescriptor.Fire) != SpellDescriptor.None && HasActiveKind(evt.Initiator, "urgash_fire_meta_cost") && (evt.AppliedMetamagics.Contains(Metamagic.Empower) || evt.AppliedMetamagics.Contains(Metamagic.Maximize)))
        {
            evt.ReduceCost(1);
        }
    }

    public void OnEventAboutToTrigger(RuleCheckConcentration evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null) && HasActiveKind(evt.Initiator, "cast_no_interrupt"))
        {
            evt.CustomDC = -999;
        }
    }

    public void OnEventAboutToTrigger(RuleSpellResistanceCheck evt)
    {
        if (!Main.Enabled || evt?.Initiator == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if (evt.Ability != null && evt.Ability.Type == AbilityType.Spell && IsRoseSchoolSpell(evt.Ability))
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "rose_school_pen");
            if (bestActiveMech != null)
            {
                evt.AddSpellPenetration(bestActiveMech.Int("pen", 1));
            }
        }
        if (!(evt.Target != null) || !EnsurePartyAuras().HasAnyCursedSword || _data == null || !_data.MechanicsByKind.TryGetValue("cursed_sword_strike", out var value))
        {
            return;
        }
        for (int i = 0; i < value.Count; i++)
        {
            MechanicDef mechanicDef = value[i];
            BlueprintBuff buffBp = GetBuffBp(mechanicDef.BuffGuid);
            if (buffBp != null && evt.Target.Buffs.GetBuff(buffBp) != null)
            {
                evt.AddSpellPenetration(mechanicDef.Int("sr_penalty", 4));
                break;
            }
        }
    }

    public void OnEventAboutToTrigger(RuleDispelMagic evt)
    {
        if (!Main.Enabled || evt?.Initiator == null)
        {
            return;
        }
        MechanicDef bestActiveMech = GetBestActiveMech(evt.Initiator, "cleansing_break_cl");
        if (bestActiveMech == null)
        {
            return;
        }
        BlueprintAbility blueprintAbility = evt.Reason?.Ability?.Blueprint ?? evt.Context?.SourceAbility;
        if (blueprintAbility != null && (blueprintAbility.name.IndexOf("BreakEnchantment", StringComparison.OrdinalIgnoreCase) >= 0 || blueprintAbility.name.IndexOf("cleansing", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            evt.MaxCasterLevel = null;
            int num = bestActiveMech.Int("cl", 18);
            int num2 = evt.Reason?.Context?.Params?.CasterLevel ?? evt.Initiator.Descriptor.Progression.CharacterLevel;
            if (num > num2)
            {
                evt.Bonus += num - num2;
            }
        }
    }

    public void OnEventAboutToTrigger(RuleSavingThrow evt)
    {
        if (!Main.Enabled || evt?.Initiator == null)
        {
            return;
        }
        var source = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        var enemy = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
        if (evt.Initiator.IsPlayerFaction && source?.Type == AbilityType.Spell &&
            enemy != null && enemy.IsEnemy(evt.Initiator))
        {
            var save = GetBestActiveMech(evt.Initiator, "spell_save_bonus");
            if (save != null)
                evt.AddModifier(save.Int("bonus", 2), GetUnitFact(evt.Initiator, save.FeatureGuid), ModifierDescriptor.Insight);
        }
        if (_inAutoSpell && _overrideAutoDc.HasValue)
        {
            int num = _overrideAutoDc.Value - evt.DifficultyClass;
            if (num != 0)
            {
                evt.AddBonusDC(num);
            }
            return;
        }
        UnitEntityData unitEntityData = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
        BlueprintScriptableObject blueprintScriptableObject = evt.Reason?.Fact?.Blueprint ?? evt.Reason?.Context?.AssociatedBlueprint;
        if (unitEntityData != null && blueprintScriptableObject != null && evt.Type == SavingThrowType.Will && evt.DifficultyClass == 25)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(unitEntityData, "nameless_dispel_dyn_dc");
            if (bestActiveMech != null && blueprintScriptableObject.AssetGuid == bestActiveMech.FeatureGuid)
            {
                int num2 = ComputeDynamicIllusionDc(unitEntityData);
                evt.AddBonusDC(num2 - evt.DifficultyClass);
            }
        }
    }

    public void OnEventDidTrigger(RuleSavingThrow evt)
    {
        if (!Main.Enabled || evt?.Initiator == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData unitEntityData = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
        BlueprintAbility blueprintAbility = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (unitEntityData == null || blueprintAbility == null || !unitEntityData.IsEnemy(initiator))
        {
            return;
        }
        if ((blueprintAbility.SpellDescriptor & SpellDescriptor.Sonic) != SpellDescriptor.None)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(unitEntityData, "apply_buff_on_sonic_spell");
            if (bestActiveMech != null)
            {
                ApplyTimedBuff(initiator, unitEntityData, bestActiveMech.BuffGuid, bestActiveMech.Int("rounds", 2));
            }
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(unitEntityData, "nether_ray_no_save");
        if (bestActiveMech2 != null && (blueprintAbility.AssetGuid == bestActiveMech2.GuidField("ray_guid") || blueprintAbility.name.IndexOf("RayOfEnfeeblement", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            ApplyTimedBuff(initiator, unitEntityData, bestActiveMech2.BuffGuid, bestActiveMech2.Int("rounds", 3));
        }
        if (blueprintAbility.School == SpellSchool.Necromancy || blueprintAbility.School == SpellSchool.Illusion || blueprintAbility.School == SpellSchool.Enchantment)
        {
            MechanicDef bestActiveMech3 = GetBestActiveMech(unitEntityData, "soulreaver_shock");
            if (bestActiveMech3 != null)
            {
                ApplyTimedBuff(initiator, unitEntityData, bestActiveMech3.BuffGuid, bestActiveMech3.Int("rounds", 2));
            }
        }
        if (!_inExtraDamage && evt.Reason?.Context != null && unitEntityData.IsPlayerFaction && unitEntityData.IsEnemy(initiator) && blueprintAbility.Type == AbilityType.Spell && (blueprintAbility.School == SpellSchool.Necromancy || blueprintAbility.School == SpellSchool.Conjuration))
        {
            MechanicDef bestActiveMech4 = GetBestActiveMech(unitEntityData, "lich_4pc_spell_surge");
            if (bestActiveMech4 != null && Lich4pcSurgeTriggered.Add((evt.Reason.Context, initiator)))
            {
                int num = evt.Reason.Context.Params?.CasterLevel ?? unitEntityData.Descriptor.Progression.CharacterLevel;
                if (num <= 0)
                {
                    num = unitEntityData.Descriptor.Progression.CharacterLevel;
                }
                int rollsCount = Math.Max(1, num * bestActiveMech4.Int("dice_per_cl", 1));
                _inExtraDamage = true;
                try
                {
                    EnergyDamage damage = new EnergyDamage(new DiceFormula(rollsCount, DiceType.D6), 0, DamageEnergyType.Unholy);
                    Rulebook.Trigger(new RuleDealDamage(unitEntityData, initiator, damage));
                }
                finally
                {
                    _inExtraDamage = false;
                }
            }
        }
        if (!evt.Success)
        {
            return;
        }
        MechanicDef bestActiveMech5 = GetBestActiveMech(unitEntityData, "oblivion_fail_ac_2");
        if (bestActiveMech5 != null)
        {
            ApplyTimedBuff(initiator, unitEntityData, bestActiveMech5.BuffGuid, bestActiveMech5.Int("rounds", 3));
        }
        if (blueprintAbility.School != SpellSchool.Illusion || (blueprintAbility.SpellDescriptor & SpellDescriptor.Death) == SpellDescriptor.None)
        {
            return;
        }
        MechanicDef bestActiveMech6 = GetBestActiveMech(unitEntityData, "nameless_illusion_backlash");
        if (bestActiveMech6 == null || _inExtraDamage)
        {
            return;
        }
        _inExtraDamage = true;
        try
        {
            DirectDamage damage2 = new DirectDamage(new DiceFormula(bestActiveMech6.Int("dice", 4), DiceType.D6));
            Rulebook.Trigger(new RuleDealDamage(unitEntityData, initiator, damage2));
        }
        finally
        {
            _inExtraDamage = false;
        }
    }

    private static int ComputeDynamicIllusionDc(UnitEntityData caster)
    {
        BlueprintAbility abilityBp = GetAbilityBp(WeirdSpellGuid);
        if (abilityBp != null)
        {
            return Rulebook.Trigger(new RuleCalculateAbilityParams(caster, abilityBp, null)
            {
                ReplaceSpellLevel = 9,
                ReplaceStat = GetBestMentalStat(caster)
            }).Result.DC;
        }
        return 19 + GetBestMentalBonus(caster);
    }

    public void OnEventAboutToTrigger(RuleCastSpell evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Spell?.Blueprint == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        if (!IsSummoningSpell(evt.Spell.Blueprint) || !SummonMaxRemaining.ContainsKey(initiator))
        {
            return;
        }
        MechanicDef bestActiveMech = GetBestActiveMech(initiator, "summon_max_3");
        if (bestActiveMech == null)
        {
            return;
        }
        PerCombatCounts.TryGetValue((initiator, "summon_max_3"), out var value);
        if (value < bestActiveMech.Int("max_casts", 3))
        {
            PerCombatCounts[(initiator, "summon_max_3")] = value + 1;
            if (evt.Context != null)
            {
                SummonMaximizeContexts[evt.Context] = true;
            }
        }
    }

    public void OnEventDidTrigger(RuleCastSpell evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Spell?.Blueprint == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        BlueprintAbility blueprint = evt.Spell.Blueprint;
        BlueprintAbility blueprintAbility = evt.Spell.ConvertedFrom?.Blueprint ?? blueprint;
        if (AshStormAbilityGuids.Contains(blueprint.AssetGuid) || AshStormAbilityGuids.Contains(blueprintAbility.AssetGuid))
        {
            ExecuteAshDragonStorm(initiator);
        }
        else
        {
            if (_inAutoSpell)
            {
                return;
            }
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "rose_school_pen");
            if (bestActiveMech != null && bestActiveMech.Bool("cleanse") && blueprint.Type == AbilityType.Spell && IsHelpfulBuffSpell(blueprint))
            {
                UnitEntityData unitEntityData = evt.SpellTarget?.Unit;
                if (unitEntityData != null && unitEntityData.IsPlayerFaction)
                {
                    TryCleanseRoseConditions(unitEntityData);
                }
                else
                {
                    float meters = 30.Feet().Meters;
                    foreach (UnitEntityData item in GameHelper.GetTargetsAround(initiator.Position, meters, checkLOS: false))
                    {
                        if (item != null && item.IsPlayerFaction && !item.Descriptor.State.IsDead)
                        {
                            TryCleanseRoseConditions(item);
                        }
                    }
                }
            }
            if (IsHelpfulBuffSpell(blueprint))
            {
                MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "dirge_hymn");
                if (bestActiveMech2 != null)
                {
                    float meters2 = bestActiveMech2.Int("radius", 30).Feet().Meters;
                    int rounds = bestActiveMech2.Int("rounds", 3);
                    BlueprintGuid buffGuid = bestActiveMech2.GuidField("ally_buff");
                    BlueprintGuid blueprintGuid = bestActiveMech2.GuidField("enemy_buff");
                    int num = bestActiveMech2.Int("temp_hp");
                    foreach (UnitEntityData item2 in GameHelper.GetTargetsAround(initiator.Position, meters2, checkLOS: false))
                    {
                        if (item2.Descriptor.State.IsDead)
                        {
                            continue;
                        }
                        if (initiator.IsAlly(item2))
                        {
                            ApplyTimedBuff(item2, initiator, buffGuid, rounds);
                            if (num > 0)
                            {
                                GrantTempHp(item2, num, "DirgeTempHp");
                            }
                        }
                        else if (initiator.IsEnemy(item2) && blueprintGuid != BlueprintGuid.Empty)
                        {
                            ApplyTimedBuff(item2, initiator, blueprintGuid, rounds);
                        }
                    }
                }
                MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "sar_team_shield_15");
                if (bestActiveMech3 != null)
                {
                    float meters3 = bestActiveMech3.Int("radius", 30).Feet().Meters;
                    int amount = bestActiveMech3.Int("amount", 15);
                    foreach (UnitEntityData item3 in GameHelper.GetTargetsAround(initiator.Position, meters3, checkLOS: false))
                    {
                        if (!item3.Descriptor.State.IsDead && initiator.IsAlly(item3))
                        {
                            GrantTempHp(item3, amount, "SarTeamShield");
                        }
                    }
                }
            }
            if (initiator.IsPlayerFaction && blueprint.Type == AbilityType.Spell && (blueprint.School == SpellSchool.Necromancy || blueprint.School == SpellSchool.Conjuration) && (blueprint.CanTargetEnemies || blueprint.CanTargetPoint))
            {
                MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "lich_4pc_spell_surge");
                if (bestActiveMech4 != null)
                {
                    int characterLevel = initiator.Descriptor.Progression.CharacterLevel;
                    int amount2 = bestActiveMech4.Int("temp_base", 40) + characterLevel * bestActiveMech4.Int("temp_per_lv", 3);
                    GrantTempHp(initiator, amount2, "Lich4pcShield");
                }
            }

        }
    }

    private static void ExecuteAshDragonStorm(UnitEntityData caster)
    {
        MechanicDef bestActiveMech = GetBestActiveMech(caster, "ash_dragon_storm");
        if (bestActiveMech == null || _inExtraDamage)
        {
            return;
        }
        bestActiveMech.Int("cl", 20);
        int difficultyClass = bestActiveMech.Int("dc", 32);
        BlueprintGuid buffGuid = bestActiveMech.GuidField("vuln_buff");
        BlueprintGuid buffGuid2 = bestActiveMech.GuidField("blind_buff");
        Vector3 forward = caster.OrientationDirection;
        float meters = 30.Feet().Meters;
        using var targets = CombatBuffer<UnitEntityData>.Rent();
        var list = targets.Items;
        foreach (var u in GameHelper.GetTargetsAround(caster.Position, meters, checkLOS: false))
            if (u != null && !u.Descriptor.State.IsDead && !caster.IsAlly(u) && caster.IsEnemy(u) &&
                (u.DistanceTo(caster.Position) <= 5.Feet().Meters || Vector3.Dot((u.Position - caster.Position).normalized, forward) >= 0.45f))
                list.Add(u);
        _inExtraDamage = true;
        try
        {
            foreach (UnitEntityData item in list)
            {
                RuleSavingThrow ruleSavingThrow = new RuleSavingThrow(item, SavingThrowType.Reflex, difficultyClass);
                Rulebook.Trigger(ruleSavingThrow);
                EnergyDamage damage = new EnergyDamage(new DiceFormula(15, DiceType.D6), 0, DamageEnergyType.Fire)
                {
                    IgnoreReduction = true,
                    IgnoreImmunities = true
                };
                Rulebook.Trigger(new RuleDealDamage(caster, item, damage)
                {
                    HalfBecauseSavingThrow = ruleSavingThrow.Success
                });
                ApplyTimedBuff(item, caster, buffGuid, 3);
                if (!ruleSavingThrow.Success)
                {
                    ApplyTimedBuff(item, caster, buffGuid2, 3);
                }
            }
        }
        finally
        {
            _inExtraDamage = false;
        }
    }

    private static void DealForceAoe(UnitEntityData caster, Vector3 center, int radiusFeet, int diceCount)
    {
        if (caster == null || _inExtraDamage || diceCount <= 0)
        {
            return;
        }
        _inExtraDamage = true;
        try
        {
            float meters = radiusFeet.Feet().Meters;
            foreach (UnitEntityData item in GameHelper.GetTargetsAround(center, meters, checkLOS: false))
            {
                if (!(item == null) && !item.Descriptor.State.IsDead && !caster.IsAlly(item) && caster.IsEnemy(item))
                {
                    ForceDamage damage = new ForceDamage(new ModifiableDiceFormula(new DiceFormula(diceCount, DiceType.D6)), 0);
                    Rulebook.Trigger(new RuleDealDamage(caster, item, damage));
                }
            }
        }
        finally
        {
            _inExtraDamage = false;
        }
    }

    public void HandleCalculateSummonUnitsCount(MechanicsContext mechanicsContext, ContextDiceValue contextDiceValue, ref int count)
    {
        if (!Main.Enabled || mechanicsContext?.MaybeCaster == null || contextDiceValue == null)
        {
            return;
        }
        UnitEntityData maybeCaster = mechanicsContext.MaybeCaster;
        if (!SummonMaximizeContexts.ContainsKey(mechanicsContext))
        {
            MechanicDef bestActiveMech = GetBestActiveMech(maybeCaster, "summon_max_3");
            if (bestActiveMech == null || mechanicsContext.SourceAbility == null || !IsSummoningSpell(mechanicsContext.SourceAbility))
            {
                return;
            }
            PerCombatCounts.TryGetValue((maybeCaster, "summon_max_3"), out var value);
            if (value > bestActiveMech.Int("max_casts", 3))
            {
                return;
            }
        }
        int num = contextDiceValue.DiceCountValue.Calculate(mechanicsContext);
        int num2 = contextDiceValue.DiceType.Sides();
        int num3 = contextDiceValue.BonusValue.Calculate(mechanicsContext);
        int num4 = num * num2 + num3;
        if (num4 > count)
        {
            count = num4;
        }
    }

    public void OnEventAboutToTrigger(RuleSummonUnit evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null) && evt.Context != null && SummonMaximizeContexts.ContainsKey(evt.Context))
        {
            evt.BonusDuration += evt.Duration;
        }
    }

    public void OnEventDidTrigger(RuleSummonUnit evt)
    {
        if (Main.Enabled && !(evt?.SummonedUnit == null))
        {
            SyncUnitOrSummon(evt.SummonedUnit);
            SyncUndeadUnitBonuses(evt.SummonedUnit);
        }
    }

    private static bool IsFriendlySummon(UnitEntityData unit)
    {
        if (unit?.Descriptor == null || !unit.IsPlayerFaction)
        {
            return false;
        }
        return unit.Descriptor.Get<UnitPartSummonedMonster>() != null;
    }

    internal static bool IsUndeadUnit(UnitEntityData unit)
    {
        if (unit?.Descriptor == null)
        {
            return false;
        }
        BlueprintUnitFact factBp = GetFactBp(UndeadTypeGuid);
        if (factBp != null && unit.Descriptor.HasFact(factBp))
        {
            return true;
        }
        string text = unit.Blueprint?.name ?? "";
        if (text.IndexOf("Skeleton", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Ravener", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("Undead", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return text.IndexOf("Zombie", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        return true;
    }

    private static void PruneInactive<T>(Dictionary<UnitEntityData, T> applied)
    {
        StaleUnitsBuffer.Clear();
        foreach (var unit in applied.Keys)
            if (unit == null || !unit.IsInGame || unit.Descriptor == null || unit.Descriptor.State.IsDead)
                StaleUnitsBuffer.Add(unit);
        foreach (var unit in StaleUnitsBuffer) applied.Remove(unit);
    }

    private static void SyncFriendlyUnits(bool summons, bool undead)
    {
        if (summons) PruneInactive(SummonModsApplied);
        if (undead) PruneInactive(UndeadPartyModsApplied);
        var units = Game.Instance?.State?.Units;
        if (units == null) return;
        foreach (var unit in units)
        {
            if (unit == null || !unit.IsPlayerFaction || unit.Descriptor == null || unit.Descriptor.State.IsDead)
                continue;
            // Each helper retains its own eligibility check for direct spawn events.
            if (summons) SyncUnitOrSummon(unit);
            if (undead) SyncUndeadUnitBonuses(unit);
        }
        if (undead) _restoreUndead = false;
    }

    // The game serializes stat modifiers, but our per-area dictionary is transient.
    private static bool _restoreUndead = true;
    internal const string UndeadSource = "HeroesEquipmentMod.UndeadLord";

    private static bool Unowned(ModifiableValue.Modifier mod) =>
        mod.Source == null && mod.ItemSource == null && mod.SourceComponent == null;

    private static bool LegacyBonus(ModifiableValue stat, int value = 6,
        ModifierDescriptor descriptor = ModifierDescriptor.Profane)
    {
        var mods = stat?.GetModifiers(descriptor);
        if (mods == null) return false;
        foreach (var mod in mods)
            if (Unowned(mod) && mod.ModValue == value) return true;
        return false;
    }

    internal static bool OwnedUndeadBonus(ModifiableValue.Modifier mod) =>
        mod.SourceComponent == UndeadSource && mod.Source == null && mod.ItemSource == null;

    internal static bool KeepUndeadBonus(ModifiableValue.Modifier mod, int amount, bool found) =>
        amount > 0 && mod.ModValue == amount && !found;

    internal static void SyncUndeadStat(ModifiableValue stat, int amount, ModifierDescriptor descriptor, bool adopt)
    {
        if (stat == null) return;
        var mods = stat.GetModifiers(descriptor);
        ModifiableValue.Modifier legacy = null;
        bool found = false;
        if (mods != null)
        {
            for (int i = mods.Count - 1; i >= 0; i--)
            {
                var mod = mods[i];
                if (OwnedUndeadBonus(mod))
                {
                    if (KeepUndeadBonus(mod, amount, found)) found = true;
                    else stat.RemoveModifier(mod);
                }
                else if (adopt && mod.ModValue == amount && Unowned(mod)) legacy = mod;
            }
        }
        if (found || amount <= 0) return;
        if (legacy != null) legacy.SourceComponent = UndeadSource;
        else stat.AddModifier(new ModifiableValue.Modifier
        {
            ModValue = amount, ModDescriptor = descriptor, SourceComponent = UndeadSource
        });
    }

    private static void SyncUndeadUnitBonuses(UnitEntityData unit)
    {
        if (unit?.Descriptor == null || !unit.IsPlayerFaction || !IsUndeadUnit(unit)) return;
        var aura = EnsurePartyAuras();
        int bonus = aura.HasAnyUndeadKing4pc ? 6 : 0;
        int level = IsFriendlySummon(unit) ? aura.MaxUndeadSummonAmuletLv : 0;
        int signature = bonus * 10000 + level;
        bool tracked = UndeadPartyModsApplied.TryGetValue(unit, out var previous);
        if (tracked && previous == signature) return;

        var stats = unit.Stats;
        // Pre-0.3.5.1 saves have no source key. Require the whole undead pattern,
        // never take ownership of an unrelated single +6. Undead may lack CON.
        bool legacy = !tracked && bonus > 0 && LegacyBonus(stats.Strength) && LegacyBonus(stats.Dexterity)
            && LegacyBonus(stats.Intelligence) && LegacyBonus(stats.Wisdom) && LegacyBonus(stats.Charisma);
        int hp = level > 0 ? 30 + level * 2 : 0;
        bool legacySummon = !tracked && level > 0 && LegacyBonus(stats.AdditionalAttackBonus, 4)
            && LegacyBonus(stats.AdditionalDamage, 4) && LegacyBonus(stats.HitPoints, hp, ModifierDescriptor.UntypedStackable);

        SyncUndeadStat(stats.Strength, bonus, ModifierDescriptor.Profane, legacy);
        SyncUndeadStat(stats.Dexterity, bonus, ModifierDescriptor.Profane, legacy);
        SyncUndeadStat(stats.Constitution, bonus, ModifierDescriptor.Profane, legacy);
        SyncUndeadStat(stats.Intelligence, bonus, ModifierDescriptor.Profane, legacy);
        SyncUndeadStat(stats.Wisdom, bonus, ModifierDescriptor.Profane, legacy);
        SyncUndeadStat(stats.Charisma, bonus, ModifierDescriptor.Profane, legacy);
        SyncUndeadStat(stats.HitPoints, hp, ModifierDescriptor.UntypedStackable, legacySummon);
        SyncUndeadStat(stats.AdditionalAttackBonus, level > 0 ? 4 : 0, ModifierDescriptor.Profane, legacySummon);
        SyncUndeadStat(stats.AdditionalDamage, level > 0 ? 4 : 0, ModifierDescriptor.Profane, legacySummon);
        if (signature == 0) UndeadPartyModsApplied.Remove(unit);
        else UndeadPartyModsApplied[unit] = signature;
    }

    private static void AddTrackedStat(List<TrackedModifier> list, ModifiableValue s, int val, ModifierDescriptor desc, string tag)
    {
        if (val > 0 && s != null)
        {
            ModifiableValue.Modifier mod = s.AddModifier(val, desc);
            list.Add(new TrackedModifier
            {
                Stat = s,
                Mod = mod,
                Tag = tag
            });
        }
    }

    private static void SyncUnitOrSummon(UnitEntityData unit)
    {
        if (unit == null || !IsFriendlySummon(unit))
        {
            return;
        }
        UnitEntityData unitEntityData = unit.Descriptor.Get<UnitPartSummonedMonster>()?.Summoner;
        MechanicDef mechanicDef = null;
        if (unitEntityData != null)
        {
            mechanicDef = GetBestActiveMech(unitEntityData, "summon_aura_buff");
        }
        if (mechanicDef == null)
        {
            mechanicDef = EnsurePartyAuras().BestPartySummonAura;
        }
        int num = mechanicDef?.Int("bonus") ?? 0;
        int num2 = mechanicDef?.Int("str_con") ?? 0;
        int num3 = num * 100 + num2;
        if (SummonModsApplied.TryGetValue(unit, out (int, List<TrackedModifier>) value))
        {
            if (value.Item1 == num3)
            {
                return;
            }
            for (int i = 0; i < value.Item2.Count; i++)
            {
                try
                {
                    value.Item2[i].Stat.RemoveModifier(value.Item2[i].Mod);
                }
                catch
                {
                }
            }
            SummonModsApplied.Remove(unit);
        }
        if (num3 != 0)
        {
            List<TrackedModifier> list = new List<TrackedModifier>(4);
            AddTrackedStat(list, unit.Stats.AdditionalAttackBonus, num, ModifierDescriptor.UntypedStackable, "SummonAura");
            AddTrackedStat(list, unit.Stats.AC, num, ModifierDescriptor.UntypedStackable, "SummonAura");
            AddTrackedStat(list, unit.Stats.Strength, num2, ModifierDescriptor.UntypedStackable, "SummonAura");
            AddTrackedStat(list, unit.Stats.Constitution, num2, ModifierDescriptor.UntypedStackable, "SummonAura");
            SummonModsApplied[unit] = (num3, list);
        }
    }

    public void OnEventAboutToTrigger(RuleCalculateAttacksCount evt)
    {
        if (Main.Enabled && !(evt?.Initiator == null))
        {
            UnitEntityData initiator = evt.Initiator;
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "pirate_r1_extra_atk");
            if (bestActiveMech != null && IsFirstRound(initiator) && WeaponMatches(initiator.Body?.PrimaryHand?.MaybeWeapon, bestActiveMech))
            {
                evt.Result.PrimaryHand.AdditionalAttacks++;
            }
        }
    }

    private static bool IsUnitHasted(UnitEntityData u)
    {
        if (u?.Buffs == null)
        {
            return false;
        }
        foreach (Buff item in u.Buffs.Enumerable)
        {
            BlueprintBuff blueprint = item.Blueprint;
            if (blueprint != null && blueprint.name?.IndexOf("Haste", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    public void OnEventAboutToTrigger(RuleCalculateAttackBonus evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon weapon = evt.Weapon;
        if (HasActiveKind(initiator, "arachne_debuff_atk_2"))
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "arachne_debuff_atk_2");
            if (bestActiveMech != null && WeaponMatches(weapon, bestActiveMech) && HasSlowOrDebuff(target, initiator))
            {
                evt.AddModifier(2, GetUnitFact(initiator, bestActiveMech.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "griffin_mark");
        if (bestActiveMech2 != null && bestActiveMech2.Int("bonus_atk") > 0 && WeaponMatches(weapon, bestActiveMech2))
        {
            BlueprintBuff buffBp = GetBuffBp(bestActiveMech2.BuffGuid);
            if (buffBp != null && target.Buffs.GetBuff(buffBp) != null)
            {
                evt.AddModifier(bestActiveMech2.Int("bonus_atk"), GetUnitFact(initiator, bestActiveMech2.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }
        List<MechanicDef> activeMechs = GetActiveMechs(initiator, "wolf_flank");
        if (activeMechs.Count > 0 && (evt.TargetIsFlanked || target.CombatState.IsFlanked))
        {
            MechanicDef mechanicDef = null;
            foreach (MechanicDef item in activeMechs)
            {
                if (WeaponMatches(weapon, item) && (mechanicDef == null || item.Int("bonus_atk") > mechanicDef.Int("bonus_atk")))
                {
                    mechanicDef = item;
                }
            }
            if (mechanicDef != null && mechanicDef.Int("bonus_atk") > 0)
            {
                evt.AddModifier(mechanicDef.Int("bonus_atk"), GetUnitFact(initiator, mechanicDef.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }
        MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "cleaver_combo");
        if (bestActiveMech3 != null && WeaponMatches(weapon, bestActiveMech3))
        {
            CheckRoundRollover(initiator);
            CleaverRoundHits.TryGetValue(initiator, out var value);
            if (value >= 1)
            {
                evt.AddModifier(bestActiveMech3.Int("atk", 2), GetUnitFact(initiator, bestActiveMech3.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }
        }
        MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "pirate_r1_atk_3");
        if (bestActiveMech4 != null && WeaponMatches(weapon, bestActiveMech4) && IsFirstRound(initiator))
        {
            evt.AddModifier(3, GetUnitFact(initiator, bestActiveMech4.FeatureGuid), ModifierDescriptor.UntypedStackable);
        }
        MechanicDef bestActiveMech5 = GetBestActiveMech(initiator, "pirate_haste_strip_2");
        if (bestActiveMech5 != null && WeaponMatches(weapon, bestActiveMech5) && (IsUnitHasted(initiator) || IsFirstRound(initiator)))
        {
            evt.AddModifier(2, GetUnitFact(initiator, bestActiveMech5.FeatureGuid), ModifierDescriptor.UntypedStackable);
        }
        MechanicDef bestActiveMech6 = GetBestActiveMech(initiator, "nemesis_ally_mark");
        if (bestActiveMech6 != null && WeaponMatches(weapon, bestActiveMech6) && NemesisAttackers.TryGetValue(initiator, out var value2) && value2.TryGetValue(target, out var value3) && CurrentRound(initiator) - value3 <= 1)
        {
            evt.AddModifier(1, GetUnitFact(initiator, bestActiveMech6.FeatureGuid), ModifierDescriptor.UntypedStackable);
        }
    }

    private static bool HasSlowOrDebuff(UnitEntityData dst, UnitEntityData atk)
    {
        if (dst?.Descriptor?.State == null)
        {
            return false;
        }
        if (dst.Descriptor.State.HasCondition(UnitCondition.Slowed) || dst.Descriptor.State.HasCondition(UnitCondition.Entangled))
        {
            return true;
        }
        MechanicDef bestActiveMech = GetBestActiveMech(atk, "apply_buff_on_hit");
        if (bestActiveMech != null && bestActiveMech.Slug == "arachne")
        {
            BlueprintBuff buffBp = GetBuffBp(bestActiveMech.BuffGuid);
            if (buffBp != null && dst.Buffs.GetBuff(buffBp) != null)
            {
                return true;
            }
        }
        if (dst.Stats.Dexterity.Bonus < dst.Stats.Dexterity.BaseValue / 2 - 5)
        {
            return true;
        }
        foreach (Buff item in dst.Buffs.Enumerable)
        {
            if (item != null && item.Blueprint?.name != null && item.Blueprint.name.IndexOf("Slow", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    public void OnEventAboutToTrigger(RuleAttackWithWeapon evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Weapon == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        ItemEntityWeapon weapon = evt.Weapon;
        MechanicDef bestActiveMech = GetBestActiveMech(initiator, "cleaver_combo");
        if (bestActiveMech != null && WeaponMatches(weapon, bestActiveMech))
        {
            CheckRoundRollover(initiator);
            CleaverRoundHits.TryGetValue(initiator, out var value);
            CleaverRoundHits[initiator] = value + 1;
        }
        if (evt.IsAttackOfOpportunity)
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "griffin_aoo_touch_trip");
            if (bestActiveMech2 != null && WeaponMatches(weapon, bestActiveMech2))
            {
                evt.ReplaceAttackType = true;
                evt.AttackTypeReplacement = AttackType.Touch;
            }
        }
        MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "touch_attack_buff");
        if (bestActiveMech3 != null && WeaponMatches(weapon, bestActiveMech3))
        {
            BlueprintBuff buffBp = GetBuffBp(bestActiveMech3.BuffGuid);
            if (buffBp != null && initiator.Buffs.GetBuff(buffBp) != null)
            {
                evt.ReplaceAttackType = true;
                evt.AttackTypeReplacement = AttackType.Touch;
            }
        }
        MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "shadow_axe_crit_invis_touch");
        if (bestActiveMech4 != null && WeaponMatches(weapon, bestActiveMech4))
        {
            BlueprintBuff buffBp2 = GetBuffBp(bestActiveMech4.GuidField("touch_buff"));
            if (buffBp2 != null && initiator.Buffs.GetBuff(buffBp2) != null)
            {
                evt.ReplaceAttackType = true;
                evt.AttackTypeReplacement = AttackType.Touch;
            }
        }
        MechanicDef bestActiveMech5 = GetBestActiveMech(initiator, "assassin_pierce_imm");
        if (bestActiveMech5 != null && WeaponMatches(weapon, bestActiveMech5) && (evt.Target.CombatState.IsFlanked || IsTargetDisabledOrDebuffed(evt.Target)) && ConsumePerRoundFlag(initiator, "assassin_touch_used"))
        {
            evt.ReplaceAttackType = true;
            evt.AttackTypeReplacement = AttackType.Touch;
        }
        MechanicDef bestActiveMech6 = GetBestActiveMech(initiator, "assassin_auto_crit_opener");
        if (bestActiveMech6 != null && WeaponMatches(weapon, bestActiveMech6) && ((IsFirstRound(initiator) && ConsumePerRoundFlag(initiator, "assassin_r1_crit")) || initiator.Descriptor.State.HasCondition(UnitCondition.Invisible)))
        {
            evt.AutoCriticalThreat = true;
            evt.AutoCriticalConfirmation = true;
        }
    }

    public void OnEventDidTrigger(RuleAttackWithWeapon evt)
    {
        if (evt?.AttackRoll?.IsFake == true) return;
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || evt.Weapon == null || !evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon weapon = evt.Weapon;
        RuleAttackRoll attackRoll = evt.AttackRoll;
        if (attackRoll != null && !_inExtraAttack)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "shadow_axe_crit_invis_touch");
            if (bestActiveMech != null && WeaponMatches(weapon, bestActiveMech))
            {
                BlueprintBuff buffBp = GetBuffBp(bestActiveMech.GuidField("touch_buff"));
                if (buffBp != null && initiator.Buffs.GetBuff(buffBp) != null)
                {
                    GameHelper.RemoveBuff(initiator, buffBp);
                }
            }
        }
        if (attackRoll == null || !attackRoll.IsHit)
        {
            return;
        }
        if (evt.IsCharge && !_inExtraAttack)
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "charge_extra_attack");
            if (bestActiveMech2 != null && WeaponMatches(weapon, bestActiveMech2) && ConsumePerRoundFlag(initiator, "charge_extra_used"))
            {
                TriggerFreeExtraAttack(initiator, target, weapon);
            }
        }
        if (attackRoll.IsCriticalConfirmed && !_inExtraAttack)
        {
            MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "wolf_flank_5");
            if (bestActiveMech3 != null && bestActiveMech3.Bool("crit_bite") && WeaponMatches(weapon, bestActiveMech3) && ConsumePerRoundFlag(initiator, "wolf_crit_bite"))
            {
                TriggerFreeExtraAttack(initiator, target, weapon);
            }
        }
    }

    private static bool IsTargetDisabledOrDebuffed(UnitEntityData dst)
    {
        if (dst?.Descriptor?.State == null)
        {
            return false;
        }
        if (!dst.Descriptor.State.HasCondition(UnitCondition.CantAct) && !dst.Descriptor.State.HasCondition(UnitCondition.Stunned) && !dst.Descriptor.State.HasCondition(UnitCondition.Blindness) && !dst.Descriptor.State.HasCondition(UnitCondition.Paralyzed) && !dst.Descriptor.State.HasCondition(UnitCondition.Slowed) && !dst.Descriptor.State.HasCondition(UnitCondition.Staggered))
        {
            return dst.Descriptor.State.HasCondition(UnitCondition.Entangled);
        }
        return true;
    }

    public void OnEventAboutToTrigger(RuleCalculateAC evt)
    {
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        if (EnsurePartyAuras().HasAnyChaosUnbalance && _data != null && _data.MechanicsByKind.TryGetValue("chaos_unbalance", out var value))
        {
            for (int i = 0; i < value.Count; i++)
            {
                BlueprintBuff buffBp = GetBuffBp(value[i].BuffGuid);
                if (buffBp != null && evt.Target.Buffs.GetBuff(buffBp) != null)
                {
                    evt.ForceFlatFooted = true;
                    break;
                }
            }
        }
        if (!evt.Initiator.IsPlayerFaction)
        {
            return;
        }
        if (!evt.AttackType.IsTouch())
        {
            MechanicDef bestActiveMech = GetBestActiveMech(evt.Initiator, "dwarven_ignore_armor_5");
            if (bestActiveMech != null)
            {
                int num = 0;
                foreach (ModifiableValue.Modifier modifier in evt.Target.Stats.AC.Modifiers)
                {
                    if (modifier.ModDescriptor == ModifierDescriptor.Armor || modifier.ModDescriptor == ModifierDescriptor.ArmorEnhancement || modifier.ModDescriptor == ModifierDescriptor.ArmorFocus || modifier.ModDescriptor == ModifierDescriptor.Shield || modifier.ModDescriptor == ModifierDescriptor.ShieldEnhancement)
                    {
                        num += modifier.ModValue;
                    }
                }
                int num2 = Math.Min(bestActiveMech.Int("ignore_ac", 5), Math.Max(0, num));
                if (num2 > 0)
                {
                    evt.AddModifier(-num2, GetUnitFact(evt.Initiator, bestActiveMech.FeatureGuid), ModifierDescriptor.UntypedStackable);
                }
            }
        }
        if (!HasActiveKind(evt.Initiator, "attack_target_flatfooted_conceal"))
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        bool flag = IsFirstRound(initiator);
        bool flag2 = initiator.Descriptor.State.HasCondition(UnitCondition.Invisible);
        if (!flag2)
        {
            foreach (Buff item in initiator.Buffs.Enumerable)
            {
                if (item != null && item.Blueprint?.name != null && item.Blueprint.name.IndexOf("Invisibility", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    flag2 = true;
                    break;
                }
            }
        }
        UnitPartConcealment unitPartConcealment = initiator.Descriptor.Get<UnitPartConcealment>();
        bool flag3 = unitPartConcealment != null && !unitPartConcealment.Disable && UnitPartConcealment.Calculate(evt.Target, initiator, attack: true) != Concealment.None;
        if (flag || flag2 || flag3)
        {
            evt.ForceFlatFooted = true;
        }
    }

    public void OnEventAboutToTrigger(RuleAttackRoll evt)
    {
        if (evt?.IsFake == true) return;
        if (Main.Enabled && !(evt?.Initiator == null) && !(evt.Target == null) && evt.Initiator.IsPlayerFaction)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(evt.Initiator, "assassin_pierce_imm");
            if (bestActiveMech != null && WeaponMatches(evt.Weapon, bestActiveMech) && UnityEngine.Random.value < 0.5f)
            {
                evt.ImmuneToSneakAttack = false;
                evt.ImmuneToCriticalHit = false;
            }
        }
    }

    public void OnEventDidTrigger(RuleAttackRoll evt)
    {
        if (evt?.IsFake == true) return;
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon weapon = evt.Weapon;
        if (!evt.IsHit && initiator.IsPlayerFaction && initiator.IsEnemy(target) && weapon != null && evt.AttackType.IsMelee())
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "melee_miss_sunder");
            if (bestActiveMech != null && WeaponMatches(weapon, bestActiveMech) && bestActiveMech.BuffGuid != BlueprintGuid.Empty)
            {
                ApplyTimedBuff(target, initiator, bestActiveMech.BuffGuid, bestActiveMech.Int("rounds", 2));
            }
        }
        if (evt.AttackType.IsMelee())
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(target, "griffin_mark");
            if (bestActiveMech2 != null)
            {
                ApplyTimedBuff(initiator, target, bestActiveMech2.BuffGuid, bestActiveMech2.Int("rounds", 3));
            }
            if (!_inExtraAttack)
            {
                RuleAttackWithWeapon ruleAttackWithWeapon = evt.RuleAttackWithWeapon;
                if (ruleAttackWithWeapon == null || !ruleAttackWithWeapon.IsAttackOfOpportunity)
                {
                    MechanicDef bestActiveMech3 = GetBestActiveMech(target, "griffin_counter");
                    if (bestActiveMech3 != null && ConsumePerRoundFlag(target, "griffin_counter_slash"))
                    {
                        ItemEntityWeapon weapon2 = target.Body?.PrimaryHand?.MaybeWeapon;
                        if (WeaponMatches(weapon2, bestActiveMech3))
                        {
                            TriggerFreeExtraAttack(target, initiator, weapon2);
                        }
                    }
                }
            }
            if (evt.IsHit)
            {
                MechanicDef bestActiveMech4 = GetBestActiveMech(target, "iron_feather_stun");
                if (bestActiveMech4 != null)
                {
                    ApplyTimedBuff(initiator, target, bestActiveMech4.BuffGuid, bestActiveMech4.Int("rounds", 1));
                }
            }
            if (!_inExtraAttack && !evt.IsHit)
            {
                MechanicDef bestActiveMech5 = GetBestActiveMech(target, "iron_feather_parry");
                if (bestActiveMech5 != null && ConsumePerRoundFlag(target, "iron_feather_parry"))
                {
                    ItemEntityWeapon weapon3 = target.Body?.PrimaryHand?.MaybeWeapon;
                    if (WeaponMatches(weapon3, bestActiveMech5))
                    {
                        TriggerFreeExtraAttack(target, initiator, weapon3);
                    }
                }
            }
        }
        if (target.IsPlayerFaction && initiator.IsEnemy(target) && EnsurePartyAuras().HasAnyNemesis)
        {
            foreach (UnitEntityData item in GameHelper.GetTargetsAround(target.Position, 32.Feet().Meters, checkLOS: false))
            {
                if (!item.IsPlayerFaction || item.Descriptor.State.IsDead)
                {
                    continue;
                }
                if (item.DistanceTo(target.Position) <= 16.Feet().Meters && HasActiveKind(item, "nemesis_ally_mark"))
                {
                    if (!NemesisAttackers.TryGetValue(item, out var value))
                    {
                        value = (NemesisAttackers[item] = new Dictionary<UnitEntityData, int>());
                    }
                    value[initiator] = CurrentRound(item);
                }
                MechanicDef bestActiveMech6 = GetBestActiveMech(item, "nemesis_fury");
                if (bestActiveMech6 == null)
                {
                    continue;
                }
                ApplyOrStackBuff(item, item, bestActiveMech6.BuffGuid, bestActiveMech6.Int("max_ranks", 4), bestActiveMech6.Int("rounds", 4));
                if (bestActiveMech6.Bool("retaliate_arc") && !_inExtraDamage && evt.AttackType.IsMelee())
                {
                    _inExtraDamage = true;
                    try
                    {
                        EnergyDamage damage = new EnergyDamage(new DiceFormula(2, DiceType.D6), 0, DamageEnergyType.Electricity)
                        {
                            IgnoreReduction = true,
                            IgnoreImmunities = true
                        };
                        Rulebook.Trigger(new RuleDealDamage(item, initiator, damage));
                    }
                    finally
                    {
                        _inExtraDamage = false;
                    }
                }
            }
        }
        if (!evt.IsHit || weapon == null || !initiator.IsPlayerFaction)
        {
            return;
        }
        MechanicDef bestActiveMech7 = GetBestActiveMech(initiator, "pirate_haste_strip_2");
        if (bestActiveMech7 != null && WeaponMatches(weapon, bestActiveMech7) && (IsUnitHasted(initiator) || IsFirstRound(initiator)) && !HasteStripTargets.ContainsKey(target))
        {
            HasteStripTargets[target] = 1;
            ModifiableValue.Modifier mod = target.Stats.AC.AddModifier(-2, ModifierDescriptor.Dodge);
            RecordTrackedMod(target, target.Stats.AC, mod, "PirateStrip", new Rounds(2).Seconds);
        }
        RuleAttackWithWeapon ruleAttackWithWeapon2 = evt.RuleAttackWithWeapon;
        if (ruleAttackWithWeapon2 != null && ruleAttackWithWeapon2.IsAttackOfOpportunity)
        {
            MechanicDef bestActiveMech8 = GetBestActiveMech(initiator, "griffin_counter");
            if (bestActiveMech8 != null && WeaponMatches(weapon, bestActiveMech8))
            {
                ApplyOrStackBuff(target, initiator, bestActiveMech8.GuidField("sunder_buff"), 2, bestActiveMech8.Int("rounds", 2));
                if (bestActiveMech8.Bool("ally_aoo_followup") && !_inExtraAttack)
                {
                    _inExtraAttack = true;
                    try
                    {
                        foreach (UnitEntityData item2 in GameHelper.GetTargetsAround(target.Position, 15.Feet().Meters, checkLOS: false))
                        {
                            if (item2 != initiator && initiator.IsAlly(item2) && !item2.Descriptor.State.IsDead && item2.CombatState.IsEngage(target) && item2.CombatState.AttackOfOpportunity(target))
                            {
                                break;
                            }
                        }
                    }
                    finally
                    {
                        _inExtraAttack = false;
                    }
                }
            }
            MechanicDef bestActiveMech9 = GetBestActiveMech(initiator, "griffin_aoo_touch_trip");
            if (bestActiveMech9 != null && WeaponMatches(weapon, bestActiveMech9) && !target.Descriptor.State.Prone.Active)
            {
                Rulebook.Trigger(new RuleCombatManeuver(initiator, target, CombatManeuver.Trip));
            }
        }
        if (!evt.IsCriticalConfirmed)
        {
            return;
        }
        MechanicDef bestActiveMech10 = GetBestActiveMech(initiator, "touch_attack_buff");
        if (bestActiveMech10 != null && bestActiveMech10.Bool("extend_on_crit") && WeaponMatches(weapon, bestActiveMech10))
        {
            BlueprintBuff buffBp = GetBuffBp(bestActiveMech10.BuffGuid);
            if (buffBp != null && initiator.Buffs.GetBuff(buffBp) != null)
            {
                ApplyTimedBuff(initiator, initiator, bestActiveMech10.BuffGuid, bestActiveMech10.Int("rounds", 3));
            }
        }
        MechanicDef mechanicDef = null;
        List<MechanicDef> activeMechs = GetActiveMechs(initiator, "wolf_flank");
        for (int i = 0; i < activeMechs.Count; i++)
        {
            if (activeMechs[i].Bool("trip") && WeaponMatches(weapon, activeMechs[i]))
            {
                mechanicDef = activeMechs[i];
                break;
            }
        }
        if (mechanicDef != null && !target.Descriptor.State.Prone.Active)
        {
            int value2 = evt.AttackBonusRule?.Result ?? ((int)initiator.Stats.BaseAttackBonus);
            Rulebook.Trigger(new RuleCombatManeuver(initiator, target, CombatManeuver.Trip)
            {
                OverrideBonus = value2
            });
        }
        MechanicDef bestActiveMech11 = GetBestActiveMech(initiator, "arachne_crit_web");
        if (bestActiveMech11 != null && WeaponMatches(weapon, bestActiveMech11) && !Rulebook.Trigger(new RuleSavingThrow(target, SavingThrowType.Reflex, bestActiveMech11.Int("dc", 26))).Success)
        {
            ApplyTimedBuff(target, initiator, bestActiveMech11.GuidField("entangle"), 3);
        }
        MechanicDef bestActiveMech12 = GetBestActiveMech(initiator, "arachne_crit_slow_28");
        if (bestActiveMech12 != null && WeaponMatches(weapon, bestActiveMech12) && !Rulebook.Trigger(new RuleSavingThrow(target, SavingThrowType.Fortitude, bestActiveMech12.Int("dc", 28))).Success)
        {
            ApplyTimedBuff(target, initiator, bestActiveMech12.GuidField("slow_buff"), 3);
            Rulebook.Trigger(new RuleDealStatDamage(initiator, target, StatType.Dexterity, new DiceFormula(2, DiceType.D4), 0));
            Rulebook.Trigger(new RuleDealStatDamage(initiator, target, StatType.Strength, new DiceFormula(2, DiceType.D4), 0));
        }
        MechanicDef bestActiveMech13 = GetBestActiveMech(initiator, "arachne_crit_paralyze");
        if (bestActiveMech13 != null && WeaponMatches(weapon, bestActiveMech13))
        {
            if (target.Descriptor.State.HasConditionImmunity(UnitCondition.Paralyzed) || target.Descriptor.State.HasConditionImmunity(UnitCondition.Stunned))
            {
                ApplyTimedBuff(target, initiator, bestActiveMech13.GuidField("stag_buff"), 3);
            }
            else
            {
                ApplyTimedBuff(target, initiator, bestActiveMech13.GuidField("para_buff"), 1);
            }
        }
    }

    private static void AddForceDmg(RulePrepareDamage evt, int dice, DiceType dt = DiceType.D6)
    {
        evt.Add(new ForceDamage(new ModifiableDiceFormula(new DiceFormula(dice, dt)), 0));
    }

    private static void AddDirectDmg(RulePrepareDamage evt, int dice, DiceType dt = DiceType.D6)
    {
        evt.Add(new DirectDamage(new DiceFormula(dice, dt)));
    }

    private static void AddEnergyDmg(RulePrepareDamage evt, int dice, DiceType dt, DamageEnergyType eType, bool igRes, bool igImm)
    {
        evt.Add(new EnergyDamage(new DiceFormula(dice, dt), 0, eType)
        {
            IgnoreReduction = igRes,
            IgnoreImmunities = igImm
        });
    }

    private static void AddSlashingDmg(RulePrepareDamage evt, int dice, DiceType dt = DiceType.D6)
    {
        evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(dice, dt)), 0, PhysicalDamageForm.Slashing));
    }

    public void OnEventAboutToTrigger(RulePrepareDamage evt)
    {
        if (evt?.ParentRule?.AttackRoll?.IsFake == true) return;
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        RuleAttackRoll ruleAttackRoll = evt.ParentRule?.AttackRoll;
        ItemEntityWeapon itemEntityWeapon = ruleAttackRoll?.WeaponStats?.Weapon ?? ruleAttackRoll?.RuleAttackWithWeapon?.Weapon;
        if (initiator.IsPlayerFaction && EnsurePartyAuras().HasAnySummonColdIron && IsFriendlySummon(initiator))
        {
            foreach (BaseDamage item in evt.DamageBundle)
            {
                if (item is PhysicalDamage physicalDamage)
                {
                    physicalDamage.AddMaterial(PhysicalDamageMaterial.ColdIron);
                }
            }
        }
        BlueprintAbility blueprintAbility = evt.ParentRule?.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (!_inExtraDamage && blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell && initiator.IsPlayerFaction)
        {
            List<MechanicDef> activeMechs = GetActiveMechs(initiator, "school_die_bonus");
            if (activeMechs.Count > 0)
            {
                int num = 0;
                for (int i = 0; i < activeMechs.Count; i++)
                {
                    MechanicDef mechanicDef = activeMechs[i];
                    if (mechanicDef.HasParsedSchool && blueprintAbility.School == mechanicDef.ParsedSchool)
                    {
                        num += mechanicDef.Int("bonus", 2);
                    }
                }
                if (num > 0)
                {
                    int num2 = 0;
                    foreach (BaseDamage item2 in evt.DamageBundle)
                    {
                        num2 += item2.Dice.ModifiedValue.Rolls;
                    }
                    if (num2 > 0)
                    {
                        evt.Add(new EnergyDamage(DiceFormula.Zero, num2 * num, DamageEnergyType.Unholy));
                    }
                }
            }
            if (blueprintAbility.School == SpellSchool.Necromancy || blueprintAbility.School == SpellSchool.Conjuration)
            {
                MechanicDef bestActiveMech = GetBestActiveMech(initiator, "lich_4pc_spell_surge");
                MechanicsContext mechanicsContext = evt.Reason?.Context;
                if (bestActiveMech != null && mechanicsContext != null && initiator.IsEnemy(target) && Lich4pcSurgeTriggered.Add((mechanicsContext, target)))
                {
                    int num3 = mechanicsContext.Params?.CasterLevel ?? initiator.Descriptor.Progression.CharacterLevel;
                    if (num3 <= 0)
                    {
                        num3 = initiator.Descriptor.Progression.CharacterLevel;
                    }
                    int rollsCount = Math.Max(1, num3 * bestActiveMech.Int("dice_per_cl", 1));
                    evt.Add(new EnergyDamage(new DiceFormula(rollsCount, DiceType.D6), 0, DamageEnergyType.Unholy));
                }
            }
        }
        if (itemEntityWeapon == null || ruleAttackRoll == null || _inExtraDamage || !initiator.IsPlayerFaction)
        {
            return;
        }
        if (ruleAttackRoll.AttackType.IsMelee())
        {
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "cursed_sword_strike");
            if (bestActiveMech2 != null)
            {
                AddEnergyDmg(evt, bestActiveMech2.Int("dice", 4), DiceType.D6, DamageEnergyType.Unholy, igRes: false, igImm: false);
            }
        }
        MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "hit_direct_dice");
        if (bestActiveMech3 != null && WeaponMatches(itemEntityWeapon, bestActiveMech3))
        {
            AddDirectDmg(evt, bestActiveMech3.Int("dice", 1), (DiceType)bestActiveMech3.Int("sides", 4));
        }
        MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "hit_neg_dice");
        if (bestActiveMech4 != null && WeaponMatches(itemEntityWeapon, bestActiveMech4))
        {
            AddEnergyDmg(evt, bestActiveMech4.Int("dice", 1), (DiceType)bestActiveMech4.Int("sides", 4), DamageEnergyType.NegativeEnergy, igRes: false, igImm: false);
        }
        MechanicDef bestActiveMech5 = GetBestActiveMech(initiator, "sneak_force_bonus");
        if (bestActiveMech5 != null && WeaponMatches(itemEntityWeapon, bestActiveMech5) && (ruleAttackRoll.IsSneakAttack || (HasActiveKind(initiator, "assassin_pierce_imm") && (target.CombatState.IsFlanked || IsTargetDisabledOrDebuffed(target)))))
        {
            AddForceDmg(evt, bestActiveMech5.Int("dice", 3));
        }
        MechanicDef bestActiveMech6 = GetBestActiveMech(initiator, "binding_first_force");
        if (bestActiveMech6 != null && WeaponMatches(itemEntityWeapon, bestActiveMech6))
        {
            RuleAttackWithWeapon ruleAttackWithWeapon = ruleAttackRoll.RuleAttackWithWeapon;
            if ((ruleAttackWithWeapon != null && ruleAttackWithWeapon.IsCharge) || ConsumePerRoundFlag(initiator, "binding_first"))
            {
                AddForceDmg(evt, bestActiveMech6.Int("dice", 3));
            }
        }
        MechanicDef bestActiveMech7 = GetBestActiveMech(initiator, "flame_pierce_damage");
        if (bestActiveMech7 != null && WeaponMatches(itemEntityWeapon, bestActiveMech7) && bestActiveMech7.Int("burn_dice") > 0)
        {
            AddEnergyDmg(evt, bestActiveMech7.Int("burn_dice"), DiceType.D6, DamageEnergyType.Fire, igRes: true, bestActiveMech7.Bool("ignore_imm"));
        }
        MechanicDef bestActiveMech8 = GetBestActiveMech(initiator, "flame_first_hit_4d6");
        if (bestActiveMech8 != null && WeaponMatches(itemEntityWeapon, bestActiveMech8) && ConsumePerRoundFlag(initiator, "flame_first_hit"))
        {
            AddEnergyDmg(evt, 4, DiceType.D6, DamageEnergyType.Fire, igRes: true, bestActiveMech7?.Bool("ignore_imm") ?? false);
        }
        MechanicDef bestActiveMech9 = GetBestActiveMech(initiator, "cleaver_combo");
        if (bestActiveMech9 != null && WeaponMatches(itemEntityWeapon, bestActiveMech9))
        {
            CleaverRoundHits.TryGetValue(initiator, out var value);
            if (value >= 2)
            {
                evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(bestActiveMech9.Int("dice", 2), DiceType.D6)), 0, PhysicalDamageForm.Bludgeoning));
            }
        }
        MechanicDef bestActiveMech10 = GetBestActiveMech(initiator, "pirate_opening_1d6");
        if (bestActiveMech10 != null && WeaponMatches(itemEntityWeapon, bestActiveMech10) && ConsumePerRoundFlag(initiator, "pirate_open_1d6"))
        {
            AddDirectDmg(evt, 1);
        }
        MechanicDef bestActiveMech11 = GetBestActiveMech(initiator, "kirin_cold_strike");
        int num4;
        if (bestActiveMech11 != null && WeaponMatches(itemEntityWeapon, bestActiveMech11))
        {
            RuleAttackWithWeapon ruleAttackWithWeapon2 = ruleAttackRoll.RuleAttackWithWeapon;
            if (ruleAttackWithWeapon2 == null || !ruleAttackWithWeapon2.IsCharge)
            {
                RuleAttackWithWeapon ruleAttackWithWeapon3 = ruleAttackRoll.RuleAttackWithWeapon;
                if (ruleAttackWithWeapon3 == null || !ruleAttackWithWeapon3.IsAttackOfOpportunity)
                {
                    num4 = bestActiveMech11.Int("base_dice", 2);
                    goto IL_05e5;
                }
            }
            num4 = bestActiveMech11.Int("surge_dice", 4);
            goto IL_05e5;
        }
        goto IL_05f3;
    IL_06e7:
        if (target.CombatState.IsFlanked && EnsurePartyAuras().HasAnyWolfFlank5)
        {
            List<UnitEntityData> list = Game.Instance?.Player?.PartyAndPets;
            if (list != null)
            {
                for (int j = 0; j < list.Count; j++)
                {
                    UnitEntityData unitEntityData = list[j];
                    MechanicDef bestActiveMech12 = GetBestActiveMech(unitEntityData, "wolf_flank_5");
                    if (bestActiveMech12 != null && WeaponMatches(unitEntityData.Body?.PrimaryHand?.MaybeWeapon, bestActiveMech12) && unitEntityData.CombatState.IsEngage(target))
                    {
                        AddSlashingDmg(evt, bestActiveMech12.Int("team_dice", 2));
                        break;
                    }
                }
            }
        }
        MechanicDef bestActiveMech13 = GetBestActiveMech(initiator, "nemesis_fury");
        if (bestActiveMech13 != null && WeaponMatches(itemEntityWeapon, bestActiveMech13))
        {
            BlueprintBuff buffBp = GetBuffBp(bestActiveMech13.BuffGuid);
            Buff buff = ((buffBp != null) ? initiator.Buffs.GetBuff(buffBp) : null);
            if (buff != null)
            {
                if (bestActiveMech13.Bool("finish_stun") && buff.Rank >= bestActiveMech13.Int("max_ranks", 5))
                {
                    buff.Remove();
                    AddEnergyDmg(evt, 3, DiceType.D6, DamageEnergyType.Electricity, igRes: true, igImm: true);
                    AddForceDmg(evt, 3);
                    if (!Rulebook.Trigger(new RuleSavingThrow(target, SavingThrowType.Fortitude, 32)).Success)
                    {
                        ApplyTimedBuff(target, initiator, bestActiveMech13.GuidField("stun_buff"), 1);
                    }
                }
                else
                {
                    int num5 = bestActiveMech13.Int("d4_per_stack");
                    if (num5 > 0)
                    {
                        AddEnergyDmg(evt, buff.Rank * num5, DiceType.D4, DamageEnergyType.Electricity, igRes: true, igImm: true);
                    }
                    else if (bestActiveMech13.Bool("flat_max"))
                    {
                        AddEnergyDmg(evt, Math.Max(1, Math.Min(2, (buff.Rank + 1) / 2)), DiceType.D6, DamageEnergyType.Electricity, igRes: true, igImm: true);
                    }
                }
            }
        }
        bool flag = false;
        MechanicDef bestActiveMech14 = GetBestActiveMech(initiator, "consume_buff_double_phys");
        if (bestActiveMech14 != null && WeaponMatches(itemEntityWeapon, bestActiveMech14))
        {
            BlueprintBuff buffBp2 = GetBuffBp(bestActiveMech14.BuffGuid);
            if (buffBp2 != null && initiator.Buffs.GetBuff(buffBp2) != null)
            {
                GameHelper.RemoveBuff(initiator, buffBp2);
                flag = true;
            }
        }
        if (!flag && ruleAttackRoll.IsCriticalConfirmed)
        {
            MechanicDef bestActiveMech15 = GetBestActiveMech(initiator, "crit_smiting_phys");
            if (bestActiveMech15 != null && WeaponMatches(itemEntityWeapon, bestActiveMech15))
            {
                flag = true;
            }
            else
            {
                MechanicDef bestActiveMech16 = GetBestActiveMech(initiator, "crit_smiting");
                if (bestActiveMech16 != null && WeaponMatches(itemEntityWeapon, bestActiveMech16))
                {
                    flag = true;
                }
            }
        }
        if (!flag)
        {
            return;
        }
        foreach (BaseDamage item3 in evt.DamageBundle)
        {
            if (item3 is PhysicalDamage)
            {
                item3.BonusPercent += 100;
            }
        }
        return;
    IL_05e5:
        int dice = num4;
        AddEnergyDmg(evt, dice, DiceType.D6, DamageEnergyType.Cold, igRes: true, igImm: true);
        goto IL_05f3;
    IL_05f3:
        MechanicDef bestActiveMech17 = GetBestActiveMech(initiator, "griffin_mark");
        if (bestActiveMech17 != null && bestActiveMech17.Int("bonus_dice") > 0 && WeaponMatches(itemEntityWeapon, bestActiveMech17))
        {
            BlueprintBuff buffBp3 = GetBuffBp(bestActiveMech17.BuffGuid);
            if (buffBp3 != null && target.Buffs.GetBuff(buffBp3) != null)
            {
                AddSlashingDmg(evt, bestActiveMech17.Int("bonus_dice"));
            }
        }
        RuleAttackWithWeapon ruleAttackWithWeapon4 = ruleAttackRoll.RuleAttackWithWeapon;
        if (ruleAttackWithWeapon4 != null && ruleAttackWithWeapon4.IsAttackOfOpportunity)
        {
            MechanicDef bestActiveMech18 = GetBestActiveMech(initiator, "griffin_aoo_touch_trip");
            if (bestActiveMech18 != null && WeaponMatches(itemEntityWeapon, bestActiveMech18))
            {
                AddSlashingDmg(evt, 2);
            }
        }
        MechanicDef bestActiveMech19 = GetBestActiveMech(initiator, "wolf_flank_first");
        if (bestActiveMech19 != null && WeaponMatches(itemEntityWeapon, bestActiveMech19))
        {
            if (!target.CombatState.IsFlanked)
            {
                RuleCalculateAttackBonus attackBonusRule = ruleAttackRoll.AttackBonusRule;
                if (attackBonusRule == null || !attackBonusRule.TargetIsFlanked)
                {
                    goto IL_06e7;
                }
            }
            if (ConsumePerRoundFlag(initiator, "wolf_first_dice"))
            {
                AddSlashingDmg(evt, bestActiveMech19.Int("dice", 2));
            }
        }
        goto IL_06e7;
    }

    public void OnEventAboutToTrigger(RuleCalculateDamage evt)
    {
        if (evt?.ParentRule?.AttackRoll?.IsFake == true) return;
        if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        PartyAuraIndex partyAuraIndex = EnsurePartyAuras();
        if (initiator.IsPlayerFaction)
        {
            RuleAttackRoll ruleAttackRoll = evt.ParentRule?.AttackRoll;
            ItemEntityWeapon itemEntityWeapon = ruleAttackRoll?.WeaponStats?.Weapon ?? ruleAttackRoll?.RuleAttackWithWeapon?.Weapon;
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "reroll_damage_take_best");
            if (bestActiveMech != null && (itemEntityWeapon == null || WeaponMatches(itemEntityWeapon, bestActiveMech)))
            {
                evt.RerollAndTakeBest = true;
            }
        }
        List<MechanicDef> list = null;
        MechanicDef mechanicDef = (initiator.IsPlayerFaction ? GetBestActiveMech(initiator, "flame_pierce_damage") : null);
        List<MechanicDef> list2 = (initiator.IsPlayerFaction ? GetActiveMechs(initiator, "element_pierce_res") : EmptyMechList);
        MechanicDef mechanicDef2 = (initiator.IsPlayerFaction ? GetBestActiveMech(initiator, "flame_mark_3") : null);
        object obj;
        if (partyAuraIndex.HasAnyFlameMark)
        {
            ModData data = _data;
            if (data != null && data.MechanicsByKind.TryGetValue("flame_mark_3", out var value))
            {
                obj = value;
                goto IL_0135;
            }
        }
        obj = null;
        goto IL_0135;
    IL_0163:
        object obj2;
        List<MechanicDef> list3 = (List<MechanicDef>)obj2;
        bool flag = target.IsPlayerFaction && partyAuraIndex.HasAnySummonDr && IsFriendlySummon(target);
        bool flag2 = target.IsPlayerFaction && partyAuraIndex.HasAnyUndeadKing4pc && IsUndeadUnit(target);
        List<MechanicDef> list4;
        foreach (BaseDamage item in evt.DamageBundle)
        {
            if (flag && item is PhysicalDamage physicalDamage)
            {
                physicalDamage.ReductionBecauseResistance.Add(ModifierDescriptor.UntypedStackable, 10);
            }
            if (flag2 && item is PhysicalDamage physicalDamage2 && (physicalDamage2.AlignmentsMask & DamageAlignment.Good) == 0)
            {
                physicalDamage2.ReductionBecauseResistance.Add(ModifierDescriptor.UntypedStackable, 10);
            }
            if (!(item is EnergyDamage energyDamage))
            {
                continue;
            }
            for (int i = 0; i < list2.Count; i++)
            {
                MechanicDef mechanicDef3 = list2[i];
                if (!mechanicDef3.HasParsedElement || energyDamage.EnergyType != mechanicDef3.ParsedElement)
                {
                    continue;
                }
                if (mechanicDef3.Bool("ignore_res"))
                {
                    energyDamage.IgnoreReduction = true;
                }
                if (mechanicDef3.Bool("ignore_imm"))
                {
                    energyDamage.IgnoreImmunities = true;
                    energyDamage.AddDecline(new DamageDecline(DamageDeclineType.None, GetUnitFact(initiator, mechanicDef3.FeatureGuid))
                    {
                        AscendantElement = true
                    });
                }
                else if (mechanicDef3.Bool("imm_half"))
                {
                    if (list == null)
                    {
                        list = new List<MechanicDef>(2);
                    }
                    list.Add(mechanicDef3);
                }
            }
            if (energyDamage.EnergyType != 0)
            {
                continue;
            }
            int num = 0;
            if (list4 != null)
            {
                for (int j = 0; j < list4.Count; j++)
                {
                    BlueprintBuff buffBp = GetBuffBp(list4[j].BuffGuid);
                    Buff buff = ((buffBp != null) ? target.Buffs.GetBuff(buffBp) : null);
                    if (buff != null)
                    {
                        num = Math.Max(num, buff.Rank * 5);
                    }
                }
            }
            if (mechanicDef2 != null && mechanicDef2.Bool("pierce_base_15"))
            {
                num += 15;
            }
            if (list3 != null)
            {
                for (int k = 0; k < list3.Count; k++)
                {
                    MechanicDef mechanicDef4 = list3[k];
                    BlueprintBuff buffBp2 = GetBuffBp(mechanicDef4.BuffGuid);
                    if (buffBp2 != null && target.Buffs.GetBuff(buffBp2) != null)
                    {
                        num += 10;
                        if (mechanicDef4.Float("vuln") > 1f)
                        {
                            energyDamage.Vulnerability = Math.Max(energyDamage.Vulnerability, mechanicDef4.Float("vuln"));
                        }
                        break;
                    }
                }
            }
            if (num > 0)
            {
                energyDamage.ReductionPenalty.Add(ModifierDescriptor.UntypedStackable, num);
            }
            if (mechanicDef != null)
            {
                energyDamage.IgnoreReduction = true;
                if (mechanicDef.Bool("ignore_imm"))
                {
                    energyDamage.IgnoreImmunities = true;
                    energyDamage.AddDecline(new DamageDecline(DamageDeclineType.None, GetUnitFact(initiator, mechanicDef.FeatureGuid))
                    {
                        AscendantElement = true
                    });
                }
                if (mechanicDef.Float("vuln") > 1f)
                {
                    energyDamage.Vulnerability = Math.Max(energyDamage.Vulnerability, mechanicDef.Float("vuln"));
                }
            }
        }
        if (list != null && list.Count > 0)
        {
            PendingHalfColdImmunity[evt] = list;
        }
        return;
    IL_0135:
        list4 = (List<MechanicDef>)obj;
        if (partyAuraIndex.HasAnyUrgashScorch)
        {
            ModData data2 = _data;
            if (data2 != null && data2.MechanicsByKind.TryGetValue("urgash_scorch", out var value2))
            {
                obj2 = value2;
                goto IL_0163;
            }
        }
        obj2 = null;
        goto IL_0163;
    }

    public void OnEventDidTrigger(RuleCalculateDamage evt)
    {
        if (evt?.ParentRule?.AttackRoll?.IsFake == true) return;
        if (!Main.Enabled || evt?.Target == null || evt.ParentRule == null)
        {
            return;
        }
        if (PendingHalfColdImmunity.Count > 0 && PendingHalfColdImmunity.Remove(evt))
        {
            for (int i = 0; i < evt.CalculatedDamage.Count; i++)
            {
                DamageValue damageValue = evt.CalculatedDamage[i];
                if (damageValue.Source is EnergyDamage { EnergyType: DamageEnergyType.Cold, IgnoreImmunities: false } && damageValue.ValueWithoutReduction == 0 && damageValue.RollAndBonusValue > 0)
                {
                    int valueWithoutReduction = Math.Max(1, damageValue.RollAndBonusValue / 2);
                    evt.CalculatedDamage[i] = new DamageValue(damageValue.Source, valueWithoutReduction, damageValue.RollAndBonusValue, damageValue.RollResult, damageValue.TacticalCombatDRModifier);
                }
            }
        }
        List<MechanicDef> activeMechs = GetActiveMechs(evt.Target, "neg_energy_absorb");
        if (activeMechs.Count > 0 && evt.ParentRule != null && !evt.ParentRule.IsFake)
        {
            int num = 0;
            for (int j = 0; j < activeMechs.Count; j++)
            {
                num += activeMechs[j].Int("pct", 50);
            }
            if (num > 100)
            {
                num = 100;
            }
            if (num > 0)
            {
                int num2 = 0;
                for (int k = 0; k < evt.CalculatedDamage.Count; k++)
                {
                    DamageValue damageValue2 = evt.CalculatedDamage[k];
                    if (damageValue2.Source is EnergyDamage { EnergyType: DamageEnergyType.NegativeEnergy, IgnoreReduction: false } && damageValue2.FinalValue > 0)
                    {
                        int num3 = Math.Max(1, damageValue2.FinalValue * num / 100);
                        int valueWithoutReduction2 = Math.Max(0, damageValue2.FinalValue - num3);
                        evt.CalculatedDamage[k] = new DamageValue(damageValue2.Source, valueWithoutReduction2, damageValue2.RollAndBonusValue, damageValue2.RollResult, damageValue2.TacticalCombatDRModifier);
                        num2 += num3;
                    }
                }
                if (num2 > 0)
                {
                    PendingNegAbsorbHeal[evt.ParentRule] = num2;
                }
            }
        }
        UnitEntityData target = evt.Target;
        if (!target.IsPlayerFaction || target.Descriptor.State.IsDead || evt.ParentRule.IsFake)
        {
            return;
        }
        int num4 = 0;
        for (int l = 0; l < evt.CalculatedDamage.Count; l++)
        {
            num4 += evt.CalculatedDamage[l].FinalValue;
        }
        if (num4 <= 0)
        {
            return;
        }
        float num5 = 1f;
        if (evt.Initiator != null && evt.Initiator.IsPlayersEnemy)
        {
            num5 = SettingsRoot.Difficulty.DamageToParty;
        }
        int num6 = (int)((float)num4 * num5);
        int num7 = target.HPLeft + (int)target.Stats.TemporaryHitPoints;
        PartyAuraIndex partyAuraIndex = EnsurePartyAuras();
        if (partyAuraIndex.HasAnyDirgeGuard && num7 - num6 <= Math.Max(0, (int)((float)target.MaxHP * 0.25f)))
        {
            foreach (UnitEntityData item in GameHelper.GetTargetsAround(target.Position, 32.Feet().Meters, checkLOS: false))
            {
                if (!item.IsPlayerFaction || item.Descriptor.State.IsDead)
                {
                    continue;
                }
                MechanicDef bestActiveMech = GetBestActiveMech(item, "dirge_guard_t3");
                if (bestActiveMech != null && !(item.DistanceTo(target.Position) > bestActiveMech.Int("radius", 30).Feet().Meters))
                {
                    PerCombatCounts.TryGetValue((item, "dirge_guard"), out var value);
                    if (value < bestActiveMech.Int("max_per_combat", 3))
                    {
                        PerCombatCounts[(item, "dirge_guard")] = value + 1;
                        GrantTempHp(target, bestActiveMech.Int("shield", 15), "DirgeGuard");
                        target.Descriptor.State.RemoveConditionAll(UnitCondition.Shaken);
                        target.Descriptor.State.RemoveConditionAll(UnitCondition.Frightened);
                        target.Descriptor.State.RemoveConditionAll(UnitCondition.Cowering);
                        target.Descriptor.State.RemoveConditionAll(UnitCondition.Staggered);
                        target.Descriptor.State.RemoveConditionAll(UnitCondition.Dazed);
                        break;
                    }
                }
            }
        }
        num7 = target.HPLeft + (int)target.Stats.TemporaryHitPoints;
        if (num6 < num7)
        {
            return;
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(target, "lich_last_stand");
        if (bestActiveMech2 != null)
        {
            BlueprintBuff buffBp = GetBuffBp(bestActiveMech2.GuidField("cd_buff"));
            BlueprintBuff buffBp2 = GetBuffBp(bestActiveMech2.GuidField("guard_buff"));
            bool num8 = buffBp != null && target.Buffs.GetBuff(buffBp) != null;
            bool flag = buffBp2 != null && target.Buffs.GetBuff(buffBp2) != null;
            if (!num8 && !flag)
            {
                ApplyTimedBuff(target, target, bestActiveMech2.GuidField("cd_buff"), 99);
                ApplyTimedBuff(target, target, bestActiveMech2.GuidField("guard_buff"), bestActiveMech2.Int("rounds", 1));
                evt.ParentRule.MinHPAfterDamage = target.Damage + 1;
                PendingLethalSaveRules.Add(evt.ParentRule);
                PendingLethalAction[evt.ParentRule] = ("lich_last_stand", bestActiveMech2, target);
                return;
            }
        }
        MechanicDef bestActiveMech3 = GetBestActiveMech(target, "iron_feather_reflect_lethal");
        if (bestActiveMech3 != null)
        {
            BlueprintBuff buffBp3 = GetBuffBp(bestActiveMech3.GuidField("cd_buff"));
            if (buffBp3 == null || target.Buffs.GetBuff(buffBp3) == null)
            {
                evt.ParentRule.MinHPAfterDamage = target.Damage + 1;
                PendingLethalSaveRules.Add(evt.ParentRule);
                PendingLethalAction[evt.ParentRule] = ("iron_feather_reflect_lethal", bestActiveMech3, target);
                return;
            }
        }
        MechanicDef bestActiveMech4 = GetBestActiveMech(target, "rose_death_ward");
        if (bestActiveMech4 != null)
        {
            BlueprintBuff buffBp4 = GetBuffBp(bestActiveMech4.GuidField("cd_buff"));
            if (buffBp4 == null || target.Buffs.GetBuff(buffBp4) == null)
            {
                evt.ParentRule.MinHPAfterDamage = target.Damage + 1;
                PendingLethalSaveRules.Add(evt.ParentRule);
                PendingLethalAction[evt.ParentRule] = ("rose_death_ward", bestActiveMech4, target);
                return;
            }
        }
        MechanicDef bestActiveMech5 = GetBestActiveMech(target, "breath_of_life_rescue");
        if (bestActiveMech5 != null)
        {
            DailyCounts.TryGetValue((target, "bol_rescue"), out var value2);
            if (value2 == 0)
            {
                evt.ParentRule.MinHPAfterDamage = target.Damage + 1;
                PendingLethalSaveRules.Add(evt.ParentRule);
                PendingLethalAction[evt.ParentRule] = ("breath_of_life_rescue", bestActiveMech5, target);
                return;
            }
        }
        if (!partyAuraIndex.HasAnyCelestialSave)
        {
            return;
        }
        foreach (UnitEntityData item2 in GameHelper.GetTargetsAround(target.Position, 32.Feet().Meters, checkLOS: false))
        {
            if (!item2.IsPlayerFaction || item2.Descriptor.State.IsDead)
            {
                continue;
            }
            MechanicDef bestActiveMech6 = GetBestActiveMech(item2, "celestial_save_ally");
            if (bestActiveMech6 != null && !(item2.DistanceTo(target.Position) > bestActiveMech6.Int("radius", 30).Feet().Meters))
            {
                BlueprintBuff buffBp5 = GetBuffBp(bestActiveMech6.GuidField("cd_buff"));
                if (buffBp5 == null || item2.Buffs.GetBuff(buffBp5) == null)
                {
                    evt.ParentRule.MinHPAfterDamage = target.Damage + 1;
                    PendingLethalSaveRules.Add(evt.ParentRule);
                    PendingLethalAction[evt.ParentRule] = ("celestial_save_ally", bestActiveMech6, item2);
                    break;
                }
            }
        }
    }

    // Snapshot a live target before damage. Later hits against the same corpse cannot detonate it.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RuleDealDamage, MechanicDef> FlameKills = new();

    public void OnEventAboutToTrigger(RuleDealDamage evt)
    {
        if (!Main.Enabled || _inExtraDamage || evt?.AttackRoll == null || evt.IsFake ||
            evt.AttackRoll.IsFake || !evt.AttackRoll.IsHit || evt.Initiator?.IsPlayerFaction != true ||
            evt.Target == null || evt.Target.HPLeft <= 0 || evt.Target.Descriptor.State.IsDead) return;
        var burst = GetBestActiveMech(evt.Initiator, "flame_kill_burst");
        var weapon = evt.AttackRoll.WeaponStats?.Weapon ?? evt.AttackRoll.RuleAttackWithWeapon?.Weapon;
        if (burst != null && weapon != null && WeaponMatches(weapon, burst) && evt.Initiator.IsEnemy(evt.Target))
            FlameKills.Add(evt, burst);
    }

    internal static bool CanBurn(bool self, bool dead, bool ally, bool enemy) => !self && !dead && !ally && enemy;

    // Fireball00 is the original Fireball projectile. Spawn its impact prefab only.
    private static readonly BlueprintGuid FireballProjectile = BlueprintGuid.Parse("8927afa172e0fc54484a29fa0c4c40c4");

    private static void PlayFlameBurstFx(Vector3 center)
    {
        try
        {
            var projectile = ResourcesLibrary.TryGetBlueprint<BlueprintProjectile>(FireballProjectile);
            var impact = projectile?.ProjectileHit?.HitFx?.Load();
            if (impact != null)
                FxHelper.SpawnFxOnPoint(impact, center, true, Quaternion.identity);
        }
        catch (Exception ex)
        {
            _entry?.Logger?.Warning("Ancient Flameburst VFX unavailable: " + ex.Message);
        }
    }

    private static void FlameBurst(UnitEntityData caster, UnitEntityData victim, MechanicDef burst)
    {
        if (_inExtraDamage) return;
        _inExtraDamage = true;
        try
        {
            var center = victim.Position;
            var radius = burst.Int("radius", 20).Feet().Meters;
            PlayFlameBurstFx(center);
            using var targets = CombatBuffer<UnitEntityData>.Copy(GameHelper.GetTargetsAround(center, radius, checkLOS: false));
            foreach (var unit in targets.Items)
            {
                if (unit == null || unit == victim || !CanBurn(unit == caster, unit.Descriptor.State.IsDead,
                    caster.IsAlly(unit), caster.IsEnemy(unit))) continue;
                // The existing fire damage handler applies tier-specific penetration and vulnerability.
                var fire = new EnergyDamage(new DiceFormula(burst.Int("dice", 10), DiceType.D6), 0, DamageEnergyType.Fire);
                Rulebook.Trigger(new RuleDealDamage(caster, unit, fire));
            }
        }
        finally { _inExtraDamage = false; }
    }

    public void OnEventDidTrigger(RuleDealDamage evt)
    {
        if (evt?.IsFake == true || evt?.AttackRoll?.IsFake == true) return;
        if (!Main.Enabled || evt?.Target == null)
        {
            return;
        }
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        ItemEntityWeapon itemEntityWeapon = evt.AttackRoll?.WeaponStats?.Weapon ?? evt.AttackRoll?.RuleAttackWithWeapon?.Weapon;
        BlueprintAbility blueprintAbility = evt.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (PendingNegAbsorbHeal.TryGetValue(evt, out var value))
        {
            PendingNegAbsorbHeal.Remove(evt);
            if (value > 0 && !target.Descriptor.State.IsDead)
            {
                GameHelper.HealDamage(target, target, value, null);
            }
        }
        if (PendingLethalSaveRules.Remove(evt) && PendingLethalAction.TryGetValue(evt, out (string, MechanicDef, UnitEntityData) value2))
        {
            PendingLethalAction.Remove(evt);
            MechanicDef item = value2.Item2;
            UnitEntityData item2 = value2.Item3;
            if (value2.Item1 == "lich_last_stand")
            {
                if (target.Damage >= (int)target.Stats.HitPoints)
                {
                    target.Damage = Math.Max(0, (int)target.Stats.HitPoints - 1);
                }
                GameHelper.HealDamage(target, target, item.Int("heal", 100), GetUnitFact(target, item.FeatureGuid));
            }
            else if (value2.Item1 == "iron_feather_reflect_lethal")
            {
                ApplyTimedBuff(target, target, item.GuidField("cd_buff"), 99);
                target.Damage = Math.Min(target.Damage, Math.Max(0, (int)target.Stats.HitPoints - 1));
                if (initiator != null && initiator != target && evt.RawResult > 0 && !_inExtraDamage)
                {
                    _inExtraDamage = true;
                    try
                    {
                        GameHelper.DealDirectDamage(target, initiator, Math.Max(1, evt.RawResult / 2));
                    }
                    finally
                    {
                        _inExtraDamage = false;
                    }
                }
            }
            else if (value2.Item1 == "rose_death_ward")
            {
                ApplyTimedBuff(target, target, item.GuidField("cd_buff"), 99);
                GrantTempHp(target, Math.Max(50, target.MaxHP / 2), "RoseWardImm");
                DealForceAoe(target, target.Position, item.Int("radius", 15), item.Int("thorn_dice", 10));
            }
            else if (value2.Item1 == "breath_of_life_rescue")
            {
                DailyCounts[(target, "bol_rescue")] = 1;
                GameHelper.HealDamage(target, target, Math.Max(60, target.MaxHP / 2), GetUnitFact(target, item.FeatureGuid));
            }
            else if (value2.Item1 == "celestial_save_ally")
            {
                ApplyTimedBuff(item2, item2, item.GuidField("cd_buff"), 99);
                int amount = Math.Max(1, target.MaxHP * item.Int("heal_pct", 50) / 100);
                GameHelper.HealDamage(item2, target, amount, GetUnitFact(item2, item.FeatureGuid));
            }
        }
        if (initiator == null)
        {
            return;
        }
        if (initiator.IsPlayerFaction && evt.AttackRoll != null && evt.AttackRoll.IsHit && itemEntityWeapon != null)
        {
            foreach (MechanicDef activeMech in GetActiveMechs(initiator, "apply_buff_on_hit"))
            {
                if (WeaponMatches(itemEntityWeapon, activeMech))
                {
                    ApplyTimedBuff(target, initiator, activeMech.BuffGuid, activeMech.Int("rounds", 2));
                }
            }
            foreach (MechanicDef activeMech2 in GetActiveMechs(initiator, "apply_stack_on_hit"))
            {
                if (WeaponMatches(itemEntityWeapon, activeMech2))
                {
                    ApplyOrStackBuff(target, initiator, activeMech2.BuffGuid, activeMech2.Int("max_ranks", 6), activeMech2.Int("rounds", 4));
                }
            }
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "binding_shackle");
            if (bestActiveMech != null && WeaponMatches(itemEntityWeapon, bestActiveMech))
            {
                ApplyTimedBuff(target, initiator, bestActiveMech.GuidField("anchor"), bestActiveMech.Int("rounds", 2));
                ApplyTimedBuff(target, initiator, bestActiveMech.GuidField("shackle"), bestActiveMech.Int("rounds", 2));
            }
            MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "binding_team_res_2d6");
            if (bestActiveMech2 != null && WeaponMatches(itemEntityWeapon, bestActiveMech2))
            {
                ApplyTimedBuff(target, initiator, bestActiveMech2.BuffGuid, 3);
            }
            MechanicDef bestActiveMech3 = GetBestActiveMech(initiator, "flame_mark_3");
            if (bestActiveMech3 != null && WeaponMatches(itemEntityWeapon, bestActiveMech3))
            {
                ApplyOrStackBuff(target, initiator, bestActiveMech3.BuffGuid, 3, bestActiveMech3.Int("rounds", 3));
            }
            MechanicDef bestActiveMech4 = GetBestActiveMech(initiator, "urgash_scorch");
            if (bestActiveMech4 != null && WeaponMatches(itemEntityWeapon, bestActiveMech4))
            {
                ApplyTimedBuff(target, initiator, bestActiveMech4.BuffGuid, bestActiveMech4.Int("rounds", 3));
            }
            MechanicDef bestActiveMech5 = GetBestActiveMech(initiator, "soul_neg_level");
            if (bestActiveMech5 != null && WeaponMatches(itemEntityWeapon, bestActiveMech5) && (evt.AttackRoll.IsCriticalConfirmed || ConsumePerRoundFlag(initiator, "soul_neg_lvl")))
            {
                ApplyOrStackBuff(target, initiator, bestActiveMech5.BuffGuid, bestActiveMech5.Int("max_ranks", 3), bestActiveMech5.Int("rounds", 5));
            }
            MechanicDef bestActiveMech6 = GetBestActiveMech(initiator, "soul_shield_drain");
            if (bestActiveMech6 != null && WeaponMatches(itemEntityWeapon, bestActiveMech6))
            {
                if (bestActiveMech6.Bool("per_hit") && bestActiveMech6.Int("heal_dice") > 0 && ConsumePerRoundFlag(initiator, "soul_drain_heal"))
                {
                    int num = UnityEngine.Random.Range(bestActiveMech6.Int("heal_dice"), bestActiveMech6.Int("heal_dice") * 6 + 1);
                    int damage = initiator.Damage;
                    GameHelper.HealDamage(initiator, initiator, num, GetUnitFact(initiator, bestActiveMech6.FeatureGuid));
                    int num2 = Math.Max(0, num - damage);
                    if (num2 > 0)
                    {
                        GrantTempHp(initiator, num2, "SouldrinkerShield");
                    }
                }
                else
                {
                    int num3 = SumEnergyDamageResult(evt.ResultList, DamageEnergyType.NegativeEnergy);
                    if (num3 > 0)
                    {
                        GrantTempHp(initiator, Math.Max(2, num3 / 2), "SouldrinkerShield");
                    }
                }
            }
            MechanicDef bestActiveMech7 = GetBestActiveMech(initiator, "soul_steal_shield");
            if (bestActiveMech7 != null && WeaponMatches(itemEntityWeapon, bestActiveMech7))
            {
                bool flag = (int)target.Stats.TemporaryHitPoints > 0 || target.Body?.SecondaryHand?.MaybeItem != null;
                if (!flag)
                {
                    foreach (Buff item3 in target.Buffs.Enumerable)
                    {
                        string text = item3?.Blueprint?.name;
                        if (text != null && (text.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Resist", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            flag = true;
                            break;
                        }
                    }
                }
                if (flag)
                {
                    int amount2 = UnityEngine.Random.Range(bestActiveMech7.Int("dice", 4), bestActiveMech7.Int("dice", 4) * 6 + 1);
                    GrantTempHp(initiator, amount2, "SoulStealShield");
                }
            }
            if (evt.AttackRoll.IsCriticalConfirmed)
            {
                MechanicDef bestActiveMech8 = GetBestActiveMech(initiator, "whistle_crit_detonate");
                if (bestActiveMech8 != null && WeaponMatches(itemEntityWeapon, bestActiveMech8) && !_inExtraDamage)
                {
                    int num4 = 0;
                    List<Buff> list = new List<Buff>();
                    foreach (Buff item4 in target.Buffs.Enumerable)
                    {
                        if (IsWhistleBleedBuff(item4))
                        {
                            int num5 = (item4.IsPermanent ? 2 : Math.Max(1, (int)Math.Ceiling(item4.TimeLeft.TotalSeconds / 6.0)));
                            num4 += num5 * bestActiveMech8.Int("dice_per_round", 5);
                            list.Add(item4);
                        }
                    }
                    if (num4 > 0)
                    {
                        foreach (Buff item5 in list)
                        {
                            item5.Remove();
                        }
                        _inExtraDamage = true;
                        try
                        {
                            Rulebook.Trigger(new RuleDealDamage(initiator, target, new DirectDamage(new DiceFormula(num4, DiceType.D6))));
                        }
                        finally
                        {
                            _inExtraDamage = false;
                        }
                    }
                }
                MechanicDef bestActiveMech9 = GetBestActiveMech(initiator, "crit_team_buff");
                if (bestActiveMech9 != null && WeaponMatches(itemEntityWeapon, bestActiveMech9))
                {
                    float meters = bestActiveMech9.Int("radius", 30).Feet().Meters;
                    foreach (UnitEntityData item6 in GameHelper.GetTargetsAround(initiator.Position, meters, checkLOS: false))
                    {
                        if (!item6.Descriptor.State.IsDead && initiator.IsAlly(item6))
                        {
                            ApplyTimedBuff(item6, initiator, bestActiveMech9.BuffGuid, bestActiveMech9.Int("rounds", 1));
                        }
                    }
                }
                MechanicDef bestActiveMech10 = GetBestActiveMech(initiator, "crit_smiting");
                if (bestActiveMech10 != null && WeaponMatches(itemEntityWeapon, bestActiveMech10))
                {
                    DispelTargetBuffs(initiator, target, bestActiveMech10.Int("dispel_cl", 25), bestActiveMech10.Int("dispel_count", 3), clone: false);
                }
            }
            foreach (MechanicDef activeMech3 in GetActiveMechs(initiator, "balance_dispel"))
            {
                if (WeaponMatches(itemEntityWeapon, activeMech3))
                {
                    bool flag2 = activeMech3.Bool("only_crit");
                    if (flag2 && evt.AttackRoll.IsCriticalConfirmed)
                    {
                        DispelTargetBuffs(initiator, target, activeMech3.Int("cl", 23), activeMech3.Int("count", 2), activeMech3.Bool("clone"));
                    }
                    else if (!flag2 && ConsumePerRoundFlag(initiator, "balance_dispel_norm"))
                    {
                        DispelTargetBuffs(initiator, target, activeMech3.Int("cl", 18), activeMech3.Int("count", 1), clone: false);
                    }
                }
            }
            if (FlameKills.TryGetValue(evt, out var burst) && (target.HPLeft <= 0 || target.Descriptor.State.IsDead))
                FlameBurst(initiator, target, burst);
            if (evt.AttackRoll.IsCriticalConfirmed || target.HPLeft <= 0)
            {
                if (evt.AttackRoll.IsCriticalConfirmed)
                {
                    MechanicDef bestActiveMech12 = GetBestActiveMech(initiator, "chaos_crit_hammer_steal");
                    if (bestActiveMech12 != null && WeaponMatches(itemEntityWeapon, bestActiveMech12))
                    {
                        BlueprintAbility abilityBp2 = GetAbilityBp(bestActiveMech12.GuidField("spell"));
                        TriggerSafeAutoSpell(initiator, target, abilityBp2, bestActiveMech12.Int("cl", 20), bestActiveMech12.Int("dc", 30));
                        DispelTargetBuffs(initiator, target, 25, 1, clone: true);
                        ApplyTimedBuff(initiator, initiator, bestActiveMech12.BuffGuid, bestActiveMech12.Int("rounds", 3));
                    }
                }
                MechanicDef bestActiveMech13 = GetBestActiveMech(initiator, "shadow_axe_crit_invis_touch");
                if (bestActiveMech13 != null && WeaponMatches(itemEntityWeapon, bestActiveMech13))
                {
                    ApplyTimedBuff(initiator, initiator, bestActiveMech13.GuidField("invis_buff"), 1);
                    ApplyTimedBuff(initiator, initiator, bestActiveMech13.GuidField("touch_buff"), 3);
                }
            }
            var chill = GetBestActiveMech(initiator, "kirin_chill");
            if (chill != null && WeaponMatches(itemEntityWeapon, chill) && initiator.IsEnemy(target))
                ApplyTimedBuff(target, initiator, chill.BuffGuid, chill.Int("rounds", 2));

            MechanicDef bestActiveMech14 = GetBestActiveMech(initiator, "kirin_ice_prison_burst");
            if (bestActiveMech14 != null && WeaponMatches(itemEntityWeapon, bestActiveMech14))
            {
                BlueprintBuff buffBp = GetBuffBp(bestActiveMech14.GuidField("cd_buff"));
                if (buffBp == null || initiator.Buffs.GetBuff(buffBp) == null)
                {
                    ApplyTimedBuff(initiator, initiator, bestActiveMech14.GuidField("cd_buff"), 99);
                    float meters2 = 15.Feet().Meters;
                    int difficultyClass = bestActiveMech14.Int("dc", 32);
                    foreach (UnitEntityData item7 in GameHelper.GetTargetsAround(target.Position, meters2, checkLOS: false))
                    {
                        if (!item7.Descriptor.State.IsDead && !initiator.IsAlly(item7) && initiator.IsEnemy(item7))
                        {
                            ApplyTimedBuff(item7, initiator, bestActiveMech14.GuidField("pen_buff"), 2);
                            if (!Rulebook.Trigger(new RuleSavingThrow(item7, SavingThrowType.Fortitude, difficultyClass)).Success)
                            {
                                ApplyTimedBuff(item7, initiator, bestActiveMech14.GuidField("para_buff"), 1);
                            }
                        }
                    }
                }
            }
        }
        if (evt.AttackRoll != null && evt.AttackRoll.IsHit && !_inExtraDamage && EnsurePartyAuras().HasAnyBindingTeamRes && _data != null && _data.MechanicsByKind.TryGetValue("binding_team_res_2d6", out var value3))
        {
            for (int i = 0; i < value3.Count; i++)
            {
                MechanicDef mechanicDef = value3[i];
                BlueprintBuff buffBp2 = GetBuffBp(mechanicDef.BuffGuid);
                if (buffBp2 != null && target.Buffs.GetBuff(buffBp2) != null)
                {
                    GameHelper.RemoveBuff(target, buffBp2);
                    _inExtraDamage = true;
                    try
                    {
                        ForceDamage damage2 = new ForceDamage(new ModifiableDiceFormula(new DiceFormula(mechanicDef.Int("dice", 2), DiceType.D6)), 0);
                        Rulebook.Trigger(new RuleDealDamage(initiator, target, damage2));
                    }
                    finally
                    {
                        _inExtraDamage = false;
                    }
                    break;
                }
            }
        }
        if (target.HPLeft <= 0 && initiator.IsPlayerFaction)
        {
            MechanicDef bestActiveMech15 = GetBestActiveMech(initiator, "nemesis_fury");
            if (bestActiveMech15 != null)
            {
                int num6 = bestActiveMech15.Int("max_ranks", 5);
                for (int j = 0; j < num6; j++)
                {
                    ApplyOrStackBuff(initiator, initiator, bestActiveMech15.BuffGuid, num6, bestActiveMech15.Int("rounds", 4));
                }
            }
        }
        if (!_inExtraDamage && initiator.IsPlayerFaction && initiator.IsEnemy(target))
        {
            MechanicDef bestActiveMech16 = GetBestActiveMech(initiator, "thunder_arc_bounce");
            if (bestActiveMech16 != null)
            {
                bool num7 = blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell && (blueprintAbility.SpellDescriptor & SpellDescriptor.Electricity) != 0;
                bool flag3 = HasEnergyDamageResult(evt.ResultList, DamageEnergyType.Electricity);
                if (num7 || flag3 || (itemEntityWeapon != null && WeaponMatches(itemEntityWeapon, bestActiveMech16)))
                {
                    BounceLightning(initiator, target, bestActiveMech16.Int("dice", 4), ignoreImm: true);
                }
            }
            else
            {
                MechanicDef bestActiveMech17 = GetBestActiveMech(initiator, "titan_lightning_2d6_bounce");
                if (bestActiveMech17 != null && itemEntityWeapon != null && WeaponMatches(itemEntityWeapon, bestActiveMech17))
                {
                    BounceLightning(initiator, target, bestActiveMech17.Int("dice", 2), ignoreImm: false);
                }
            }
        }
        if (initiator.IsPlayerFaction && blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell && initiator.IsEnemy(target))
        {
            if ((blueprintAbility.SpellDescriptor & SpellDescriptor.Cold) != SpellDescriptor.None || HasEnergyDamageResult(evt.ResultList, DamageEnergyType.Cold))
            {
                MechanicDef bestActiveMech18 = GetBestActiveMech(initiator, "apply_buff_on_cold_spell");
                if (bestActiveMech18 != null)
                {
                    ApplyTimedBuff(target, initiator, bestActiveMech18.BuffGuid, bestActiveMech18.Int("rounds", 2));
                }
            }
            int num8 = SumEnergyDamageResult(evt.ResultList, DamageEnergyType.Sonic);
            if ((blueprintAbility.SpellDescriptor & SpellDescriptor.Sonic) != SpellDescriptor.None || num8 > 0)
            {
                MechanicDef bestActiveMech19 = GetBestActiveMech(initiator, "apply_buff_on_sonic_spell");
                if (bestActiveMech19 != null)
                {
                    ApplyTimedBuff(target, initiator, bestActiveMech19.BuffGuid, bestActiveMech19.Int("rounds", 2));
                }
                MechanicDef bestActiveMech20 = GetBestActiveMech(initiator, "batu_sonic_stun_50");
                if (bestActiveMech20 != null)
                {
                    if (num8 < bestActiveMech20.Int("threshold", 50))
                    {
                        RuleAttackRoll attackRoll = evt.AttackRoll;
                        if (attackRoll == null || !attackRoll.IsCriticalConfirmed)
                        {
                            goto IL_1203;
                        }
                    }
                    bool flag4 = target.Descriptor.State.HasConditionImmunity(UnitCondition.Stunned);
                    ApplyTimedBuff(target, initiator, flag4 ? bestActiveMech20.GuidField("fallback_buff") : bestActiveMech20.GuidField("stun_buff"), 1);
                }
            }
            goto IL_1203;
        }
        goto IL_144b;
    IL_1203:
        if ((blueprintAbility.SpellDescriptor & SpellDescriptor.Fire) != SpellDescriptor.None)
        {
            MechanicDef bestActiveMech21 = GetBestActiveMech(initiator, "urgash_scorch");
            if (bestActiveMech21 != null)
            {
                ApplyTimedBuff(target, initiator, bestActiveMech21.BuffGuid, bestActiveMech21.Int("rounds", 3));
            }
        }
        if (blueprintAbility.School == SpellSchool.Necromancy || blueprintAbility.School == SpellSchool.Illusion || blueprintAbility.School == SpellSchool.Enchantment)
        {
            MechanicDef bestActiveMech22 = GetBestActiveMech(initiator, "soulreaver_shock");
            if (bestActiveMech22 != null)
            {
                ApplyTimedBuff(target, initiator, bestActiveMech22.BuffGuid, bestActiveMech22.Int("rounds", 2));
            }
        }
        MechanicDef bestActiveMech23 = GetBestActiveMech(initiator, "soul_slot_refund");
        if (bestActiveMech23 != null && evt.Result > 0)
        {
            RegisterSoulreaverTrigger(initiator, bestActiveMech23);
        }
        if (blueprintAbility.School == SpellSchool.Necromancy && evt.Result > 0)
        {
            MechanicDef bestActiveMech24 = GetBestActiveMech(initiator, "sandro_vamp_shield");
            if (bestActiveMech24 != null && bestActiveMech24.Int("necro_shield_pct") > 0)
            {
                int amount3 = Math.Max(2, evt.Result * bestActiveMech24.Int("necro_shield_pct") / 100);
                GrantTempHp(initiator, amount3, "SandroStaffShield");
            }
        }
        if ((blueprintAbility.School == SpellSchool.Necromancy || (blueprintAbility.SpellDescriptor & SpellDescriptor.MindAffecting) != SpellDescriptor.None) && evt.Result > 0)
        {
            MechanicDef bestActiveMech25 = GetBestActiveMech(initiator, "sandro_cloak_drain");
            if (bestActiveMech25 != null)
            {
                int num9 = (evt.Reason?.Context?.Params?.SpellLevel).GetValueOrDefault(1);
                if (num9 <= 0)
                {
                    num9 = Math.Max(1, (evt.Reason?.Ability?.SpellLevel).GetValueOrDefault(1));
                }
                GrantTempHp(initiator, num9 * bestActiveMech25.Int("mult", 4), "SandroCloakShield");
                HeroesEquipmentExpansion.ExpansionMechanics.ShareShield(initiator, num9 * bestActiveMech25.Int("mult", 4));
            }
        }
        goto IL_144b;
    IL_144b:
        if (!_inExtraDamage && target != initiator && !initiator.Descriptor.State.IsDead && evt.AttackRoll != null && evt.AttackRoll.IsHit && evt.AttackRoll.AttackType.IsMelee())
        {
            MechanicDef bestActiveMech26 = GetBestActiveMech(target, "melee_thorns_unholy");
            if (bestActiveMech26 != null)
            {
                _inExtraDamage = true;
                try
                {
                    EnergyDamage damage3 = new EnergyDamage(new DiceFormula(bestActiveMech26.Int("dice", 4), DiceType.D6), 0, DamageEnergyType.Unholy);
                    Rulebook.Trigger(new RuleDealDamage(target, initiator, damage3));
                }
                finally
                {
                    _inExtraDamage = false;
                }
                ApplyTimedBuff(initiator, target, bestActiveMech26.GuidField("debuff"), bestActiveMech26.Int("rounds", 2));
            }
        }
        if (evt.AttackRoll != null && evt.AttackRoll.IsHit && evt.AttackRoll.AttackType.IsMelee() && initiator.IsEnemy(target))
        {
            MechanicDef bestActiveMech27 = GetBestActiveMech(initiator, "cursed_sword_strike");
            if (bestActiveMech27 != null)
            {
                ApplyTimedBuff(target, initiator, bestActiveMech27.GuidField("debuff"), bestActiveMech27.Int("rounds", 2));
            }
        }
        if (initiator.IsPlayerFaction && !initiator.Descriptor.State.IsDead && evt.Result > 0)
        {
            bool num10 = blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell && blueprintAbility.School == SpellSchool.Necromancy;
            bool flag6 = evt.AttackRoll != null && evt.AttackRoll.IsHit && (evt.AttackRoll.AttackType.IsMelee() || evt.AttackRoll.AttackType.IsTouch());
            if (num10 || flag6)
            {
                MechanicDef bestActiveMech28 = GetBestActiveMech(initiator, "necro_melee_temp_hp_pct");
                if (bestActiveMech28 != null)
                {
                    int amount4 = Math.Max(1, evt.Result * bestActiveMech28.Int("pct", 20) / 100);
                    GrantTempHp(initiator, amount4, "BloodScarfShield");
                }
            }
        }
    }

    private static void BounceLightning(UnitEntityData atk, UnitEntityData primaryTarget, int dice, bool ignoreImm)
    {
        if (atk == null || primaryTarget == null || dice <= 0)
        {
            return;
        }
        UnitEntityData unitEntityData = (from u in GameHelper.GetTargetsAround(primaryTarget.Position, 15.Feet().Meters, checkLOS: false)
                                         where u != primaryTarget && u != atk && !u.Descriptor.State.IsDead && atk.IsEnemy(u) && !atk.IsAlly(u)
                                         orderby u.DistanceTo(primaryTarget.Position)
                                         select u).FirstOrDefault();
        if (unitEntityData == null)
        {
            return;
        }
        _inExtraDamage = true;
        try
        {
            EnergyDamage damage = new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, DamageEnergyType.Electricity)
            {
                IgnoreReduction = true,
                IgnoreImmunities = ignoreImm
            };
            Rulebook.Trigger(new RuleDealDamage(atk, unitEntityData, damage));
        }
        finally
        {
            _inExtraDamage = false;
        }
    }

    internal static int DispelTargetBuffs(UnitEntityData caster, UnitEntityData target, int fixedCl, int maxCount, bool clone)
    {
        if (caster == null || target?.Buffs == null || maxCount <= 0)
        {
            return 0;
        }
        using var snapshot = CombatBuffer<Buff>.Rent();
        var list = snapshot.Items;
        foreach (var b in target.Buffs.Enumerable)
        {
            var source = b.Context?.MaybeCaster;
            if (source == null ? b.IsNotDispelable || b.HiddenInInspector || !b.IsFromSpell
                               : !source.IsAlly(target) || b.Blueprint == null) continue;
            // Preserve the original order of equal-level effects when the dispel cap applies.
            int level = b.Context?.Params?.CasterLevel ?? 0;
            int pos = list.Count;
            while (pos > 0 && (list[pos - 1].Context?.Params?.CasterLevel ?? 0) < level) pos--;
            list.Insert(pos, b);
        }
        int num = 0;
        int characterLevel = caster.Descriptor.Progression.CharacterLevel;
        for (int i = 0; i < list.Count; i++)
        {
            if (num >= maxCount)
            {
                break;
            }
            Buff buff = list[i];
            if (!buff.IsNotDispelable && !buff.HiddenInInspector && buff.IsFromSpell)
            {
                RuleDispelMagic ruleDispelMagic = new RuleDispelMagic(caster, target, buff, RuleDispelMagic.CheckType.CasterLevel, StatType.Unknown, clone ? caster : null);
                if (fixedCl > characterLevel)
                {
                    ruleDispelMagic.Bonus += fixedCl - characterLevel;
                }
                else if (fixedCl < characterLevel)
                {
                    ruleDispelMagic.Bonus -= characterLevel - fixedCl;
                }
                if (Rulebook.Trigger(ruleDispelMagic).Success)
                {
                    num++;
                }
            }
        }
        return num;
    }

    private static bool HasEnergyDamageResult(IReadOnlyList<DamageValue> list, DamageEnergyType energyType)
    {
        if (list == null)
        {
            return false;
        }
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Source is EnergyDamage energyDamage && energyDamage.EnergyType == energyType)
            {
                return true;
            }
        }
        return false;
    }

    private static int SumEnergyDamageResult(IReadOnlyList<DamageValue> list, DamageEnergyType energyType)
    {
        if (list == null)
        {
            return 0;
        }
        int num = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Source is EnergyDamage energyDamage && energyDamage.EnergyType == energyType)
            {
                num += list[i].FinalValue;
            }
        }
        return num;
    }

    public void OnEventAboutToTrigger(RuleHealDamage evt)
    {
        if (Main.Enabled && !(evt?.Target == null))
        {
            if (evt.Initiator != null && evt.Initiator == evt.Target && HasActiveKind(evt.Initiator, "sandro_vamp_shield"))
            {
                UnitPreHealDamage[evt.Target] = evt.Target.Damage;
            }
            PartyAuraIndex partyAuraIndex = EnsurePartyAuras();
            if (partyAuraIndex.HasWhistleRegenHalf && partyAuraIndex.BestWhistleRegenHalf != null && HasWhistleBleed(evt.Target))
            {
                evt.HealResistance.Set(0.5f, GetUnitFact(partyAuraIndex.WhistleRegenHalfCaster, partyAuraIndex.BestWhistleRegenHalf.FeatureGuid));
            }
        }
    }

    public void OnEventDidTrigger(RuleHealDamage evt)
    {
        if (!Main.Enabled || evt?.Target == null)
        {
            return;
        }
        UnitPreHealDamage.TryGetValue(evt.Target, out var value);
        UnitPreHealDamage.Remove(evt.Target);
        UnitEntityData initiator = evt.Initiator;
        UnitEntityData target = evt.Target;
        BlueprintAbility blueprintAbility = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (initiator != null && blueprintAbility != null && blueprintAbility.Type == AbilityType.Spell && target.IsPlayerFaction)
        {
            MechanicDef bestActiveMech = GetBestActiveMech(initiator, "rose_school_pen");
            if (bestActiveMech != null && bestActiveMech.Bool("cleanse"))
            {
                TryCleanseRoseConditions(target);
            }
        }
        if (!(initiator != null) || !(target == initiator) || blueprintAbility == null)
        {
            return;
        }
        MechanicDef bestActiveMech2 = GetBestActiveMech(initiator, "sandro_vamp_shield");
        if (bestActiveMech2 != null && (blueprintAbility.AssetGuid == bestActiveMech2.GuidField("vamp_guid") || blueprintAbility.name.IndexOf("VampiricTouch", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            int num = Math.Max(0, value - target.Damage);
            int value2 = evt.Value;
            int num2 = Math.Max(0, value2 - num);
            if (num2 > 0)
            {
                GrantTempHp(initiator, num2, "SandroVampShield");
            }
        }
    }

    private static bool HasWhistleBleed(UnitEntityData unit)
    {
        if (unit?.Buffs == null)
        {
            return false;
        }
        foreach (Buff item in unit.Buffs.Enumerable)
        {
            if (IsWhistleBleedBuff(item))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsWhistleBleedBuff(Buff b)
    {
        if (b?.Blueprint == null)
        {
            return false;
        }
        if ((b.Blueprint.name ?? "").IndexOf("whistlebone_bleed", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return ((b.Context?.SpellDescriptor ?? SpellDescriptor.None) & SpellDescriptor.Bleed) != 0;
        }
        return true;
    }

    private static void RegisterSoulreaverTrigger(UnitEntityData caster, MechanicDef m)
    {
        if (caster?.Descriptor == null || m == null)
        {
            return;
        }
        if (!SoulStates.TryGetValue(caster, out var value))
        {
            value = (SoulStates[caster] = new SoulState());
        }
        int num = m.Int("max_level", 4);
        int num2 = m.Int("max_combat_refunds", 2);
        if (value.CombatCount >= num2)
        {
            return;
        }
        int num3 = CurrentRound(caster);
        if (num >= 10)
        {
            if (value.LastChargeRound != num3 && (FindBestRefundableLevel(caster, value, SoulHigh) >= 0 || FindBestRefundableLevel(caster, value, SoulMid) >= 0 || FindBestRefundableLevel(caster, value, SoulLow) >= 0))
            {
                value.LastChargeRound = num3;
                value.Charges++;
                TryRedeemSoulreaver(caster, value, settling: false);
            }
        }
        else if (value.LastChargeRound != num3)
        {
            int[] levels = ((num >= 6) ? SoulMidPool : SoulLow);
            int num4 = FindBestRefundableLevel(caster, value, levels);
            if (num4 > 0 && RefundOneSpellSlot(caster, num4))
            {
                value.LastChargeRound = num3;
                value.CombatCount++;
                value.DailyUsed[num4] = ((!value.DailyUsed.TryGetValue(num4, out var value2)) ? 1 : (value2 + 1));
            }
        }
    }

    private static void TryRedeemSoulreaver(UnitEntityData caster, SoulState state, bool settling)
    {
        if (caster == null || state == null || state.Charges <= 0)
        {
            return;
        }
        int num = FindBestRefundableLevel(caster, state, SoulHigh);
        int num2 = FindBestRefundableLevel(caster, state, SoulMid);
        int num3 = FindBestRefundableLevel(caster, state, SoulLow);
        if (num > 0)
        {
            if (state.Charges >= 3 && RefundOneSpellSlot(caster, num))
            {
                state.Charges -= 3;
                state.DailyUsed[num] = ((!state.DailyUsed.TryGetValue(num, out var value)) ? 1 : (value + 1));
                return;
            }
            if (!settling)
            {
                return;
            }
        }
        if (num2 > 0)
        {
            if (state.Charges >= 2 && RefundOneSpellSlot(caster, num2))
            {
                state.Charges -= 2;
                state.DailyUsed[num2] = ((!state.DailyUsed.TryGetValue(num2, out var value2)) ? 1 : (value2 + 1));
                return;
            }
            if (!settling)
            {
                return;
            }
        }
        if (num3 > 0 && state.Charges >= 1 && RefundOneSpellSlot(caster, num3))
        {
            state.Charges--;
            state.DailyUsed[num3] = ((!state.DailyUsed.TryGetValue(num3, out var value3)) ? 1 : (value3 + 1));
        }
    }

    private static int FindBestRefundableLevel(UnitEntityData caster, SoulState state, int[] levels)
    {
        foreach (int num in levels)
        {
            int num2 = num switch
            {
                8 => 3,
                9 => 2,
                10 => 1,
                _ => 4,
            };
            state.DailyUsed.TryGetValue(num, out var value);
            if (value < num2 && CanRefundLevel(caster, num))
            {
                return num;
            }
        }
        return -1;
    }

    private static bool CanRefundLevel(UnitEntityData unit, int level)
    {
        foreach (Kingmaker.UnitLogic.Spellbook spellbook in unit.Descriptor.Spellbooks)
        {
            if (spellbook == null)
            {
                continue;
            }
            if (spellbook.Blueprint.Spontaneous)
            {
                if (spellbook.GetSpontaneousSlots(level) < spellbook.GetSpellsPerDay(level))
                {
                    return true;
                }
            }
            else
            {
                if (!spellbook.Blueprint.MemorizeSpells)
                {
                    continue;
                }
                foreach (SpellSlot memorizedSpell in spellbook.GetMemorizedSpells(level))
                {
                    if (!memorizedSpell.Available)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private static bool RefundOneSpellSlot(UnitEntityData unit, int level)
    {
        foreach (Kingmaker.UnitLogic.Spellbook spellbook in unit.Descriptor.Spellbooks)
        {
            if (spellbook == null)
            {
                continue;
            }
            if (spellbook.Blueprint.Spontaneous && spellbook.GetSpontaneousSlots(level) < spellbook.GetSpellsPerDay(level))
            {
                spellbook.RestoreSpontaneousSlots(level, 1);
                return true;
            }
            if (!spellbook.Blueprint.MemorizeSpells)
            {
                continue;
            }
            using var slots = CombatBuffer<SpellSlot>.Copy(spellbook.GetMemorizedSpells(level));
            var list = slots.Items;
            for (int num = list.Count - 1; num >= 0; num--)
            {
                if (!list[num].Available)
                {
                    list[num].Available = true;
                    return true;
                }
            }
        }
        return false;
    }
}
