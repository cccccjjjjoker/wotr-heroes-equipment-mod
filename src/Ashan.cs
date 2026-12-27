using Main = HeroesEquipmentMod.Main;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Selection;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Items.Weapons;
using Kingmaker.Designers;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Enums.Damage;
using Kingmaker.Items;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using Unit = Kingmaker.EntitySystem.Entities.UnitEntityData;
using Energy = Kingmaker.Enums.Damage.DamageEnergyType;
using Mod = Kingmaker.Enums.ModifierDescriptor;
using Form = Kingmaker.Enums.Damage.PhysicalDamageForm;

namespace HeroesEquipmentExpansion;

internal sealed partial class ExpansionMechanics
{
    private static readonly Dictionary<string, BlueprintGuid> effects = new(StringComparer.Ordinal);
    private static readonly ConditionalWeakTable<Unit, RoundState> rounds = new();
    private sealed class RoundState
    {
        public int combat, round, shots, arrows;
        public bool momentum, firstShot, mountain;
    }

    internal static void LoadAshan(Dictionary<string, string> ids)
    {
        effects.Clear();
        foreach (var p in ids) effects[p.Key] = BlueprintGuid.Parse(p.Value);
    }

    // Perform the same equipment restriction check as ItemEntity, before the weapon grants proficiency.
    [HarmonyLib.HarmonyPatch(typeof(ItemEntityWeapon), "CanBeEquippedInternal")]
    private static class FauchardProficiency
    {
        private static void Postfix(ItemEntityWeapon __instance, UnitDescriptor __0, ref bool __result)
        {
            if (!__result && Main.Enabled && __instance.Blueprint.name == "titan-storm-fauchard")
                __result = __instance.Blueprint.CanBeEquippedBy(__0);
        }
    }

    internal static int GoldAtRest(bool purse, bool bag, bool chest) =>
        (purse ? 1500 : 0) + (bag ? 4500 : 0) + (chest ? 12000 : 0);

    private static void RestAshan(Unit u)
    {
        var player = Game.Instance.Player;
        if (!player.PartyAndPets.Contains(u)) return;
        int gold = GoldAtRest(Gear(u, "purse-of-endless-gold"), Gear(u, "bag-of-endless-gold"), Gear(u, "chest-of-endless-gold"));
        if (gold != 0) player.GainMoney(gold);
        if (!Gear(u, "dwarven-pickaxe")) return;
        void Give(string id, int count) =>
            player.Inventory.Add(ResourcesLibrary.TryGetBlueprint<Kingmaker.Blueprints.Items.BlueprintItem>(BlueprintGuid.Parse(id)), count, null);
        Give("6a7cdeb14fc6ef44580cf639c5cdc113", 5);
        Give("92752bbbf04dfa1439af186f48aee0e9", 25);
        Give("66e2ab66e3e0c514f977cd22b3d7a0cd", 10);
    }

    private static RoundState Turn(Unit u)
    {
        var r = rounds.GetOrCreateValue(u);
        int now = CurrentRound(u);
        if (r.round != now || r.combat != _combatId)
        {
            r.combat = _combatId;
            r.round = now;
            r.shots = r.arrows = 0;
            r.momentum = r.firstShot = r.mountain = false;
        }
        return r;
    }

    private static bool Gear(Unit u, string key) => u != null && effects.TryGetValue(key, out var id) && Resonance.Live(u, id);
    private static EntityFact Origin(Unit u, string key) => u.GetFact(Resonance.FactType(effects[key]));
    private static bool W(ItemEntityWeapon w, string slug) => w != null && _data != null && _data.ItemsBySlug.TryGetValue(slug, out var item) &&
        (w.Blueprint.AssetGuid == item.ItemGuid || w.Shield?.Blueprint.AssetGuid == item.ItemGuid);
    private static bool Dual(Unit u) => u.Body.SecondaryHand.MaybeWeapon is { IsShield: false, Blueprint.IsNatural: false };
    private static bool Shield(Unit u) => u.Body.SecondaryHand.MaybeShield != null;
    private static bool First(Unit u, string key) => ConsumePerRoundFlag(u, key);
    private static void Timed(Unit u, Unit t, string key, int duration = 2) => ApplyTimedBuff(t, u, effects[key], duration);
    private static void Sustain(Unit u, string key, bool on, Unit source = null)
    {
        if (!effects.TryGetValue(key, out var id)) return;
        var bp = GetBuffBp(id);
        if (bp == null) return;
        var b = u.Buffs.GetBuff(bp);
        if (!on) b?.Remove();
        else if (b == null) ApplyTimedBuff(u, source ?? u, id, 0);
    }

    // The native component owns and removes only the feats it actually granted.
    // FeatureParam.Equals uses WeaponFocusPlus' configured groups when present.
    private static void Grant(Unit u, EntityFact owner, string id, WeaponCategory? category = null)
    {
        if (owner?.IsActive != true) return;
        var feat = Resonance.FactType(BlueprintGuid.Parse(id));
        if (feat == null) return;
        FeatureParam param = category.HasValue ? new FeatureParam(category) : null;
        if (param == null && u.HasFact(feat)) return;
        if (param != null)
            foreach (var fact in u.Facts.List)
                if (fact is Feature f && f.Blueprint == feat && param.Equals(f.Param)) return;
        foreach (var component in owner.Components)
            if (component.SourceBlueprintComponent is AddParametrizedFeatures)
            {
                var data = component.GetData<AddParametrizedFeaturesData>();
                var added = u.AddFact<Feature>(feat, null, param);
                if (added != null) data.AppliedFeatures.Add(added);
                return;
            }
    }

    internal static void SyncAshan(Unit u)
    {
        // Respect native and FeatTaxStandalone grants, including grants made by other equipment.
        const string precise = "8f3d1e6b4be006f4d896081f2f889665";
        if (Gear(u, "marksman-crossbow"))
            Grant(u, Origin(u, "marksman-crossbow"), "0da0c194d6e1d43419eb8d990b28e0ab");
        if (Gear(u, "emerald-yumi-bow")) Grant(u, Origin(u, "emerald-yumi-bow"), precise);
        if (Has(u, 32))
        {
            Grant(u, Source(u, 32), precise);
            Grant(u, Source(u, 32), "46f970a6b9b5d2346b10892673fe6e74");
        }
        if (Has(u, 25))
        {
            Grant(u, Source(u, 25), "1e1f627d26ad36f43bbd26cc2bf8ac7e", WeaponCategory.Scimitar);
            Grant(u, Source(u, 25), "f4201c85a991369408740c6888362e20", WeaponCategory.Scimitar);
        }
        if (Has(u, 26))
        {
            Grant(u, Source(u, 26), "31470b17e8446ae4ea0dacd6c5817d86", WeaponCategory.Scimitar);
            Grant(u, Source(u, 26), "09c9e82965fb4334b984a1e9df3bd088", WeaponCategory.Scimitar);
        }
        if (Has(u, 27)) Grant(u, Source(u, 27), "7cf5edc65e785a24f9cf93af987d66b3", WeaponCategory.Scimitar);
        if (Gear(u, "cloak-of-sylanna"))
            foreach (var cat in bows) Grant(u, Origin(u, "cloak-of-sylanna"), "05a3b543b0a0a0346a5061e90f293f0b", cat);
        Sustain(u, "FireWard", Has(u, 31) && (Gear(u, "cloak-of-arkath") || Gear(u, "flamegold-shield")));
        bool guard = Gear(u, "pauldrons-of-the-protector");
        Sustain(u, "TitanGuard", guard && !Dual(u));
        Sustain(u, "TitanShield", guard && Dual(u));
        Sustain(u, "Quick", Gear(u, "ring-of-haste") || Gear(u, "assassins-boots"));
        Sustain(u, "Lifeblood", Gear(u, "lifeblood-pendant"));
        if (!Has(u, 42)) ClearStack(u, "Charge", 20);

        else if (!At(u,9,10) && Stack(u,"Charge",20) > 10)
        {
            ClearStack(u,"Charge",20);
            Timed(u,u,"Charge10");
        }
        Sustain(u,"CaptainFear",Gear(u,"captains-hat") && MainHand(u) == 2);
        SyncDragon(u);
        if (!Gear(u, "libram-of-the-prophet")) Sustain(u, "Word", false);
    }

    internal static void SyncCompanion(Unit u, bool active)
    {
        if (u.Master != null && !u.IsSummoned())
            Sustain(u, "Amber", active && Gear(u.Master, "amber-of-brythigga"), u.Master);
    }

    private static readonly WeaponCategory[] bows = { WeaponCategory.Longbow, WeaponCategory.Shortbow,
        WeaponCategory.LightCrossbow, WeaponCategory.HeavyCrossbow };
    private static void ResetAshan(bool combat)
    {
        var party = Game.Instance?.Player?.PartyAndPets;
        if (party == null) return;
        foreach (var u in party)
        {
            if (u == null) continue;
            if (combat && Gear(u, "crest-of-honor-aura")) GrantTempHp(u, 30, "CrestOfHonor");
            if (!combat) ClearStack(u, "Charge", 20);
        }
    }
    private static readonly Dictionary<string, string[]> ranks = new()
    {
        ["Lock"] = Ranks("Lock", 4),
        ["Charge"] = Ranks("Charge", 20),
        ["Doom"] = Ranks("Doom", 3),
        ["Mountain"] = Ranks("Mountain", 4),
        ["Bleed"] = Ranks("Bleed", 3)
    };
    private static string[] Ranks(string key, int max) =>
        Enumerable.Range(0, max + 1).Select(i => key + i).ToArray();

    private static int Stack(Unit u, string key, int limit)
    {
        var keys = ranks[key];
        for (int i = limit; i > 0; --i) if (Gear(u, keys[i])) return i;
        return 0;
    }
    private static int ClearStack(Unit u, string key, int limit)
    {
        int old = Stack(u, key, limit);
        if (old != 0) Sustain(u, ranks[key][old], false);
        return old;
    }
    private static void Increase(Unit u, Unit t, string key, int limit, int amount = 1)
    {
        int rank = Math.Min(limit, ClearStack(t, key, limit) + amount);
        Timed(u, t, ranks[key][rank]);
    }

    private static readonly BlueprintGuid Cleansing = BlueprintGuid.Parse("70627866e1d553618b046fa42b49dea9");
    internal static int HealingRank(string name)
    {
        if (name.Contains("Critical") || name.StartsWith("Heal", StringComparison.Ordinal) || name.Contains("MassHeal")) return 4;
        if (name.Contains("Serious")) return 3;
        return name.Contains("Moderate") ? 2 : 1;
    }

    [ThreadStatic] private static bool purifying;

    internal static bool PassiveHealing(string name) =>
        name.Contains("Vampiric") || name.Contains("LifeSteal") || name.Contains("FastHealing") || name.Contains("Regeneration");

    internal static bool FullHeal(string name) =>
        name == "Heal" || name == "HealCast" || name.StartsWith("HealMass", StringComparison.Ordinal) || name.Contains("MassHeal");

    internal static int RestoreAmount(int rank, int lost, bool drain) =>
        lost <= 0 ? 0 : rank == 4 ? lost : Math.Min(lost, drain ? rank : 2 * rank);

    // The native Count combines both kinds. Match RemoveTemporary's treatment of
    // SaveOrBecamePermanent without probing the unit with an empty healing event.
    private static class LevelData
    {
        internal static readonly System.Reflection.FieldInfo Rows = HarmonyLib.AccessTools.Field(typeof(UnitPartNegativeLevels), "m_LevelsData");
        private static readonly Type Row = Rows.FieldType.GetGenericArguments()[0];
        internal static readonly System.Reflection.FieldInfo Kind = Row.GetField("Type");
        internal static readonly System.Reflection.FieldInfo Count = Row.GetField("Count");
    }

    internal static int TemporaryLevels(UnitPartNegativeLevels levels)
    {
        int count = 0;
        foreach (var row in (System.Collections.IEnumerable)LevelData.Rows.GetValue(levels))
            if ((EnergyDrainType)LevelData.Kind.GetValue(row) != EnergyDrainType.Permanent)
                count += (int)LevelData.Count.GetValue(row);
        return count;
    }

    internal static bool NextDrain(int rank, bool heal, int used, int temporary, int permanent,
        out EnergyDrainHealType temp, out EnergyDrainHealType perm)
    {
        temp = perm = EnergyDrainHealType.None;
        if (used >= rank) return false;
        if (temporary > 0) temp = rank == 4 ? EnergyDrainHealType.All : EnergyDrainHealType.One;
        if (permanent > 0 && (rank == 4 || temporary == 0))
            perm = rank == 4 && heal ? EnergyDrainHealType.All : EnergyDrainHealType.One;
        return temp != EnergyDrainHealType.None || perm != EnergyDrainHealType.None;
    }

    internal static void Purify(RuleHealDamage evt)
    {
        var u = evt.Initiator;
        var t = evt.Target;
        if (purifying || evt.IsFake || evt.Interrupted || u == null || t == null || (!Gear(u, "libram-of-the-prophet") &&
            u.Body.PrimaryHand.MaybeItem?.Blueprint.AssetGuid != Cleansing &&
            u.Body.SecondaryHand.MaybeItem?.Blueprint.AssetGuid != Cleansing)) return;
        var ability = evt.Reason?.Ability?.Blueprint ?? evt.Reason?.Context?.SourceAbility;
        if (ability == null || evt.SourceFact is Buff || evt.Reason?.Context?.AssociatedBlueprint is Kingmaker.UnitLogic.Buffs.Blueprints.BlueprintBuff) return;
        string name = ability.name;
        if (PassiveHealing(name)) return;
        int rank = HealingRank(name);
        purifying = true;
        try
        {
            for (int used = 0; used < rank; used++)
            {
                var levels = t.Get<UnitPartNegativeLevels>();
                if (levels == null || levels.Count == 0) break;
                int temporary = TemporaryLevels(levels);
                if (!NextDrain(rank, FullHeal(name), used, temporary, levels.Count - temporary, out var temp, out var perm)) break;
                var rule = Rulebook.Trigger(new RuleHealEnergyDrain(u, t, temp, perm));
                if (rule.TemporaryHealed + rule.PermanentHealed == 0) break;
            }
            foreach (var stat in t.Stats.Attributes)
            {
                int damage = RestoreAmount(rank, stat.Damage, false);
                if (damage > 0) Rulebook.Trigger(new RuleHealStatDamage(u, t, stat.Type, damage));
                int drain = RestoreAmount(rank, stat.Drain, true);
                if (drain > 0) Rulebook.Trigger(new RuleHealStatDamage(u, t, stat.Type, drain) { ShouldHealDrain = true });
            }
        }
        finally { purifying = false; }
    }

    internal static int RangeBonus(Unit u, BlueprintItemWeapon w)
    {
        if (_data == null || u?.IsPlayerFaction != true) return 0;
        int n = Gear(u, "all-seeing-crown") ? 20 : 0;
        if (w.name == "centaurs-bow") n += 20;
        if (w.name == "shroomwood-bow") n += 30;
        return n;
    }
}
