using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Facts;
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
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.Buffs.Blueprints;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Mechanics.Components;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using TurnBased.Controllers;
using UnityEngine;
using UnityModManagerNet;

namespace HeroesEquipmentExpansion
{
    /// <summary>
    /// EventBus-driven runtime mechanics engine for HeroesEquipmentExpansion 0.2.0.
    /// Zero persistent custom fact components are added to saves.
    /// </summary>
    internal sealed partial class ExpansionMechanics :
        IGlobalRulebookHandler<RuleCalculateAbilityParams>,
        IGlobalRulebookHandler<RuleRollD20>,
        IGlobalRulebookHandler<RuleSpellResistanceCheck>,
        IGlobalRulebookHandler<RuleSavingThrow>,
        IGlobalRulebookHandler<RuleCastSpell>,
        IGlobalRulebookHandler<RuleCalculateAttacksCount>,
        IGlobalRulebookHandler<RuleCalculateAttackBonus>,
        IGlobalRulebookHandler<RuleCalculateWeaponStats>,
        IGlobalRulebookHandler<RuleAttackWithWeapon>,
        IGlobalRulebookHandler<RuleCalculateAC>,
        IGlobalRulebookHandler<RuleAttackRoll>,
        IGlobalRulebookHandler<RulePrepareDamage>,
        IGlobalRulebookHandler<RuleCalculateDamage>,
        IGlobalRulebookHandler<RuleDealDamage>,
        IGlobalRulebookHandler<RuleHealDamage>,
        IUnitBuffHandler,
        IPartyCombatHandler,
        ITurnBasedModeHandler,
        IUnitRestHandler
    {
        private static ExpansionMechanics _instance;
        private static ModData _data;
        private static UnityModManager.ModEntry _entry;
        private static bool _subscribed;

        private static readonly BlueprintGuid AlignmentEvilFactGuid =
            BlueprintGuid.Parse("1f0ca3b59c9f4408b06236e2f90e8e9d"); // Fallback check via Descriptor.Alignment too
        private static readonly BlueprintGuid UndeadTypeGuid =
            BlueprintGuid.Parse("734a29b693e9ec346ba2951b27987e33"); // Traits/Races/Common/UndeadType
        private static readonly BlueprintGuid WeaponTrainingFactGuid =
            BlueprintGuid.Parse("e26c4738126f772409f4e9214017309e"); // WeaponTrainingSelection

        private static readonly Dictionary<BlueprintGuid, BlueprintUnitFact> FactCache = new Dictionary<BlueprintGuid, BlueprintUnitFact>();
        private static readonly Dictionary<BlueprintGuid, BlueprintBuff> BuffCache = new Dictionary<BlueprintGuid, BlueprintBuff>();
        private static readonly Dictionary<BlueprintGuid, BlueprintAbility> AbilityCache = new Dictionary<BlueprintGuid, BlueprintAbility>();
        private static readonly Dictionary<BlueprintGuid, BlueprintAbilityResource> ResourceCache = new Dictionary<BlueprintGuid, BlueprintAbilityResource>();

        private static readonly List<BlueprintGuid> AllPerCombatResourceGuids = new List<BlueprintGuid>();
        private static readonly List<BlueprintGuid> AllCooldownBuffGuids = new List<BlueprintGuid>();
        private static readonly HashSet<BlueprintGuid> AshEffectBuffGuids = new HashSet<BlueprintGuid>();
        private static readonly Dictionary<BlueprintGuid, MechanicDef> HolyAuraByBuffGuid = new Dictionary<BlueprintGuid, MechanicDef>();
        private static readonly Dictionary<BlueprintGuid, MechanicDef> CustomActiveByAbilityGuid = new Dictionary<BlueprintGuid, MechanicDef>();
        private static readonly Dictionary<BlueprintGuid, MechanicDef> ManaRecallByAbilityGuid = new Dictionary<BlueprintGuid, MechanicDef>();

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
            public bool HasAnyPartyBreathOfLife;
            public bool HasAnyRound1Invis;

            public void Reset()
            {
                HasAnyPartyBreathOfLife = false;
                HasAnyRound1Invis = false;
            }
        }

        private static readonly Dictionary<UnitEntityData, UnitMechCache> UnitCaches = new Dictionary<UnitEntityData, UnitMechCache>();
        private static readonly PartyAuraIndex PartyAuras = new PartyAuraIndex();
        private static readonly List<MechanicDef> EmptyMechList = new List<MechanicDef>(0);
        private static readonly List<UnitEntityData> StaleUnitsBuffer = new List<UnitEntityData>();

        private static int _combatId = 1;
        private static int _tbmRound;
        private static TimeSpan _combatStartTime;
        private static bool _inExtraAttack;
        private static bool _inExtraDamage;
        private static bool _inAutoSpell;

        private static readonly Dictionary<UnitEntityData, int> RoundTracker = new Dictionary<UnitEntityData, int>();
        private static readonly HashSet<(UnitEntityData unit, string key)> PerRoundFlags = new HashSet<(UnitEntityData, string)>();
        private static readonly Dictionary<(UnitEntityData unit, string key), int> PerCombatCounts = new Dictionary<(UnitEntityData, string), int>();
        private static readonly Dictionary<(UnitEntityData unit, string key), int> DailyCounts = new Dictionary<(UnitEntityData, string), int>();

        private const string ModifierSourcePrefix = "HeroesEquipmentExpansion.runtime.";

        private sealed class TrackedModifier
        {
            public ModifiableValue Stat;
            public ModifiableValue.Modifier Mod;
            public DateTime? ExpireGameTime;
            public string Tag;
        }
        private static readonly Dictionary<UnitEntityData, List<TrackedModifier>> UnitTrackedMods = new Dictionary<UnitEntityData, List<TrackedModifier>>();
        private static readonly Dictionary<UnitEntityData, int> AoOExtraApplied = new Dictionary<UnitEntityData, int>();

        // Transient per-cast / per-combat mechanic states
        private static readonly HashSet<UnitEntityData> WarlordNextTouchSurge = new HashSet<UnitEntityData>();
        private static readonly ConditionalWeakTable<RuleAttackWithWeapon, object> ActiveWarlordTouchAttacks =
            new ConditionalWeakTable<RuleAttackWithWeapon, object>();
        private static readonly Dictionary<UnitEntityData, TimeSpan> LastStandActiveUntil = new Dictionary<UnitEntityData, TimeSpan>();
        private sealed class DamageOutcome
        {
            public int HPBefore;
            public bool WasDoomed;
            public MechanicDef Rescue;
            public UnitEntityData Saviour;
        }

        private static readonly ConditionalWeakTable<RuleDealDamage, DamageOutcome> DamageOutcomes =
            new ConditionalWeakTable<RuleDealDamage, DamageOutcome>();
        private static readonly ConditionalWeakTable<RuleCastSpell, List<Buff>> ConsumedSpellBuffs =
            new ConditionalWeakTable<RuleCastSpell, List<Buff>>();
        private static readonly Dictionary<RuleAttackWithWeapon, (UnitEntityData wearer, MechanicDef mech)> PendingRipostes =
            new Dictionary<RuleAttackWithWeapon, (UnitEntityData, MechanicDef)>();

        internal static void Init(ModData data, UnityModManager.ModEntry entry)
        {
            _data = data;
            _entry = entry;
            IndexManifestMechanics();

            if (_instance == null)
                _instance = new ExpansionMechanics();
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
            AshEffectBuffGuids.Clear();
            HolyAuraByBuffGuid.Clear();
            CustomActiveByAbilityGuid.Clear();
            ManaRecallByAbilityGuid.Clear();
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
            var seenCd = new HashSet<BlueprintGuid>();

            for (int i = 0; i < _data.Mechanics.Count; i++)
            {
                var m = _data.Mechanics[i];
                if (m.PerCombatResGuid != BlueprintGuid.Empty && seenRes.Add(m.PerCombatResGuid))
                    AllPerCombatResourceGuids.Add(m.PerCombatResGuid);
                if (m.Kind == "per_combat_resource")
                {
                    var rg = m.ResourceGuid != BlueprintGuid.Empty ? m.ResourceGuid : m.GuidField("res");
                    if (rg != BlueprintGuid.Empty && seenRes.Add(rg))
                        AllPerCombatResourceGuids.Add(rg);
                }

                var cdG = m.GuidField("cd_buff");
                if (cdG != BlueprintGuid.Empty && seenCd.Add(cdG))
                    AllCooldownBuffGuids.Add(cdG);

                if (m.Kind == "mana_recall")
                {
                    var ag = m.AbilityGuid != BlueprintGuid.Empty ? m.AbilityGuid : m.GuidField("abil");
                    if (ag != BlueprintGuid.Empty)
                        ManaRecallByAbilityGuid[ag] = m;
                }
                else if (m.Kind == "aura_holy_vs_evil_undead")
                {
                    if (m.BuffGuid != BlueprintGuid.Empty)
                        HolyAuraByBuffGuid[m.BuffGuid] = m;
                }
                else if (m.Kind == "custom_active_effect")
                {
                    var ag = m.AbilityGuid != BlueprintGuid.Empty ? m.AbilityGuid : m.GuidField("abil");
                    if (ag != BlueprintGuid.Empty)
                        CustomActiveByAbilityGuid[ag] = m;
                    var ashEffectBuff = m.GuidField("enemy_buff");
                    if (ashEffectBuff != BlueprintGuid.Empty && string.Equals(m.Str("effect"), "tuidhana_ashes_aura", StringComparison.OrdinalIgnoreCase))
                        AshEffectBuffGuids.Add(ashEffectBuff);
                }
            }
        }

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
            var modifiers = UnitTrackedMods.Values.SelectMany(mods => mods).ToArray();
            UnitTrackedMods.Clear();
            foreach (var tracked in modifiers)
                tracked.Mod.Remove();
            AoOExtraApplied.Clear();
            FirstHighSpellCtxByCaster.Clear();
            WarlordNextTouchSurge.Clear();
            LastStandActiveUntil.Clear();
            PendingTuidhanaKills.Clear();
            PendingRipostes.Clear();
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
                if (bp == null || !fact.IsActive || fact.IsDisposed)
                    continue;
                var guid = bp.AssetGuid;
                if (!_data.MechanicsByFeatureGuid.TryGetValue(guid, out var mechs) || cache.FactByGuid.ContainsKey(guid))
                    continue;

                cache.FactByGuid[guid] = fact;

                for (int j = 0; j < mechs.Count; j++)
                {
                    var m = mechs[j];
                    if (!cache.ActiveByKind.TryGetValue(m.Kind, out var list))
                        cache.ActiveByKind[m.Kind] = list = new List<MechanicDef>(2);
                    list.Add(m);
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

                if (c.BestByKind.ContainsKey("party_death_breath_of_life"))
                    PartyAuras.HasAnyPartyBreathOfLife = true;
                if (c.BestByKind.ContainsKey("combat_round1_invis_extra_atk"))
                    PartyAuras.HasAnyRound1Invis = true;
            }
            return PartyAuras;
        }

        internal static void SyncUnit(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null || unit.Descriptor == null || _data == null)
                return;

            InvalidateUnit(unit);
            GetOrBuildUnitCache(unit);

            // Sync extra AoO from melee_hit_free_riposte (Pauldrons of the Avenger +2 AoO)
            int desiredExtraAoO = 0;
            var ripostes = GetActiveMechs(unit, "melee_hit_free_riposte");
            for (int i = 0; i < ripostes.Count; i++)
                desiredExtraAoO = Math.Max(desiredExtraAoO, ripostes[i].Int("extra_aoo", 0));

            AoOExtraApplied.TryGetValue(unit, out int currentExtraAoO);
            if (currentExtraAoO != desiredExtraAoO)
            {
                RemoveTrackedByTag(unit, "AoOExtra");
                if (desiredExtraAoO > 0)
                {
                    var mod = AddTrackedStatModifier(unit.Stats.AttackOfOpportunityCount, desiredExtraAoO, "AoOExtra");
                    RecordTrackedMod(unit, unit.Stats.AttackOfOpportunityCount, mod, "AoOExtra", null);
                }
                AoOExtraApplied[unit] = desiredExtraAoO;
            }

            CleanupExpiredTrackedMods(unit);
        }

        internal static void TickTrackedModifiers()
        {
            foreach (var unit in UnitTrackedMods.Keys.ToArray())
                CleanupExpiredTrackedMods(unit);
        }

        internal static void SyncPartyWide()
        {
            if (!Main.Enabled || _data == null)
                return;

            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;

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

        private static int CurrentRound(UnitEntityData unit)
        {
            if (CombatController.IsInTurnBasedCombat())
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
                WarlordNextTouchSurge.Remove(unit);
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

        private static StatType GetBestCombatOrMentalStat(UnitEntityData unit)
        {
            if (unit?.Stats == null)
                return StatType.Strength;
            int bestVal = unit.Stats.Strength;
            StatType bestStat = StatType.Strength;
            void Check(StatType st, int v)
            {
                if (v > bestVal)
                {
                    bestVal = v;
                    bestStat = st;
                }
            }
            Check(StatType.Dexterity, unit.Stats.Dexterity);
            Check(StatType.Constitution, unit.Stats.Constitution);
            Check(StatType.Intelligence, unit.Stats.Intelligence);
            Check(StatType.Wisdom, unit.Stats.Wisdom);
            Check(StatType.Charisma, unit.Stats.Charisma);
            return bestStat;
        }

        private static int GetDynamicSaveDc(UnitEntityData caster, MechanicDef m)
        {
            int bonus = m.Int("dc_bonus", 0);
            string dcMode = m.Str("dc_mode", "dyn");
            if (string.Equals(dcMode, "fixed", StringComparison.OrdinalIgnoreCase) && m.Int("dc", 0) > 0)
                return m.Int("dc", 30);

            int level = caster?.Descriptor?.Progression?.CharacterLevel ?? 20;
            string statMode = m.Str("dc_stat", "best");
            StatType st = string.Equals(statMode, "mental", StringComparison.OrdinalIgnoreCase)
                ? GetBestMentalStat(caster)
                : GetBestCombatOrMentalStat(caster);
            int statMod = caster?.Stats?.GetStat<ModifiableValueAttributeStat>(st)?.Bonus ?? 0;
            return 10 + (level / 2) + Math.Max(0, statMod) + bonus;
        }

        private static bool IsEvilUnit(UnitEntityData unit)
        {
            if (unit?.Descriptor == null)
                return false;
            try
            {
                return unit.Descriptor.Alignment.ValueRaw.HasComponent(AlignmentComponent.Evil);
            }
            catch (Exception)
            {
                return false;
            }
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

        private static ModifiableValue.Modifier AddTrackedStatModifier(ModifiableValue stat, int amount, string tag)
        {
            return stat.AddModifier(new ModifiableValue.Modifier
            {
                ModValue = amount,
                ModDescriptor = ModifierDescriptor.UntypedStackable,
                SourceComponent = ModifierSourcePrefix + tag,
            });
        }

        [HarmonyPatch(typeof(ModifiableValue), "PersistentModifierList", MethodType.Getter)]
        private static class RuntimeModifierSavePatch
        {
            private static void Postfix(List<ModifiableValue.Modifier> __result)
            {
                __result?.RemoveAll(m => m?.SourceComponent?.StartsWith(ModifierSourcePrefix, StringComparison.Ordinal) == true);
            }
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
                if (list[i].Mod.AppliedTo == null || (list[i].ExpireGameTime.HasValue && nowTicks >= list[i].ExpireGameTime.Value.Ticks))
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
                    if (existingList[i].Tag == tag && existingList[i].Mod.ModValue >= amount)
                        return;
                }
            }
            RemoveTrackedByTag(unit, tag);
            var mod = AddTrackedStatModifier(unit.Stats.TemporaryHitPoints, amount, tag);
            RecordTrackedMod(unit, unit.Stats.TemporaryHitPoints, mod, tag, new Rounds(rounds).Seconds);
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

        private static void RemoveCooldownBuffs()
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

        private static bool TrySpendResourceOrCounter(UnitEntityData unit, MechanicDef m, string scopeTag)
        {
            int maxPerDay = m.Int("max_per_day", 0);
            int maxPerCombat = m.Int("max_per_combat", 0);
            var dKey = (unit, scopeTag + "_day_" + m.Slug);
            var cKey = (unit, scopeTag + "_combat_" + m.Slug);
            DailyCounts.TryGetValue(dKey, out int usedDay);
            PerCombatCounts.TryGetValue(cKey, out int usedCombat);
            if ((maxPerDay > 0 && usedDay >= maxPerDay) || (maxPerCombat > 0 && usedCombat >= maxPerCombat))
                return false;

            var resG = m.ResourceGuid != BlueprintGuid.Empty ? m.ResourceGuid : m.GuidField("res");
            if (resG == BlueprintGuid.Empty)
                resG = m.PerCombatResGuid;
            if (resG != BlueprintGuid.Empty)
            {
                var resource = GetResourceBp(resG);
                if (resource == null || unit.Resources?.HasEnoughResource(resource, 1) != true)
                    return false;
                unit.Resources.Spend(resource, 1);
            }
            if (maxPerDay > 0)
                DailyCounts[dKey] = usedDay + 1;
            if (maxPerCombat > 0)
                PerCombatCounts[cKey] = usedCombat + 1;
            return true;
        }

        private static void ApplyRound1CombatInvis()
        {
            var party = Game.Instance?.Player?.PartyAndPets;
            if (party == null)
                return;

            for (int i = 0; i < party.Count; i++)
            {
                var u = party[i];
                if (u == null || u.Descriptor == null || u.Descriptor.State.IsDead)
                    continue;
                var mechs = GetActiveMechs(u, "combat_round1_invis_extra_atk");
                if (mechs.Count == 0)
                    continue;
                for (int j = 0; j < mechs.Count; j++)
                {
                    var m = mechs[j];
                    var key = (u, "r1_invis_" + m.Slug);
                    if (PerCombatCounts.TryGetValue(key, out int done) && done > 0)
                        continue;
                    PerCombatCounts[key] = 1;
                    var invisG = m.BuffGuid != BlueprintGuid.Empty ? m.BuffGuid : m.GuidField("invis_buff");
                    if (invisG != BlueprintGuid.Empty)
                        ApplyTimedBuff(u, u, invisG, m.Int("rounds", 1));
                }
            }
        }

        // ------------------------- Combat / Rest / Turn Hooks -------------------------

        public void HandlePartyCombatStateChanged(bool inCombat)
        {
            if (!Main.Enabled)
                return;

            _combatId++;
            _tbmRound = CombatController.IsInTurnBasedCombat() ? 1 : 0;
            _combatStartTime = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
            RoundTracker.Clear();
            PerRoundFlags.Clear();
            PerCombatCounts.Clear();
            FirstHighSpellCtxByCaster.Clear();
            WarlordNextTouchSurge.Clear();
            LastStandActiveUntil.Clear();
            PendingRipostes.Clear();

            if (!inCombat)
            {
                RestoreAllPerCombatResources();
                RemoveCooldownBuffs();
            }
            else if (EnsurePartyAuras().HasAnyRound1Invis)
            {
                ApplyRound1CombatInvis();
            }
        }

        public void HandleSurpriseRoundStarted() { _tbmRound = 0; }
        public void HandleRoundStarted(int round) { _tbmRound = round; }

        public void HandleTurnStarted(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null)
                return;

            if (unit.IsPlayerFaction)
            {
                CheckRoundRollover(unit);
                if (IsFirstRound(unit) && HasActiveKind(unit, "combat_round1_invis_extra_atk"))
                {
                    var mechs = GetActiveMechs(unit, "combat_round1_invis_extra_atk");
                    for (int i = 0; i < mechs.Count; i++)
                    {
                        var m = mechs[i];
                        var key = (unit, "r1_invis_" + m.Slug);
                        if (!PerCombatCounts.ContainsKey(key))
                        {
                            PerCombatCounts[key] = 1;
                            var invisG = m.BuffGuid != BlueprintGuid.Empty ? m.BuffGuid : m.GuidField("invis_buff");
                            if (invisG != BlueprintGuid.Empty)
                                ApplyTimedBuff(unit, unit, invisG, m.Int("rounds", 1));
                        }
                    }
                }
            }

            CleanupExpiredTrackedMods(unit);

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

            RestoreAllPerCombatResources();
            RemoveCooldownBuffs();
        }

        // ------------------------- Buff Hooks -------------------------

        public void HandleBuffDidAdded(Buff buff)
        {
            if (!Main.Enabled || buff?.Owner?.Unit == null || buff.Context == null)
                return;
            if (buff.IsDisposed)
                return;

            var target = buff.Owner.Unit;
            var caster = buff.Context.MaybeCaster;

            // W3 Crag Hack Helmet: cc_downgrade (stun/paralysis/confusion -> 1rd staggered, max 2/combat)
            if (target.IsPlayerFaction && (caster == null || target.IsEnemy(caster) && !target.IsAlly(caster)))
            {
                if (IsStrongControlBuff(buff))
                {
                    var ccList = GetActiveMechs(target, "cc_downgrade");
                    for (int i = 0; i < ccList.Count; i++)
                    {
                        var cc = ccList[i];
                        int maxC = cc.Int("max_per_combat", 2);
                        var key = (target, "cc_down_" + cc.Slug);
                        PerCombatCounts.TryGetValue(key, out int used);
                        if (used < maxC)
                        {
                            var stagG = cc.GuidField("staggered_buff");
                            if (stagG == BlueprintGuid.Empty) stagG = cc.BuffGuid;
                            if (stagG == buff.Blueprint.AssetGuid || GetBuffBp(stagG) == null)
                                continue;
                            PerCombatCounts[key] = used + 1;
                            buff.Remove();
                            if (stagG != BlueprintGuid.Empty)
                                ApplyTimedBuff(target, target, stagG, cc.Int("rounds", 1));
                            return;
                        }
                    }
                }
            }

            TryRewardTuidhanaControlBuff(buff, caster, target);
        }

        public void HandleBuffDidRemoved(Buff buff) { }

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

        // ------------------------- Ability Params, D20 Rerolls, SR, Saves, Cast -------------------------

        public void OnEventAboutToTrigger(RuleCalculateAbilityParams evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;

            if (_inAutoSpell)
                return;

            var spell = evt.AbilityData;
            if (spell?.Spellbook != null && spell.SourceItem == null && spell.Blueprint.Type == AbilityType.Spell
                && (spell.Blueprint.AvailableMetamagic & Metamagic.Empower) != 0
                && spell.MetamagicData?.Has(Metamagic.Empower) != true)
            {
                var feedback = FindSpellBuff(evt.Initiator, "sr_feedback_empower");
                if (feedback != null && !evt.HasMetamagic(Metamagic.Empower))
                    evt.AddMetamagic(Metamagic.Empower);
            }

            var matchedDyn = ResolveDynamicAbility(evt);
            if (matchedDyn != null)
            {
                if (matchedDyn.ClMode == "dyn")
                    evt.ReplaceCasterLevel = Math.Max(1, evt.Initiator.Descriptor.Progression.CharacterLevel + matchedDyn.ClBonus);
                else if (matchedDyn.ClMode == "fixed" && matchedDyn.ClValue > 0)
                    evt.ReplaceCasterLevel = matchedDyn.ClValue;
                if (matchedDyn.DcMode == "fixed" && matchedDyn.DcValue > 0)
                    evt.ReplaceDC = matchedDyn.DcValue;
                else if (matchedDyn.DcMode == "dyn")
                {
                    evt.ReplaceDC = null;
                    evt.ReplaceStat = GetBestMentalStat(evt.Initiator);
                    if (matchedDyn.DcBonus != 0)
                        evt.AddBonusDC(matchedDyn.DcBonus);
                    if (matchedDyn.SpellLevel >= 0)
                        evt.ReplaceSpellLevel = matchedDyn.SpellLevel;
                }
            }
        }

        public void OnEventDidTrigger(RuleCalculateAbilityParams evt) { }

        private static DynamicAbilityDef ResolveDynamicAbility(RuleCalculateAbilityParams evt)
        {
            if (_data?.DynamicAbilitiesByGuid == null || _data.DynamicAbilitiesByGuid.Count == 0)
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

        public void OnEventAboutToTrigger(RuleRollD20 evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || !evt.Initiator.IsPlayerFaction)
                return;

            var unit = evt.Initiator;
            var prev = Rulebook.CurrentContext?.PreviousEvent;
            if (prev == null)
                return;

            // M1 Crystal Eyeglass: spell penetration & dispel magic roll twice take best
            if (prev is RuleSpellResistanceCheck || prev is RuleDispelMagic)
            {
                var rerollMech = GetBestActiveMech(unit, "spell_reroll_pen_dispel");
                if (rerollMech != null)
                    evt.AddReroll(1, true, GetUnitFact(unit, rerollMech.FeatureGuid));
            }
            // Shadow Hunter 4pc: initiative roll twice take best
            else if (prev is RuleInitiativeRoll)
            {
                var initMech = GetBestActiveMech(unit, "combat_round1_flatfooted");
                if (initMech != null)
                    evt.AddReroll(1, true, GetUnitFact(unit, initMech.FeatureGuid));
            }
        }

        public void OnEventDidTrigger(RuleRollD20 evt) { }

        public void OnEventAboutToTrigger(RuleSpellResistanceCheck evt) { }

        public void OnEventDidTrigger(RuleSpellResistanceCheck evt)
        {
            if (!Main.Enabled || evt?.Target == null || evt.Initiator == null)
                return;

            // M3 Archmage Gauntlets: sr_feedback_empower
            // Strictly require enemy spellcaster so allies cannot self-farm SR feedback.
            var wearer = evt.Target;
            var caster = evt.Initiator;
            if (!wearer.IsPlayerFaction || caster == wearer || caster.IsPlayerFaction || !wearer.IsEnemy(caster))
                return;
            if (!evt.IsSpellResisted || evt.TargetIsImmune || evt.Roll == null)
                return;
            if (evt.Ability == null || evt.Ability.Type != AbilityType.Spell)
                return;

            var m = GetBestActiveMech(wearer, "sr_feedback_empower");
            if (m == null || GetBuffBp(m.BuffGuid) == null)
                return;

            int limit = Math.Max(0, m.Int("per_round", 1));
            for (int i = 0; i < limit; i++)
            {
                if (!ConsumePerRoundFlag(wearer, "sr_feedback_" + i))
                    continue;
                ApplyTimedBuff(wearer, wearer, m.BuffGuid, m.Int("rounds", 3));
                break;
            }
        }

        public void OnEventAboutToTrigger(RuleSavingThrow evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || _inExtraDamage || IsEchoContext(evt.Reason?.Context))
                return;

            var target = evt.Initiator;
            var caster = evt.Reason?.Caster ?? evt.Reason?.Context?.MaybeCaster;
            var cast = evt.Reason?.Context?.SourceAbilityContext;
            if (caster != null && caster.IsEnemy(target) && cast != null
                && FirstHighSpellCtxByCaster.TryGetValue(caster, out var first)
                && (ReferenceEquals(first.Cast, cast) || ReferenceEquals(first.Delivery, cast)))
                evt.AddModifier(-first.Penalty, first.Fact, ModifierDescriptor.UntypedStackable);
        }

        public void OnEventDidTrigger(RuleSavingThrow evt) { }

        private static void ApplyTuidhanaReward(UnitEntityData caster, MechanicDef n2)
        {
            int tempHp = n2.Int("temp_hp", 30);
            if (tempHp > 0)
                GrantTempHp(caster, tempHp, "TuidhanaTempHP", 10);
            var buffG = n2.GuidField("pierce_sr_buff");
            if (buffG == BlueprintGuid.Empty) buffG = n2.BuffGuid;
            if (buffG != BlueprintGuid.Empty)
                ApplyTimedBuff(caster, caster, buffG, n2.Int("rounds", 2));
        }

        private static bool IsEchoContext(MechanicsContext context)
        {
            return _inAutoSpell || context?.SourceAbilityContext?.IsDuplicateSpellApplied == true;
        }

        private static Buff FindSpellBuff(UnitEntityData caster, string kind)
        {
            foreach (var mechanic in GetActiveMechs(caster, kind))
            {
                var guid = mechanic.GuidField("pierce_sr_buff");
                if (guid == BlueprintGuid.Empty)
                    guid = mechanic.BuffGuid;
                var bp = GetBuffBp(guid);
                var buff = bp != null ? caster.Buffs.GetBuff(bp) : null;
                if (buff != null)
                    return buff;
            }
            return null;
        }

        public void OnEventAboutToTrigger(RuleCastSpell evt)
        {
            if (!Main.Enabled || evt?.Spell?.Blueprint?.Type != AbilityType.Spell
                || evt.IsDuplicateSpellApplied || _inAutoSpell || !evt.Initiator.IsPlayerFaction)
                return;

            if (evt.Spell.Spellbook != null && evt.Spell.SourceItem == null
                && evt.Spell.MetamagicData?.Has(Metamagic.Empower) != true
                && (evt.Context.Params.Metamagic & Metamagic.Empower) != 0)
            {
                var feedback = FindSpellBuff(evt.Initiator, "sr_feedback_empower");
                if (feedback != null)
                    ConsumedSpellBuffs.GetOrCreateValue(evt).Add(feedback);
            }
        }

        public void OnEventDidTrigger(RuleCastSpell evt)
        {
            if (evt == null)
                return;
            ConsumedSpellBuffs.TryGetValue(evt, out var spentBuffs);
            ConsumedSpellBuffs.Remove(evt);
            if (!Main.Enabled || !evt.Success || evt.Initiator?.IsPlayerFaction != true || evt.Spell?.Blueprint == null
                || evt.IsDuplicateSpellApplied || IsEchoContext(evt.Context))
                return;

            if (spentBuffs != null)
                foreach (var buff in spentBuffs)
                    if (!buff.IsDisposed && buff.IsActive)
                        buff.Remove();

            var caster = evt.Initiator;
            var bp = evt.Spell.Blueprint;
            var parentBp = evt.Spell.ConvertedFrom?.Blueprint ?? bp;

            // 1. Mana Recall active (M4 Archmage's Codex / U1 Tear of Asha)
            if (ManaRecallByAbilityGuid.TryGetValue(bp.AssetGuid, out var recallMech)
                || ManaRecallByAbilityGuid.TryGetValue(parentBp.AssetGuid, out recallMech))
            {
                int maxLvl = recallMech.Int("max_level", 9);
                RestoreHighestExpendedSpellSlot(caster, maxLvl);
                return;
            }

            // 2. Custom active effects (D5 Thunder Dragon Breath / N1 Nether Dragon Breath / N2 Ash Aura)
            if (CustomActiveByAbilityGuid.TryGetValue(bp.AssetGuid, out var customMech)
                || CustomActiveByAbilityGuid.TryGetValue(parentBp.AssetGuid, out customMech))
            {
                ExecuteCustomActiveEffect(caster, evt, customMech);
                return;
            }

            // 3. Magister 6pc: arcane_echo_bounce (1/round, single-target damage/control spell bounces to another enemy within 30ft)
            if (bp.Type == AbilityType.Spell && evt.Spell.SourceItem == null && IsSingleTargetOffensiveSpell(bp)
                && (evt.Context.Params.Metamagic & Metamagic.Bolstered) == 0)
            {
                var targetUnit = evt.SpellTarget?.Unit;
                if (targetUnit != null && targetUnit != caster && caster.IsEnemy(targetUnit) && !caster.IsAlly(targetUnit))
                {
                    var echo = GetBestActiveMech(caster, "arcane_echo_bounce");
                    if (echo != null)
                    {
                        float radiusM = echo.Int("radius", 30).Feet().Meters;
                        var secondary = GameHelper.GetTargetsAround(targetUnit.Position, radiusM, false, false)
                            .Where(u => u != null && u != targetUnit && u != caster
                                     && !u.Descriptor.State.IsDead && caster.IsEnemy(u) && !caster.IsAlly(u))
                            .Where(u => u.DistanceTo(targetUnit.Position) <= radiusM)
                            .OrderBy(u => u.DistanceTo(targetUnit.Position));
                        TriggerSafeAutoSpell(evt, secondary);
                    }
                }
            }

            // 4. Aroden-style AoE burst on high divine/holy spell cast (G7 Sun Cross: 6th+ divine/holy spell)
            if (bp.Type == AbilityType.Spell)
            {
                var bursts = GetActiveMechs(caster, "aoe_burst_trigger");
                for (int i = 0; i < bursts.Count; i++)
                {
                    var b = bursts[i];
                    int minSpellLvl = b.Int("spell_min_level", b.Int("min_spell_level", 0));
                    if (minSpellLvl <= 0 || evt.Spell.SpellLevel < minSpellLvl)
                        continue;
                    if (!IsDivineOrHolySpell(bp, evt.Spell, b))
                        continue;
                    var center = evt.SpellTarget?.Point ?? caster.Position;
                    TryExecuteAoeBurst(caster, evt.SpellTarget?.Unit, center, b);
                }
            }
        }

        private static bool IsSingleTargetOffensiveSpell(BlueprintAbility bp)
        {
            if (bp == null || bp.Type != AbilityType.Spell)
                return false;
            if (bp.IsAoEDamage || bp.CanTargetPoint || !bp.CanTargetEnemies
                || bp.Range == AbilityRange.Personal || bp.NotOffensive || bp.HasVariants)
                return false;
            if (bp.ComponentsArray.Any(c => c is AbilitySelectTarget || c is IAbilityAoERadiusProvider || c is AbilityDeliverChain))
                return false;
            return bp.EffectOnEnemy == AbilityEffectOnUnit.Harmful;
        }

        private static bool IsDivineOrHolySpell(BlueprintAbility bp, AbilityData ad, MechanicDef m)
        {
            if (bp == null)
                return false;
            if (m.Bool("holy_or_divine_only", true))
            {
                if ((bp.SpellDescriptor & (SpellDescriptor.Good | SpellDescriptor.Cure | SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal | SpellDescriptor.Divine)) != 0)
                    return true;
                var sbBp = ad?.SpellbookBlueprint;
                if (sbBp != null && !sbBp.IsArcane)
                    return true;
                return false;
            }
            return true;
        }

        private static bool RestoreHighestExpendedSpellSlot(UnitEntityData unit, int maxLevel)
        {
            if (unit?.Descriptor?.Spellbooks == null)
                return false;

            for (int lvl = Math.Min(10, maxLevel); lvl >= 1; lvl--)
            {
                foreach (var sb in unit.Descriptor.Spellbooks)
                {
                    var bp = sb?.Blueprint;
                    if (bp == null || lvl > sb.MaxSpellLevel)
                        continue;
                    if (bp.Spontaneous)
                    {
                        if (sb.GetSpontaneousSlots(lvl) >= sb.GetSpellsPerDay(lvl))
                            continue;
                        sb.RestoreSpontaneousSlots(lvl, 1);
                        return true;
                    }

                    if (!bp.MemorizeSpells)
                        continue;
                    var slot = sb.GetMemorizedSpellSlots(lvl)
                        .FirstOrDefault(x => x?.SpellShell != null && x.IsMainSlot && !x.Available);
                    if (slot == null)
                        continue;
                    slot.Available = true;
                    if (slot.LinkedSlots != null && slot.IsOpposition)
                        foreach (var linked in slot.LinkedSlots)
                            if (linked != null)
                                linked.Available = true;
                    return true;
                }
            }
            return false;
        }

        private static void TriggerSafeAutoSpell(RuleCastSpell original, IEnumerable<UnitEntityData> candidates)
        {
            var caster = original.Initiator;
            _inAutoSpell = true;
            try
            {
                var parameters = original.Context.Params;
                var spell = new AbilityData(original.Spell.Blueprint, caster.Descriptor)
                {
                    OverrideCasterLevel = parameters.CasterLevel,
                    OverrideDC = parameters.DC,
                    OverrideSpellLevel = parameters.SpellLevel,
                    IsChildSpell = true,
                };
                foreach (var target in candidates)
                {
                    if (!spell.CanTarget(target))
                        continue;
                    if (ConsumePerRoundFlag(caster, "arcane_echo"))
                    {
                        var cast = new RuleCastSpell(spell, target) { IsDuplicateSpellApplied = true };
                        cast.Context.Params.CasterLevel = parameters.CasterLevel;
                        cast.Context.Params.DC = parameters.DC;
                        cast.Context.Params.SpellLevel = parameters.SpellLevel;
                        cast.Context.Params.Metamagic = parameters.Metamagic;
                        Rulebook.Trigger(cast);
                    }
                    break;
                }
            }
            catch (Exception e)
            {
                _entry?.Logger?.Warning("arcane echo auto spell error: " + e.Message);
            }
            finally
            {
                _inAutoSpell = false;
            }
        }

        private static void ExecuteCustomActiveEffect(UnitEntityData caster, RuleCastSpell evt, MechanicDef m)
        {
            string effect = m.Str("effect", "");
            if (m.Bool("handled_in_bp", false))
                return;

            if (string.Equals(effect, "thunder_dragon_breath", StringComparison.OrdinalIgnoreCase))
            {
                var selfBuffG = m.GuidField("self_buff");
                if (selfBuffG != BlueprintGuid.Empty)
                    ApplyTimedBuff(caster, caster, selfBuffG, m.Int("rounds", 3));

                if (!_inExtraDamage && m.Int("dice", 0) > 0)
                {
                    int dc = GetDynamicSaveDc(caster, m);
                    int dice = m.Int("dice", 25);
                    float rangeM = m.Int("radius", 30).Feet().Meters;
                    Vector3 forward = caster.OrientationDirection;
                    var center = evt.SpellTarget?.Point ?? caster.Position;
                    _inExtraDamage = true;
                    try
                    {
                        foreach (var u in GameHelper.GetTargetsAround(caster.Position, rangeM, false, false).ToArray())
                        {
                            if (u == null || u.Descriptor.State.IsDead || !caster.IsEnemy(u) || caster.IsAlly(u))
                                continue;
                            if (u.DistanceTo(caster.Position) > 6.Feet().Meters && Vector3.Dot((u.Position - caster.Position).normalized, forward) < 0.25f && Vector3.Distance(u.Position, center) > 15.Feet().Meters)
                                continue;
                            var save = Rulebook.Trigger(new RuleSavingThrow(u, SavingThrowType.Reflex, dc));
                            var ed = new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, DamageEnergyType.Electricity)
                            {
                                IgnoreReduction = true,
                                IgnoreImmunities = true,
                            };
                            Rulebook.Trigger(new RuleDealDamage(caster, u, ed) { HalfBecauseSavingThrow = save.Success });
                        }
                    }
                    finally { _inExtraDamage = false; }
                }
            }
            else if (string.Equals(effect, "nether_dragon_breath", StringComparison.OrdinalIgnoreCase))
            {
                if (_inExtraDamage)
                    return;
                int dc = GetDynamicSaveDc(caster, m);
                int dice = m.Int("dice", 20);
                int negLevels = m.Int("neg_levels", 2);
                float rangeM = m.Int("radius", 40).Feet().Meters;
                Vector3 forward = caster.OrientationDirection;
                _inExtraDamage = true;
                try
                {
                    foreach (var u in GameHelper.GetTargetsAround(caster.Position, rangeM, false, false).ToArray())
                    {
                        if (u == null || u.Descriptor.State.IsDead || !caster.IsEnemy(u) || caster.IsAlly(u))
                            continue;
                        if (u.DistanceTo(caster.Position) > 6.Feet().Meters && Vector3.Dot((u.Position - caster.Position).normalized, forward) < 0.35f)
                            continue;
                        var save = Rulebook.Trigger(new RuleSavingThrow(u, SavingThrowType.Reflex, dc));
                        if (dice > 0)
                        {
                            var ed = new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, DamageEnergyType.NegativeEnergy)
                            {
                                IgnoreReduction = true,
                                IgnoreImmunities = false,
                            };
                            Rulebook.Trigger(new RuleDealDamage(caster, u, ed) { HalfBecauseSavingThrow = save.Success });
                        }
                        if (!save.Success && negLevels > 0)
                            Rulebook.Trigger(new RuleDrainEnergy(caster, u, EnergyDrainType.Temporary, TimeSpan.FromMinutes(10), DiceFormula.Zero, negLevels));
                    }
                }
                finally { _inExtraDamage = false; }
            }
            else if (string.Equals(effect, "asha_blessing", StringComparison.OrdinalIgnoreCase))
            {
                float radiusM = m.Int("radius", 30).Feet().Meters;
                int heal = m.Int("heal", 150);
                int tempHp = m.Int("temp_hp", 120);
                int maxSpellLevel = m.Int("max_spell_level", 8);
                var fact = GetUnitFact(caster, m.FeatureGuid);

                foreach (var ally in GameHelper.GetTargetsAround(caster.Position, radiusM, false, false).ToArray())
                {
                    if (ally == null || ally.Descriptor == null || ally.Descriptor.State.IsDead || !caster.IsAlly(ally) || !ally.IsPlayerFaction)
                        continue;

                    CleanseAllNegativeEffects(ally, caster);
                    if (heal > 0)
                        GameHelper.HealDamage(caster, ally, heal, fact);
                    if (tempHp > 0)
                        GrantTempHp(ally, tempHp, "AshaBlessingTempHp", 10);
                }

                if (maxSpellLevel > 0)
                    RestoreHighestExpendedSpellSlot(caster, maxSpellLevel);
            }
        }

        private static readonly UnitCondition[] AshaCleanseConditions =
        {
            UnitCondition.Shaken,
            UnitCondition.Frightened,
            UnitCondition.Cowering,
            UnitCondition.Staggered,
            UnitCondition.Dazed,
            UnitCondition.Stunned,
            UnitCondition.Paralyzed,
            UnitCondition.Blindness,
            UnitCondition.Sickened,
            UnitCondition.Nauseated,
            UnitCondition.Confusion,
            UnitCondition.Slowed,
            UnitCondition.Entangled,
            UnitCondition.Fatigued,
            UnitCondition.Exhausted,
            UnitCondition.Petrified,
            UnitCondition.Sleeping,
            UnitCondition.CantAct,
            UnitCondition.CantMove,
            UnitCondition.Dazzled,
        };

        private const SpellDescriptor AshaNegativeDescriptors =
            SpellDescriptor.MindAffecting | SpellDescriptor.Fear | SpellDescriptor.Compulsion |
            SpellDescriptor.Poison | SpellDescriptor.Disease | SpellDescriptor.Charm |
            SpellDescriptor.Daze | SpellDescriptor.Sickened | SpellDescriptor.Shaken |
            SpellDescriptor.Fatigue | SpellDescriptor.Staggered | SpellDescriptor.Nauseated |
            SpellDescriptor.Frightened | SpellDescriptor.Exhausted | SpellDescriptor.Stun |
            SpellDescriptor.Paralysis | SpellDescriptor.Confusion | SpellDescriptor.Blindness |
            SpellDescriptor.Curse | SpellDescriptor.Sleep | SpellDescriptor.Petrified |
            SpellDescriptor.NegativeEmotion | SpellDescriptor.MovementImpairing |
            SpellDescriptor.StatDebuff | SpellDescriptor.Bleed | SpellDescriptor.VilderavnBleed |
            SpellDescriptor.NegativeLevel;

        private static void CleanseAllNegativeEffects(UnitEntityData unit, UnitEntityData cleanser)
        {
            if (unit?.Descriptor?.State == null)
                return;

            for (int i = 0; i < AshaCleanseConditions.Length; i++)
                unit.Descriptor.State.RemoveConditionAll(AshaCleanseConditions[i]);

            if (unit.Buffs == null)
                return;

            var toRemove = new List<Buff>();
            foreach (var b in unit.Buffs.Enumerable)
            {
                if (b?.Blueprint == null || b.IsPermanent || b.HiddenInInspector)
                    continue;
                var srcCaster = b.Context?.MaybeCaster;
                bool fromEnemy = srcCaster != null && cleanser != null && cleanser.IsEnemy(srcCaster);
                var desc = b.Context?.SpellDescriptor ?? SpellDescriptor.None;
                bool hasNegativeDesc = (desc & AshaNegativeDescriptors) != 0;
                bool notHelpful = b.Context?.SourceAbility != null
                    && b.Context.SourceAbility.EffectOnAlly != AbilityEffectOnUnit.Helpful
                    && !b.Context.SourceAbility.NotOffensive;

                if (fromEnemy || (hasNegativeDesc && (notHelpful || srcCaster == null || !unit.IsAlly(srcCaster))))
                    toRemove.Add(b);
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                try { toRemove[i].Remove(); } catch { }
            }
        }

        // ------------------------- Weapon & Attack Rules -------------------------

        public void OnEventAboutToTrigger(RuleCalculateAttacksCount evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || !evt.Initiator.IsPlayerFaction)
                return;

            var attacker = evt.Initiator;
            // S6 Ring of Celerity: round 1 extra full-BAB attack
            if (IsFirstRound(attacker) && HasActiveKind(attacker, "combat_round1_invis_extra_atk"))
            {
                var m = GetBestActiveMech(attacker, "combat_round1_invis_extra_atk");
                if (m != null && m.Int("extra_atk", 1) > 0)
                    evt.Result.PrimaryHand.AdditionalAttacks += m.Int("extra_atk", 1);
            }
        }

        public void OnEventDidTrigger(RuleCalculateAttacksCount evt) { }

        public void OnEventAboutToTrigger(RuleCalculateAttackBonus evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || !evt.Initiator.IsPlayerFaction)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.Weapon;

            // W1 Amulet of the Jaguar: +4 attack on charge
            if (IsCurrentAttackCharge())
            {
                var jag = GetBestActiveMech(atk, "charge_bonus_extra_attack");
                if (jag != null && jag.Int("charge_atk", 4) > 0)
                    evt.AddModifier(jag.Int("charge_atk", 4), GetUnitFact(atk, jag.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }

            // W5 Gauntlets of the Cyclops: non-Fighter fallback +2 insight attack
            var nfw = GetBestActiveMech(atk, "non_fighter_weapon_fallback");
            if (nfw != null && !HasWeaponTraining(atk))
            {
                int bonusAtk = nfw.Int("atk_bonus", nfw.Int("atk", 2));
                if (bonusAtk != 0)
                    evt.AddModifier(bonusAtk, GetUnitFact(atk, nfw.FeatureGuid), ModifierDescriptor.Insight);
            }

            // S4 Assassin Mask: +4 attack vs flat-footed target
            if (IsUnitFlatFooted(atk, dst))
            {
                var ff = GetBestActiveMech(atk, "flatfooted_atk_crit_bonus");
                if (ff != null && ff.Int("atk_bonus", 4) > 0)
                    evt.AddModifier(ff.Int("atk_bonus", 4), GetUnitFact(atk, ff.FeatureGuid), ModifierDescriptor.UntypedStackable);
            }

            // Weapon category / finesse_or_ranged bonus (S2 Assassin's Gloves)
            if (wpn != null)
            {
                var wcList = GetActiveMechs(atk, "weapon_category_bonus");
                for (int i = 0; i < wcList.Count; i++)
                {
                    var wc = wcList[i];
                    if (MatchesWeaponCategory(wpn, wc) && wc.Int("atk_bonus", 0) != 0)
                    {
                        var desc = ParseModifierDescriptor(wc.Str("descriptor"), ModifierDescriptor.UntypedStackable);
                        evt.AddModifier(wc.Int("atk_bonus", 0), GetUnitFact(atk, wc.FeatureGuid), desc);
                    }
                }
            }
        }

        public void OnEventDidTrigger(RuleCalculateAttackBonus evt) { }

        public void OnEventAboutToTrigger(RuleCalculateWeaponStats evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || !evt.Initiator.IsPlayerFaction)
                return;

            var atk = evt.Initiator;
            var wpn = evt.Weapon;

            // W5 Gauntlets of the Cyclops: non-Fighter fallback +4 damage
            var nfw = GetBestActiveMech(atk, "non_fighter_weapon_fallback");
            if (nfw != null && !HasWeaponTraining(atk))
            {
                int bonusDmg = nfw.Int("dmg_bonus", nfw.Int("dmg", 4));
                if (bonusDmg != 0)
                    evt.AddDamageModifier(bonusDmg, GetUnitFact(atk, nfw.FeatureGuid), ModifierDescriptor.Insight);
            }

            // S4 Assassin Mask: +1 critical threat range vs flat-footed target
            var dst = evt.AttackWithWeapon?.Target;
            if (dst != null && IsUnitFlatFooted(atk, dst))
            {
                var ff = GetBestActiveMech(atk, "flatfooted_atk_crit_bonus");
                if (ff != null && ff.Int("crit_range", 1) > 0)
                    evt.CriticalEdgeBonus += ff.Int("crit_range", 1);
            }

            if (wpn != null)
            {
                var wcList = GetActiveMechs(atk, "weapon_category_bonus");
                for (int i = 0; i < wcList.Count; i++)
                {
                    var wc = wcList[i];
                    if (MatchesWeaponCategory(wpn, wc) && wc.Int("dmg_bonus", 0) != 0)
                    {
                        var desc = ParseModifierDescriptor(wc.Str("descriptor"), ModifierDescriptor.UntypedStackable);
                        evt.AddDamageModifier(wc.Int("dmg_bonus", 0), GetUnitFact(atk, wc.FeatureGuid), desc);
                    }
                }
            }
        }

        public void OnEventDidTrigger(RuleCalculateWeaponStats evt) { }

        public void OnEventAboutToTrigger(RuleAttackWithWeapon evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Weapon == null || !evt.Initiator.IsPlayerFaction)
                return;

            var atk = evt.Initiator;
            // Warlord 4pc: next attack after confirmed crit resolves against Touch AC +35% physical damage
            CheckRoundRollover(atk);
            if (evt.Weapon.Blueprint.IsMelee && WarlordNextTouchSurge.Remove(atk)
                && HasActiveKind(atk, "crit_heal_next_touch_surge"))
            {
                evt.ReplaceAttackType = true;
                evt.AttackTypeReplacement = AttackType.Touch;
                ActiveWarlordTouchAttacks.GetOrCreateValue(evt);
            }
        }

        public void OnEventDidTrigger(RuleAttackWithWeapon evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || evt.Weapon == null)
                return;


            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.Weapon;
            var roll = evt.AttackRoll;

            if (!_inExtraAttack && roll != null && !roll.IsFake && wpn.Blueprint.IsRanged
                && atk.IsPlayerFaction && atk.IsEnemy(dst) && !dst.State.IsDead)
            {
                var arrow = GetBestActiveMech(atk, "first_shot_extra_arrow");
                if (arrow != null && MatchesWeaponFilter(wpn, arrow)
                    && !RadiantArrows.TryGetValue(evt, out _)
                    && ConsumePerRoundFlag(atk, "radiant_arrow_" + arrow.Slug))
                    TriggerFreeExtraAttack(atk, dst, wpn, arrow);
            }

            // W1 Amulet of the Jaguar: on charge hit, 1/round free full-BAB bonus attack
            if (atk.IsPlayerFaction && roll != null && roll.IsHit && evt.IsCharge && !_inExtraAttack)
            {
                var jag = GetBestActiveMech(atk, "charge_bonus_extra_attack");
                if (jag != null && ConsumePerRoundFlag(atk, "jaguar_charge_extra_" + jag.Slug))
                    TriggerFreeExtraAttack(atk, dst, wpn);
            }

        }

        [HarmonyPatch(typeof(RuleAttackWithWeaponResolve), nameof(RuleAttackWithWeaponResolve.OnTrigger), new[] { typeof(RulebookEventContext) })]
        private static class RiposteResolvePatch
        {
            private static void Postfix(RuleAttackWithWeaponResolve __instance)
            {
                var attack = __instance.AttackRoll?.RuleAttackWithWeapon;
                if (attack == null || !PendingRipostes.TryGetValue(attack, out var riposte))
                    return;
                PendingRipostes.Remove(attack);
                var wearer = riposte.wearer;
                var attacker = __instance.Initiator;
                if (!Main.Enabled || !__instance.AttackRoll.IsHit || _inExtraAttack
                    || !wearer.State.IsConscious || attacker?.State.IsDead != false || !wearer.IsEnemy(attacker))
                    return;
                var weapon = wearer.Body?.PrimaryHand?.MaybeWeapon;
                if (weapon?.Blueprint?.IsMelee != true || !attacker.IsUnitInRange(wearer.Position, wearer.Descriptor.GetWeaponRange(weapon.Blueprint).Meters + wearer.Corpulence))
                    return;
                if (!riposte.mech.Bool("per_round", false) || ConsumePerRoundFlag(wearer, "riposte"))
                    TriggerFreeExtraAttack(wearer, attacker, weapon);
            }
        }

        public void OnEventAboutToTrigger(RuleCalculateAC evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;

            // Shadow Hunter 4pc: round 1 all attacks resolve against flat-footed AC
            if (atk.IsPlayerFaction && IsFirstRound(atk) && HasActiveKind(atk, "combat_round1_flatfooted"))
                evt.ForceFlatFooted = true;
        }

        public void OnEventDidTrigger(RuleCalculateAC evt) { }

        public void OnEventAboutToTrigger(RuleAttackRoll evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            var atk = evt.Initiator;
            if (HasAshAuraProtectionBypass(atk, evt.Target))
                evt.IgnoreConcealment = true;
            if (!atk.IsPlayerFaction || evt.Weapon == null || evt.IgnoreConcealment)
                return;

            foreach (var mechanic in GetActiveMechs(atk, "ignore_concealment"))
            {
                if (mechanic.Bool("partial_only", false))
                {
                    if (UnitPartConcealment.Calculate(atk, evt.Target, attack: true) != Concealment.Partial)
                        continue;
                }
                else if (!MatchesWeaponFilter(evt.Weapon, mechanic))
                    continue;

                evt.IgnoreConcealment = true;
                break;
            }
        }

        public void OnEventDidTrigger(RuleAttackRoll evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;

            // Incoming hit on player wearer -> G2 Lion's Shield / G5 Celestial Shield / W6 Pauldrons of the Avenger
            if (dst.IsPlayerFaction && evt.IsHit && atk.IsEnemy(dst))
            {
                var retList = GetActiveMechs(dst, "on_being_hit_retaliate");
                for (int i = 0; i < retList.Count; i++)
                {
                    var r = retList[i];
                    if (r.Bool("melee_only", false) && !evt.AttackType.IsMelee())
                        continue;

                    var atkBuffG = r.GuidField("attacker_buff");
                    if (atkBuffG == BlueprintGuid.Empty) atkBuffG = r.BuffGuid;
                    if (atkBuffG != BlueprintGuid.Empty && !atk.Descriptor.State.IsDead)
                        ApplyTimedBuff(atk, dst, atkBuffG, r.Int("rounds", 2));

                    int rad = r.Int("radius", 0);
                    int dice = r.Int("dice", 0);
                    if (rad > 0 && dice > 0 && !_inExtraDamage)
                    {
                        bool evilOnly = r.Bool("evil_only", false);
                        var dmgType = ParseEnergyType(r.Str("damage_type", "Holy"), DamageEnergyType.Holy);
                        _inExtraDamage = true;
                        try
                        {
                            foreach (var u in GameHelper.GetTargetsAround(dst.Position, rad.Feet().Meters, false, false).ToArray())
                            {
                                if (u == null || u.Descriptor.State.IsDead || !dst.IsEnemy(u) || dst.IsAlly(u))
                                    continue;
                                if (evilOnly && !IsEvilUnit(u))
                                    continue;
                                var ed = new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, dmgType)
                                {
                                    IgnoreReduction = r.Bool("ignore_res", false),
                                    IgnoreImmunities = r.Bool("ignore_imm", false),
                                };
                                Rulebook.Trigger(new RuleDealDamage(dst, u, ed));
                            }
                        }
                        finally { _inExtraDamage = false; }
                    }
                }

                // W6 Pauldrons of the Avenger: melee hit free riposte
                if (evt.AttackType.IsMelee() && !_inExtraAttack
                    && evt.RuleAttackWithWeapon is RuleAttackWithWeapon responseTo)
                {
                    var rip = GetBestActiveMech(dst, "melee_hit_free_riposte");
                    if (rip != null)
                        PendingRipostes[responseTo] = (dst, rip);
                }
            }

            if (!atk.IsPlayerFaction || !evt.IsHit || !atk.IsEnemy(dst) || atk.IsAlly(dst))
                return;

            // Warlord 4pc: crit heals 40 HP and primes next attack this round for Touch AC + 35% physical damage
            if (evt.IsCriticalConfirmed)
            {
                var wl = GetBestActiveMech(atk, "crit_heal_next_touch_surge");
                if (wl != null)
                {
                    int heal = wl.Int("heal", 40);
                    if (heal > 0)
                        GameHelper.HealDamage(atk, atk, heal, GetUnitFact(atk, wl.FeatureGuid));
                    CheckRoundRollover(atk);
                    WarlordNextTouchSurge.Add(atk);
                }

                // Aroden-style AoE bursts on confirmed crit (G7, W2, S1, D5, E1)
                var bursts = GetActiveMechs(atk, "aoe_burst_trigger");
                for (int i = 0; i < bursts.Count; i++)
                {
                    var b = bursts[i];
                    if (b.Bool("on_crit", false) || string.Equals(b.Str("trigger"), "crit", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(b.Str("trigger"), "crit_or_kill", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(b.Str("trigger"), "crit_or_divine_spell", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(b.Str("trigger"), "crit_or_poison_max", StringComparison.OrdinalIgnoreCase))
                    {
                        TryExecuteAoeBurst(atk, dst, dst.Position, b);
                    }
                }
            }
        }

        private static readonly ConditionalWeakTable<RuleAttackWithWeapon, MechanicDef> RadiantArrows =
            new ConditionalWeakTable<RuleAttackWithWeapon, MechanicDef>();

        private static void TriggerFreeExtraAttack(UnitEntityData attacker, UnitEntityData target,
            ItemEntityWeapon weapon, MechanicDef radiantArrow = null)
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
                if (radiantArrow != null)
                    RadiantArrows.Add(extra, radiantArrow);
                Rulebook.Trigger(extra);
            }
            catch (Exception e)
            {
                _entry?.Logger?.Warning("extra attack error: " + e.Message);
            }
            finally
            {
                _inExtraAttack = false;
            }
        }

        // ------------------------- Damage Pipeline -------------------------

        public void OnEventAboutToTrigger(RulePrepareDamage evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null || _inExtraDamage)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            if (!atk.IsPlayerFaction || !atk.IsEnemy(dst) || atk.IsAlly(dst))
                return;

            var roll = evt.ParentRule?.AttackRoll;
            var wpn = roll?.WeaponStats?.Weapon ?? roll?.RuleAttackWithWeapon?.Weapon;
            var srcAbil = evt.ParentRule?.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
            bool isSpell = srcAbil != null && srcAbil.Type == AbilityType.Spell;
            bool isWeaponHit = wpn != null && roll?.IsHit == true;

            // 1. Spell per-die damage bonuses (Magister 4pc +2 Force/die; D4 Elemental Ring +2 Fire/Cold/Elec/Acid per die)
            if (isSpell)
            {
                var originalDamage = evt.DamageBundle.ToArray();
                var dieMechs = GetActiveMechs(atk, "all_spell_die_bonus");
                for (int i = 0; i < dieMechs.Count; i++)
                {
                    var dm = dieMechs[i];
                    int perDie = dm.Int("per_die", dm.Int("bonus", 2));
                    if (perDie <= 0)
                        continue;

                    var elemFilter = dm.StrSetField("elements");
                    if (elemFilter != null && elemFilter.Count > 0)
                    {
                        var source = GetUnitFact(atk, dm.FeatureGuid);
                        if (source == null)
                            continue;
                        foreach (var bd in originalDamage)
                        {
                            if (bd is EnergyDamage ed && elemFilter.Contains(ed.EnergyType.ToString()))
                            {
                                int diceCount = bd.Dice.ModifiedValue.Rolls;
                                if (diceCount > 0)
                                    ed.AddModifier(diceCount * perDie, source);
                            }
                        }
                    }
                    else
                    {
                        int totalDice = 0;
                        foreach (var bd in originalDamage)
                            totalDice += bd.Dice.ModifiedValue.Rolls;
                        if (totalDice > 0)
                        {
                            var dt = dm.Str("damage_type", "Force");
                            if (string.Equals(dt, "Force", StringComparison.OrdinalIgnoreCase))
                                evt.Add(new ForceDamage(new ModifiableDiceFormula(DiceFormula.Zero), totalDice * perDie));
                            else
                                evt.Add(new EnergyDamage(DiceFormula.Zero, totalDice * perDie, ParseEnergyType(dt, DamageEnergyType.Holy)));
                        }
                    }
                }
            }

            // 2. Generic on_hit_extra_damage (W2, S5, D4, D5, E1, etc.)
            var extraList = GetActiveMechs(atk, "on_hit_extra_damage");
            for (int i = 0; i < extraList.Count; i++)
            {
                var ex = extraList[i];
                string scope = ex.Str("scope", "weapon");
                bool match = false;
                if (string.Equals(scope, "weapon", StringComparison.OrdinalIgnoreCase))
                    match = isWeaponHit && MatchesWeaponFilter(wpn, ex);
                else if (string.Equals(scope, "spell", StringComparison.OrdinalIgnoreCase))
                    match = isSpell;
                else if (string.Equals(scope, "weapon_or_spell", StringComparison.OrdinalIgnoreCase))
                    match = isWeaponHit || isSpell;

                if (!match)
                    continue;
                if (ex.Bool("per_round", false) && !ConsumePerRoundFlag(atk, "extra_dmg_" + ex.Slug))
                    continue;

                int dice = ex.Int("dice", 0);
                if (dice <= 0)
                    continue;
                var diceType = ReadDiceType(ex);
                AddConfiguredDamage(evt, dice, diceType, ex.Str("damage_type", "Force"),
                    ex.Bool("ignore_res", true), ex.Bool("ignore_imm", false));
            }

            if (!isWeaponHit)
                return;

            if (roll.RuleAttackWithWeapon != null && RadiantArrows.TryGetValue(roll.RuleAttackWithWeapon, out var arrow))
                AddConfiguredDamage(evt, arrow.Int("dice", 3), ReadDiceType(arrow),
                    arrow.Str("damage_type", "Force"), true, true);

            // 2b. G7 Sun Cross aura: ally weapon hits vs Evil/Undead deal +2d6 Holy damage
            if (HolyAuraByBuffGuid.Count > 0 && atk.IsEnemy(dst) && (IsEvilUnit(dst) || IsUndeadUnit(dst)))
            {
                int holyDice = 0;
                foreach (var kv in HolyAuraByBuffGuid)
                {
                    var bp = GetBuffBp(kv.Key);
                    if (bp != null && atk.Buffs.GetBuff(bp) != null)
                        holyDice = Math.Max(holyDice, kv.Value.Int("dice", 2));
                }
                if (holyDice == 0)
                {
                    var directHolyAura = GetBestActiveMech(atk, "aura_holy_vs_evil_undead");
                    if (directHolyAura != null)
                        holyDice = directHolyAura.Int("dice", 2);
                }
                if (holyDice > 0)
                    evt.Add(new EnergyDamage(new DiceFormula(holyDice, DiceType.D6), 0, DamageEnergyType.Holy));
            }

            // 3. W1 Amulet of the Jaguar: charge +3d6 Slashing damage
            if (roll.RuleAttackWithWeapon?.IsCharge == true)
            {
                var jag = GetBestActiveMech(atk, "charge_bonus_extra_attack");
                int dice = jag?.Int("charge_dice", 3) ?? 0;
                if (dice > 0 && Enum.TryParse(jag.Str("damage_type", "Slashing"), true, out PhysicalDamageForm form))
                    evt.Add(new PhysicalDamage(new ModifiableDiceFormula(new DiceFormula(dice, DiceType.D6)), 0, form));
            }

            // 4. S1 Vial of Poison: 3d6 poison-immunity-piercing corrosive damage per weapon hit
            var pois = GetBestActiveMech(atk, "corrosive_poison_stack");
            if (pois != null && pois.Int("hit_dice", 3) > 0)
                evt.Add(new DirectDamage(new DiceFormula(pois.Int("hit_dice", 3), DiceType.D6), 0));

            // 5. Warlord 4pc: Touch-surge attack +35% physical damage
            if (roll.RuleAttackWithWeapon != null && ActiveWarlordTouchAttacks.TryGetValue(roll.RuleAttackWithWeapon, out _))
            {
                var wl = GetBestActiveMech(atk, "crit_heal_next_touch_surge");
                int pct = wl != null ? wl.Int("dmg_pct", 35) : 35;
                foreach (var d in evt.DamageBundle)
                    if (d is PhysicalDamage) d.BonusPercent += pct;
            }

            // 6. Shadow Hunter 4pc: execute_damage_bonus (+30% weapon damage vs enemies below 50% HP)
            if (dst.MaxHP > 0)
            {
                var exBonus = GetBestActiveMech(atk, "execute_damage_bonus");
                if (exBonus != null && (long)dst.HPLeft * 100 < (long)dst.MaxHP * exBonus.Int("hp_threshold_pct", 50))
                {
                    int pct = exBonus.Int("dmg_pct", 30);
                    foreach (var d in evt.DamageBundle)
                        d.BonusPercent += pct;
                }
            }
        }

        public void OnEventDidTrigger(RulePrepareDamage evt) { }

        public void OnEventAboutToTrigger(RuleCalculateDamage evt)
        {
            if (!Main.Enabled || evt?.Initiator == null || evt.Target == null)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            var srcAbil = evt.ParentRule?.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;

            ApplyAshRoundDamageFlags(evt);

            if (!_inExtraDamage && atk.IsPlayerFaction && srcAbil != null && srcAbil.Type == AbilityType.Spell)
            {
                // M3 Archmage Gauntlets: active spell_damage_pct_buff (+35% spell damage)
                var pctMechs = GetActiveMechs(atk, "spell_damage_pct_buff");
                for (int i = 0; i < pctMechs.Count; i++)
                {
                    var pm = pctMechs[i];
                    var bp = GetBuffBp(pm.BuffGuid);
                    if (bp != null && atk.Buffs.GetBuff(bp) != null)
                    {
                        int pct = pm.Int("dmg_pct", 35);
                        foreach (var d in evt.DamageBundle)
                            d.BonusPercent += pct;
                    }
                }

                // G7 Sun Cross: bonus damage for holy, good and positive-energy spells.
                if (IsHolyDamageSpell(srcAbil, evt))
                {
                    int bonus = GetActiveMechs(atk, "spell_heal_holy_pct").Sum(m => Math.Max(0, m.Int("holy_pct")));
                    if (bonus > 0)
                        foreach (var damage in evt.DamageBundle)
                            damage.BonusPercent += bonus;
                }
            }

            // Dragon Blessing 4pc: ignore enemy standard elemental resistances
            if (atk.IsPlayerFaction && atk.IsEnemy(dst) && !atk.IsAlly(dst) && HasActiveKind(atk, "ignore_elemental_resistance"))
            {
                foreach (var d in evt.DamageBundle)
                {
                    if (d is EnergyDamage ed && IsStandardElement(ed.EnergyType))
                        ed.IgnoreReduction = true;
                }
            }
        }

        public void OnEventDidTrigger(RuleCalculateDamage evt)
        {
            if (!Main.Enabled || evt?.Target == null || evt.ParentRule == null)
                return;

            var atk = evt.Initiator;
            // W5 Gauntlets of the Cyclops: ignore_physical_dr (bypass up to 10 physical DR)
            if (atk != null && atk.IsPlayerFaction && evt.ParentRule.AttackRoll != null && evt.ParentRule.AttackRoll.AttackType.IsMelee())
            {
                var igDr = GetBestActiveMech(atk, "ignore_physical_dr");
                if (igDr != null)
                {
                    int remaining = igDr.Int("amount", 10);
                    for (int i = 0; i < evt.CalculatedDamage.Count && remaining > 0; i++)
                    {
                        var dv = evt.CalculatedDamage[i];
                        if (dv.Source is PhysicalDamage physical && !physical.Immune && dv.ValueWithoutReduction > 0 && dv.Reduction > 0)
                        {
                            int physicalDr = Math.Max(0, Mathf.RoundToInt(
                                ((int)physical.ReductionBecauseResistance - (int)physical.ReductionPenalty) * dv.TacticalCombatDRModifier));
                            int restore = Math.Min(remaining, physicalDr);
                            remaining -= restore;
                            evt.CalculatedDamage[i] = new DamageValue(
                                dv.Source,
                                dv.ValueWithoutReduction + restore,
                                dv.RollAndBonusValue,
                                dv.RollResult,
                                dv.TacticalCombatDRModifier);
                        }
                    }
                }
            }

        }

        [HarmonyPatch(typeof(RuleDealDamage), nameof(RuleDealDamage.OnTrigger), new[] { typeof(RulebookEventContext) })]
        private static class DamageCommitPatch
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var code = instructions.ToList();
                var setter = AccessTools.PropertySetter(typeof(UnitEntityData), nameof(UnitEntityData.Damage));
                var matches = code.Where(op => op.Calls(setter)).ToArray();
                if (matches.Length != 1)
                {
                    _entry?.Logger?.Error("Damage commit hook could not resolve the native HP write.");
                    return code;
                }

                var write = matches[0];
                int index = code.IndexOf(write);
                var loadRule = new CodeInstruction(OpCodes.Ldarg_0);
                loadRule.labels.AddRange(write.labels);
                write.labels.Clear();
                code.Insert(index, loadRule);
                write.opcode = OpCodes.Call;
                write.operand = AccessTools.DeclaredMethod(typeof(DamageCommitPatch), nameof(CommitDamage));
                return code;
            }

            private static void CommitDamage(UnitEntityData target, int damage, RuleDealDamage rule)
            {
                if (!Main.Enabled || damage <= target.Damage)
                {
                    target.Damage = damage;
                    return;
                }

                var state = target.State;
                DamageOutcome outcome = null;
                if (!state.IsDead && (target.IsPlayerFaction || rule.Initiator.IsPlayerFaction))
                {
                    outcome = DamageOutcomes.GetOrCreateValue(rule);
                    outcome.HPBefore = target.HPLeft;
                    outcome.WasDoomed = WouldDieFromDamage(target, target.Damage);
                }

                if (outcome == null || !target.IsPlayerFaction || damage < target.MaxHP || state.ForceKill)
                {
                    target.Damage = damage;
                    return;
                }

                var now = Game.Instance?.TimeController?.GameTime ?? TimeSpan.Zero;
                if (LastStandActiveUntil.TryGetValue(target, out var until) && now < until)
                {
                    target.Damage = Math.Max(0, target.MaxHP - 1);
                    return;
                }

                var guard = GetBestActiveMech(target, "last_stand_guard");
                var guardKey = (target, "dragon_last_stand");
                if (guard != null && !PerCombatCounts.ContainsKey(guardKey))
                {
                    PerCombatCounts[guardKey] = 1;
                    LastStandActiveUntil[target] = now + new Rounds(Math.Max(1, guard.Int("rounds", 1))).Seconds;
                    outcome.Rescue = guard;
                    outcome.Saviour = target;
                }
                else if (WouldDieFromDamage(target, damage) && EnsurePartyAuras().HasAnyPartyBreathOfLife
                    && !PerCombatCounts.ContainsKey((null, "party_bol")))
                {
                    var party = Game.Instance?.Player?.PartyAndPets;
                    if (party != null)
                    {
                        foreach (var saviour in party)
                        {
                            if (saviour?.State == null || saviour.State.IsDead)
                                continue;
                            var bol = GetBestActiveMech(saviour, "party_death_breath_of_life");
                            int radius = bol?.Int("radius", 0) ?? 0;
                            if (bol == null || (radius > 0 && saviour.DistanceTo(target.Position) > radius.Feet().Meters))
                                continue;
                            PerCombatCounts[(null, "party_bol")] = 1;
                            outcome.Rescue = bol;
                            outcome.Saviour = saviour;
                            break;
                        }
                    }
                }

                if (outcome.Rescue == null && outcome.HPBefore > 0 && WouldDieFromDamage(target, damage))
                {
                    var wave = GetBestActiveMech(target, "low_hp_heal_wave");
                    if (wave != null && !PerCombatCounts.ContainsKey((target, "low_hp_heal")))
                    {
                        PerCombatCounts[(target, "low_hp_heal")] = 1;
                        outcome.Rescue = wave;
                        outcome.Saviour = target;
                    }
                }

                target.Damage = outcome.Rescue != null ? Math.Max(0, target.MaxHP - 1) : damage;
            }
        }

        private static bool WouldDieFromDamage(UnitEntityData unit, int damage)
        {
            var state = unit.State;
            if (state.IsRegenerating || state.Features.Infallible)
                return false;
            int deathThreshold = unit.MaxHP + (int)unit.Stats.Constitution * (state.Features.MythicHardToKill ? 2 : 1);
            bool allowsDying = state.Features.AllowDyingCondition
                && (!unit.IsPet || unit.Master?.State?.Features.AllowDyingCondition == true);
            return damage >= deathThreshold || (!allowsDying && damage + unit.Descriptor.DamageNonLethal >= unit.MaxHP);
        }

        public void OnEventAboutToTrigger(RuleDealDamage evt) { }

        public void OnEventDidTrigger(RuleDealDamage evt)
        {
            if (evt == null)
                return;
            DamageOutcomes.TryGetValue(evt, out var outcome);
            DamageOutcomes.Remove(evt);
            if (!Main.Enabled || evt.Target == null || evt.IsFake || evt.Result <= 0)
                return;

            var atk = evt.Initiator;
            var dst = evt.Target;
            var wpn = evt.AttackRoll?.WeaponStats?.Weapon ?? evt.AttackRoll?.RuleAttackWithWeapon?.Weapon;
            var srcAbil = evt.SourceAbility ?? evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;

            if (outcome?.Rescue != null && !dst.State.IsDead)
            {
                var m = outcome.Rescue;
                var saviour = outcome.Saviour;
                if (m.Kind == "low_hp_heal_wave")
                    ExecuteLowHealthWave(dst, m);
                else
                {
                    int heal = m.Int("heal", 0);
                    if (m.Kind == "last_stand_guard")
                    {
                        if (m.BuffGuid != BlueprintGuid.Empty)
                            ApplyTimedBuff(dst, dst, m.BuffGuid, m.Int("rounds", 1));
                        if (heal <= 0)
                            heal = 120;
                    }
                    if (m.Kind == "party_death_breath_of_life")
                    {
                        Rulebook.Trigger(new RuleHealDamage(saviour, dst,
                            new DiceFormula(m.Int("heal_dice", 9), DiceType.D8), m.Int("heal_flat", 45))
                        {
                            SourceFact = GetUnitFact(saviour, m.FeatureGuid),
                        });
                    }
                    else if (heal > 0)
                        GameHelper.HealDamage(saviour, dst, heal, GetUnitFact(saviour, m.FeatureGuid));
                }
            }

            // 2. D3 Cloak of Shalassa: element_absorb_temp_hp (30% of elemental damage taken -> temp HP)
            if (dst.IsPlayerFaction && !dst.Descriptor.State.IsDead && evt.ResultList != null)
            {
                var abs = GetBestActiveMech(dst, "element_absorb_temp_hp");
                if (abs != null)
                {
                    int elemental = 0;
                    float total = 0;
                    float difficulty = Math.Max(0, evt.DifficultyModifier);
                    foreach (var dv in evt.ResultList)
                    {
                        total += dv.Source is DirectDamage ? dv.FinalValue : dv.FinalValue * difficulty;
                        if (dv.Source is EnergyDamage ed && IsStandardElement(ed.EnergyType))
                            elemental += dv.FinalValue;
                    }
                    int pct = Math.Min(100, Math.Max(0, abs.Int("pct", 30)));
                    int gained = total > 0f ? (int)(evt.Result * (elemental * difficulty / total) * pct / 100) : 0;
                    if (gained > 0)
                        GrantTempHp(dst, gained, "ShalassaAbsorb", 10);
                }
            }

            if (outcome != null && dst.IsPlayerFaction && !dst.State.IsDead && dst.MaxHP > 0)
            {
                var wave = GetBestActiveMech(dst, "low_hp_heal_wave");
                var key = (dst, "low_hp_heal");
                long threshold = (long)dst.MaxHP * (wave?.Int("threshold_pct", 25) ?? 0);
                if (wave != null && (long)outcome.HPBefore * 100 > threshold && (long)dst.HPLeft * 100 <= threshold
                    && !PerCombatCounts.ContainsKey(key))
                {
                    PerCombatCounts[key] = 1;
                    ExecuteLowHealthWave(dst, wave);
                }
            }

            if (atk?.IsPlayerFaction != true || !atk.IsEnemy(dst) || atk.IsAlly(dst))
                return;

            bool isKill = outcome != null && !outcome.WasDoomed
                && (dst.State.IsDead || WouldDieFromDamage(dst, dst.Damage));
            if (isKill && !IsEchoContext(evt.Reason?.Context))
                RecordTuidhanaDamageKill(atk, dst);
            if (isKill && atk.IsInCombat)
                RechargeOnKill(atk);

            if (_inExtraDamage || IsEchoContext(evt.Reason?.Context))
                return;
            bool isWeaponHit = evt.AttackRoll?.IsHit == true && wpn != null;
            bool isSpellDmg = srcAbil?.Type == AbilityType.Spell;

            // 4. S1 Vial of Poison: corrosive_poison_stack (up to 5 stacks, triggers burst at 5 stacks)
            if (isWeaponHit && !isKill && !dst.State.IsDead && atk.IsEnemy(dst))
            {
                var pois = GetBestActiveMech(atk, "corrosive_poison_stack");
                if (pois != null && pois.BuffGuid != BlueprintGuid.Empty)
                {
                    int maxStacks = Math.Min(5, Math.Max(1, pois.Int("max_stacks", 5)));
                    var poisonBp = GetBuffBp(pois.BuffGuid);
                    if (poisonBp != null && poisonBp.Ranks < maxStacks && Registrar.RegisteredModGuids.Contains(poisonBp.AssetGuid))
                        poisonBp.Ranks = maxStacks;
                    int before = poisonBp != null ? dst.Buffs.GetBuff(poisonBp)?.Rank ?? 0 : 0;
                    var b = ApplyOrStackBuff(dst, atk, pois.BuffGuid, maxStacks, pois.Int("rounds", 3));
                    if (b != null && before < maxStacks && b.Rank >= maxStacks)
                    {
                        var bursts = GetActiveMechs(atk, "aoe_burst_trigger");
                        for (int i = 0; i < bursts.Count; i++)
                        {
                            if (bursts[i].Bool("on_poison_max", false)
                                || string.Equals(bursts[i].Str("trigger"), "crit_or_poison_max", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(bursts[i].Str("slug"), pois.Slug, StringComparison.OrdinalIgnoreCase))
                            {
                                TryExecuteAoeBurst(atk, dst, dst.Position, bursts[i]);
                            }
                        }
                    }
                }
            }

            // 5. Guardian Alliance 6pc: first_hit_holy_shockwave (1/round on melee hit or damaging divine spell)
            if (!_inExtraDamage && atk.IsEnemy(dst))
            {
                bool meleeOrDivine = (isWeaponHit && evt.AttackRoll.AttackType.IsMelee())
                    || (isSpellDmg && srcAbil.BlueprintNameIsDivineOrHoly(evt.Reason?.Ability?.SpellbookBlueprint));
                if (meleeOrDivine)
                {
                    var sw = GetBestActiveMech(atk, "first_hit_holy_shockwave");
                    if (sw != null && ConsumePerRoundFlag(atk, "holy_shockwave_" + sw.Slug))
                        ExecuteHolyShockwave(atk, dst.Position, sw);
                }
            }

            // 6. Kill-triggered area bursts
            if (isKill)
            {
                // Aroden-style AoE bursts on kill
                var bursts = GetActiveMechs(atk, "aoe_burst_trigger");
                for (int i = 0; i < bursts.Count; i++)
                {
                    var b = bursts[i];
                    var trigger = b.Str("trigger");
                    if (string.Equals(trigger, "necro_dmg_or_kill", StringComparison.OrdinalIgnoreCase)
                        && (!isSpellDmg || srcAbil.School != SpellSchool.Necromancy))
                        continue;
                    if (b.Bool("on_kill", false) || string.Equals(trigger, "crit_or_kill", StringComparison.OrdinalIgnoreCase))
                    {
                        TryExecuteAoeBurst(atk, dst, dst.Position, b);
                    }
                }
            }

            // 7. N1 Dragon Skull: Necromancy spell damage triggers AoE burst
            if (isSpellDmg && srcAbil.School == SpellSchool.Necromancy && atk.IsEnemy(dst))
            {
                var bursts = GetActiveMechs(atk, "aoe_burst_trigger");
                for (int i = 0; i < bursts.Count; i++)
                {
                    var b = bursts[i];
                    if (b.Bool("on_necro_damage", false)
                        || string.Equals(b.Str("trigger"), "necro_dmg_or_kill", StringComparison.OrdinalIgnoreCase))
                    {
                        TryExecuteAoeBurst(atk, dst, dst.Position, b);
                    }
                }
            }
        }

        private static void RechargeOnKill(UnitEntityData attacker)
        {
            foreach (var mechanic in GetActiveMechs(attacker, "kill_recharge_resource"))
            {
                var key = (attacker, "kill_rec_" + mechanic.Slug);
                PerCombatCounts.TryGetValue(key, out int used);
                if (used >= Math.Min(2, mechanic.Int("max_per_combat", 2)))
                    continue;

                var guid = mechanic.ResourceGuid != BlueprintGuid.Empty ? mechanic.ResourceGuid : mechanic.GuidField("res");
                var pool = GetResourceBp(guid);
                int amount = mechanic.Int("amount", 1);
                if (amount > 0 && pool != null && attacker.Resources.ContainsResource(pool) && !attacker.Resources.HasMaxAmount(pool))
                {
                    PerCombatCounts[key] = used + 1;
                    attacker.Resources.Restore(pool, amount);
                }
            }
        }

        private static void ExecuteLowHealthWave(UnitEntityData caster, MechanicDef wave)
        {
            int amount = wave.Int("flat", 20);
            for (int i = 0; i < Math.Min(100, wave.Int("dice", 10)); i++)
                amount += UnityEngine.Random.Range(1, 7);
            int heal = Math.Max(1, amount * 3 / 2);
            var source = GetUnitFact(caster, wave.FeatureGuid);
            foreach (var ally in GameHelper.GetTargetsAround(caster.Position, wave.Int("radius", 30).Feet(), false, false).ToArray())
            {
                if (ally != caster && ally.IsPlayerFaction && caster.IsAlly(ally) && !caster.IsEnemy(ally))
                    GameHelper.HealDamage(caster, ally, heal, source);
            }
            GameHelper.HealDamage(caster, caster, heal, source);
        }

        private static void ExecuteHolyShockwave(UnitEntityData caster, Vector3 center, MechanicDef sw)
        {
            if (caster == null || _inExtraDamage)
                return;
            float radiusM = sw.Int("radius", 15).Feet().Meters;
            int dice = sw.Int("dice", 6);
            int heal = sw.Int("heal", 30);
            var fact = GetUnitFact(caster, sw.FeatureGuid);

            _inExtraDamage = true;
            try
            {
                foreach (var u in GameHelper.GetTargetsAround(center, radiusM, false, false).ToArray())
                {
                    if (u == null || u.Descriptor.State.IsDead)
                        continue;
                    if ((u == caster || caster.IsAlly(u)) && !caster.IsEnemy(u) && u.IsPlayerFaction)
                    {
                        if (heal > 0)
                            GameHelper.HealDamage(caster, u, heal, fact);
                    }
                    else if (caster.IsEnemy(u) && !caster.IsAlly(u))
                    {
                        if (dice > 0)
                        {
                            var hd = new EnergyDamage(new DiceFormula(dice, DiceType.D6), 0, DamageEnergyType.Holy);
                            Rulebook.Trigger(new RuleDealDamage(caster, u, hd));
                        }
                    }
                }
            }
            finally { _inExtraDamage = false; }
        }

        private static void TryExecuteAoeBurst(UnitEntityData caster, UnitEntityData primaryTarget, Vector3 center, MechanicDef b)
        {
            if (caster == null || _inExtraDamage || _inAutoSpell || !caster.State.IsConscious)
                return;

            float radiusM = b.Int("radius", 20).Feet().Meters;
            int dice = b.Int("dice", 12);
            var diceType = ReadDiceType(b);
            string dmgType = b.Str("damage_type", "Force");
            bool igRes = b.Bool("ignore_res", false);
            bool igImm = b.Bool("ignore_imm", false);
            bool evilOnly = b.Bool("evil_only", false);
            int maxTargets = b.Int("max_targets", 0);
            int dc = GetDynamicSaveDc(caster, b);
            string saveStr = b.Str("save_type", "None");
            bool halfOnSave = b.Bool("half_on_save", true);
            var enemyBuffG = b.GuidField("enemy_buff");
            int enemyRounds = b.Int("enemy_rounds", b.Int("rounds", 2));
            bool applyProne = b.Bool("prone_on_fail", false);
            var allyBuffG = b.GuidField("ally_buff");
            int allyRounds = b.Int("ally_rounds", 2);

            SavingThrowType? saveType = ParseSaveType(saveStr);

            _inExtraDamage = true;
            try
            {
                var around = GameHelper.GetTargetsAround(center, radiusM, false, false).Distinct().ToList();
                var enemies = around.Where(u => caster.IsEnemy(u) && !caster.IsAlly(u)
                    && (!evilOnly || IsEvilUnit(u))).ToList();

                if (maxTargets > 0)
                {
                    enemies = enemies.OrderBy(u => u == primaryTarget ? 0 : 1)
                        .ThenBy(u => u.DistanceTo(center)).Take(maxTargets).ToList();
                }

                if (enemies.Count == 0 && allyBuffG == BlueprintGuid.Empty)
                    return;

                string key = "burst_" + b.Slug;
                bool perRound = b.Bool("per_round", true);
                if (perRound)
                {
                    CheckRoundRollover(caster);
                    if (PerRoundFlags.Contains((caster, key)))
                        return;
                }
                if (!TrySpendResourceOrCounter(caster, b, "burst"))
                    return;
                if (perRound)
                    PerRoundFlags.Add((caster, key));

                if (allyBuffG != BlueprintGuid.Empty)
                {
                    foreach (var ally in around)
                        if (ally.IsPlayerFaction && (ally == caster || caster.IsAlly(ally)) && !caster.IsEnemy(ally))
                            ApplyTimedBuff(ally, caster, allyBuffG, allyRounds);
                }

                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    if (enemy.State.IsDead || !caster.IsEnemy(enemy) || caster.IsAlly(enemy))
                        continue;
                    bool saved = false;
                    if (saveType.HasValue)
                    {
                        var save = Rulebook.Trigger(new RuleSavingThrow(enemy, saveType.Value, dc));
                        saved = save.Success;
                    }

                    if (dice > 0)
                    {
                        var dmg = CreateBaseDamage(dice, diceType, dmgType, igRes, igImm);
                        var deal = new RuleDealDamage(caster, enemy, dmg)
                        {
                            HalfBecauseSavingThrow = saved && halfOnSave
                        };
                        Rulebook.Trigger(deal);
                    }

                    if (!saved)
                    {
                        if (enemyBuffG != BlueprintGuid.Empty && !enemy.Descriptor.State.IsDead)
                            ApplyTimedBuff(enemy, caster, enemyBuffG, enemyRounds);
                        if (applyProne && !enemy.State.Prone.ShouldBeActive && enemy.CanBeKnockedOff())
                        {
                            enemy.State.Prone.ShouldBeActive = true;
                            EventBus.RaiseEvent<IKnockOffHandler>(h => h.HandleKnockOff(caster, enemy));
                        }
                    }
                    else if (b.Bool("debuff_even_on_save", false) && enemyBuffG != BlueprintGuid.Empty && !enemy.Descriptor.State.IsDead)
                    {
                        ApplyTimedBuff(enemy, caster, enemyBuffG, enemyRounds);
                    }
                }
            }
            finally { _inExtraDamage = false; }
        }

        // ------------------------- Healing Rules -------------------------

        public void OnEventAboutToTrigger(RuleHealDamage evt)
        {
            if (!Main.Enabled || evt?.Initiator == null)
                return;

            var healer = evt.Initiator;
            if (!healer.IsPlayerFaction)
                return;

            var abil = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
            if (abil == null)
                return;

            bool isSpellOrChannel = abil.Type == AbilityType.Spell
                || (abil.SpellDescriptor & (SpellDescriptor.Cure | SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal)) != 0;
            if (!isSpellOrChannel)
                return;

            var healMechs = GetActiveMechs(healer, "spell_heal_holy_pct");
            for (int i = 0; i < healMechs.Count; i++)
            {
                var hm = healMechs[i];
                int pct = hm.Int("pct", 30);
                if (pct > 0)
                    evt.AddModifierBonus(pct / 100f, GetUnitFact(healer, hm.FeatureGuid));
            }
        }

        public void OnEventDidTrigger(RuleHealDamage evt) { }

        // ------------------------- Utility Helpers -------------------------

        [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.ProvokeAttackOfOpportunity), MethodType.Getter)]
        private static class SafeCastingPatch
        {
            private static void Postfix(AbilityData __instance, ref bool __result)
            {
                if (Main.Enabled && __result && HasActiveKind(__instance.Caster?.Unit, "cast_no_interrupt"))
                    __result = false;
            }
        }

        [HarmonyPatch(typeof(RuleSavingThrow), nameof(RuleSavingThrow.OnTrigger), new[] { typeof(RulebookEventContext) })]
        private static class EquippedEvasionPatch
        {
            private static void Prefix(RuleSavingThrow __instance)
            {
                if (!Main.Enabled || __instance.StatType != StatType.SaveReflex || __instance.ImprovedEvasion
                    || !HasActiveKind(__instance.Initiator, "reflex_evasion_upgrade"))
                    return;

                // Native about-to-trigger handlers have already set the owner's existing evasion.
                if (__instance.Evasion)
                    __instance.ImprovedEvasion = true;
                else
                    __instance.Evasion = true;
            }
        }

        [HarmonyPatch(typeof(Feature), nameof(Feature.GetRank), new Type[] { })]
        private static class EquippedWeaponTrainingPatch
        {
            private static void Postfix(Feature __instance, ref int __result)
            {
                if (!Main.Enabled || __result <= 0 || !__instance.Blueprint.Groups.Contains(FeatureGroup.WeaponTraining))
                    return;

                var mechanic = GetBestActiveMech(__instance.Owner?.Unit, "non_fighter_weapon_fallback");
                if (mechanic != null)
                    __result += mechanic.Int("weapon_training_bonus", 2);
            }
        }

        private static bool HasWeaponTraining(UnitEntityData unit)
        {
            var wtBp = GetFactBp(WeaponTrainingFactGuid);
            if (wtBp != null && unit.HasFact(wtBp))
                return true;
            var facts = unit.Facts?.List;
            if (facts != null)
            {
                for (int i = 0; i < facts.Count; i++)
                {
                    var n = facts[i]?.Blueprint?.name;
                    if (n != null && n.IndexOf("WeaponTraining", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        private static bool IsCurrentAttackCharge()
        {
            var stack = Rulebook.CurrentContext?.EventStack;
            if (stack == null)
                return false;
            foreach (var e in stack)
            {
                if (e is RuleAttackWithWeapon aww)
                    return aww.IsCharge;
            }
            return false;
        }

        private static bool IsUnitFlatFooted(UnitEntityData attacker, UnitEntityData target)
        {
            if (target?.Descriptor?.State == null)
                return false;
            if (target.Descriptor.State.HasCondition(UnitCondition.LoseDexterityToAC))
                return true;
            if (IsFirstRound(attacker) && HasActiveKind(attacker, "combat_round1_flatfooted"))
                return true;
            return !target.CombatState.IsEngage(attacker) && !target.CombatState.IsEngaged;
        }

        private static bool MatchesWeaponFilter(ItemEntityWeapon wpn, MechanicDef m)
        {
            if (wpn?.Blueprint == null)
                return false;
            if (m.WeaponGuid != BlueprintGuid.Empty && wpn.Blueprint.AssetGuid != m.WeaponGuid)
                return false;
            return MatchesWeaponCategory(wpn, m);
        }

        private static bool MatchesWeaponCategory(ItemEntityWeapon wpn, MechanicDef m)
        {
            if (m.Bool("finesse_or_ranged", false))
            {
                var bp = wpn.Blueprint;
                if (bp.IsRanged || bp.IsLight)
                    return true;
                switch (bp.Category)
                {
                    case WeaponCategory.Rapier:
                    case WeaponCategory.DuelingSword:
                    case WeaponCategory.Estoc:
                    case WeaponCategory.ElvenCurvedBlade:
                    case WeaponCategory.SawtoothSabre:
                    case WeaponCategory.Shortsword:
                    case WeaponCategory.Dagger:
                    case WeaponCategory.PunchingDagger:
                    case WeaponCategory.Kukri:
                    case WeaponCategory.Starknife:
                    case WeaponCategory.UnarmedStrike:
                    case WeaponCategory.Ray:
                    case WeaponCategory.Touch:
                    case WeaponCategory.KineticBlast:
                        return true;
                }
                return false;
            }

            var catStr = m.Str("weapon_category");
            if (string.IsNullOrEmpty(catStr))
                return true;
            if (Enum.TryParse<WeaponCategory>(catStr, true, out var cat))
                return wpn.Blueprint.Category == cat;
            return true;
        }

        private static bool IsUndeadUnit(UnitEntityData unit)
        {
            if (unit?.Descriptor == null)
                return false;
            var undeadBp = GetFactBp(UndeadTypeGuid);
            if (undeadBp != null && unit.Descriptor.HasFact(undeadBp))
                return true;
            var bpName = unit.Blueprint?.name ?? "";
            return bpName.IndexOf("Undead", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Skeleton", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Zombie", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Lich", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Vampire", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Ghoul", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Wight", StringComparison.OrdinalIgnoreCase) >= 0
                || bpName.IndexOf("Ravener", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsHolyDamageSpell(BlueprintAbility srcAbil, RuleCalculateDamage evt)
        {
            if ((srcAbil.SpellDescriptor & (SpellDescriptor.Good | SpellDescriptor.Divine | SpellDescriptor.Cure | SpellDescriptor.ChannelPositiveHarm)) != 0)
                return true;
            foreach (var d in evt.DamageBundle)
            {
                if (d is EnergyDamage ed && (ed.EnergyType == DamageEnergyType.Holy || ed.EnergyType == DamageEnergyType.PositiveEnergy))
                    return true;
            }
            return false;
        }

        private static ModifierDescriptor ParseModifierDescriptor(string s, ModifierDescriptor fallback)
        {
            if (!string.IsNullOrEmpty(s) && Enum.TryParse<ModifierDescriptor>(s, true, out var val))
                return val;
            return fallback;
        }

        [HarmonyPatch(typeof(ContextRankConfig), "GetBaseValue")]
        private static class GuardiansHelmClassLevelPatch
        {
            private static void Postfix(ContextRankConfig __instance, MechanicsContext context, ref int __result)
            {
                __result = AddDurationCasterLevel(__instance, context, __result);
                if (!Main.Enabled || __instance == null || context?.MaybeCaster == null || __result <= 0)
                    return;
                if (!__instance.IsBasedOnClassLevel)
                    return;

                var caster = context.MaybeCaster;
                if (!caster.IsPlayerFaction)
                    return;

                var helm = GetBestActiveMech(caster, "class_ability_level_bonus");
                if (helm == null)
                    return;

                var abil = context.SourceAbility;
                if (abil == null)
                    return;

                bool match = (abil.SpellDescriptor & (SpellDescriptor.ChannelPositiveHeal
                    | SpellDescriptor.ChannelPositiveHarm
                    | SpellDescriptor.ChannelNegativeHeal
                    | SpellDescriptor.ChannelNegativeHarm)) != 0;
                if (!match)
                {
                    var n = abil.name ?? "";
                    match = n.IndexOf("LayOnHands", StringComparison.OrdinalIgnoreCase) >= 0
                         || n.IndexOf("SmiteEvil", StringComparison.OrdinalIgnoreCase) >= 0
                         || n.IndexOf("Channel", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                if (match)
                    __result += helm.Int("bonus", 4);
            }
        }

        private static bool IsStandardElement(DamageEnergyType et)
        {
            return et == DamageEnergyType.Fire
                || et == DamageEnergyType.Cold
                || et == DamageEnergyType.Electricity
                || et == DamageEnergyType.Acid
                || et == DamageEnergyType.Sonic;
        }

        private static DamageEnergyType ParseEnergyType(string s, DamageEnergyType fallback)
        {
            if (!string.IsNullOrEmpty(s) && Enum.TryParse<DamageEnergyType>(s, true, out var val))
                return val;
            return fallback;
        }

        private static SavingThrowType? ParseSaveType(string s)
        {
            if (string.IsNullOrEmpty(s) || string.Equals(s, "None", StringComparison.OrdinalIgnoreCase))
                return null;
            if (Enum.TryParse<SavingThrowType>(s, true, out var st))
                return st;
            return null;
        }

        private static DiceType ReadDiceType(MechanicDef mechanic)
        {
            int sides = mechanic.Int("sides", 6);
            return Enum.TryParse("D" + sides, out DiceType dice) ? dice : DiceType.D6;
        }

        private static BaseDamage CreateBaseDamage(int dice, DiceType dt, string dmgType, bool igRes, bool igImm)
        {
            if (string.Equals(dmgType, "Force", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dmgType, "Sonic/Force", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dmgType, "SonicOrForce", StringComparison.OrdinalIgnoreCase))
                return new ForceDamage(new ModifiableDiceFormula(new DiceFormula(dice, dt)), 0);
            if (string.Equals(dmgType, "Direct", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dmgType, "Poison", StringComparison.OrdinalIgnoreCase))
                return new DirectDamage(new DiceFormula(dice, dt), 0);
            if (string.Equals(dmgType, "Elemental", StringComparison.OrdinalIgnoreCase))
            {
                DamageEnergyType[] pool =
                {
                    DamageEnergyType.Fire,
                    DamageEnergyType.Cold,
                    DamageEnergyType.Electricity,
                    DamageEnergyType.Acid
                };
                var chosen = pool[UnityEngine.Random.Range(0, pool.Length)];
                return new EnergyDamage(new DiceFormula(dice, dt), 0, chosen)
                {
                    IgnoreReduction = igRes,
                    IgnoreImmunities = igImm
                };
            }
            var et = ParseEnergyType(dmgType, DamageEnergyType.Holy);
            return new EnergyDamage(new DiceFormula(dice, dt), 0, et)
            {
                IgnoreReduction = igRes,
                IgnoreImmunities = igImm
            };
        }

        private static void AddConfiguredDamage(RulePrepareDamage evt, int dice, DiceType dt, string dmgType, bool igRes, bool igImm)
        {
            evt.Add(CreateBaseDamage(dice, dt, dmgType, igRes, igImm));
        }
    }

    internal static class AbilityDivineExtensions
    {
        public static bool BlueprintNameIsDivineOrHoly(this BlueprintAbility bp, BlueprintSpellbook sb)
        {
            if (bp == null) return false;
            if ((bp.SpellDescriptor & (SpellDescriptor.Good | SpellDescriptor.Cure | SpellDescriptor.RestoreHP | SpellDescriptor.ChannelPositiveHeal | SpellDescriptor.Divine)) != 0)
                return true;
            return sb != null && !sb.IsArcane;
        }
    }
}
