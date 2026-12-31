using Kingmaker.Localization;
using Kingmaker.Localization.Shared;
using HeroesEquipmentMod;
using Kingmaker.UnitLogic;
using Kingmaker.EntitySystem;
using Kingmaker;
#pragma warning disable CS0649 // JSON fields
using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Items;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.MVVM._VM.Tooltip.Bricks;
using Owlcat.Runtime.UI.Tooltips;
using Newtonsoft.Json;
using System.Linq;

internal static class Resonance
{
    internal sealed class Item
    {
        public string id, name;
        public bool weapon, universal, divineWeaponOnly;
        public int core = -1;
        public int[] cores, p;
        internal bool IsCore(int set) => cores == null ? core == set : Array.IndexOf(cores, set) >= 0;
    }

    internal static bool NeedsWeapon(int set) => set is 1 or 3 or 4 or 5 or 9;
    internal static int Top(int set) => bySet[set][bySet[set].Length - 1].need;
    internal sealed class Tier { public string id, title, desc, titleEn, descEn, baseZh, baseEn; public int s, need; public BlueprintGuid guid; }
    sealed class Config { public Dictionary<string,string> party, effects; public Dictionary<string,Dictionary<string,int>> divineSpells; public string[] sets, setsEn, legacy; public Item[] items; public Tier[] tiers; }
    static Config data;
    internal static Dictionary<string,Dictionary<string,int>> Spells => data.divineSpells;
    internal static bool Divine(UnitEntityData u) => u?.Descriptor?.Spellbooks?.Any(book => SacredArms.Divine(book)) == true;
    internal static bool At(UnitEntityData u, int set, int need) =>
        bySet != null && u?.IsPlayerFaction == true && Live(u, bySet[set][need/2-1].guid);
    internal static BlueprintGuid Effect(string key) => BlueprintGuid.Parse(data.effects[key]);
    private static Tier[][] bySet;
    internal const string ChainDescriptionKey = "8bd66c97-b3de-52e5-aa1e-6a684e33dbd3";
    private static Tier chainTier;

    internal static bool IsEquipment(BlueprintItem bp) =>
        bp != null && lookup != null && lookup.ContainsKey(bp.AssetGuid);

    internal static string Description(Tier tier, bool zh, bool chain)
    {
        if (tier == chainTier && !chain) return zh ? tier.baseZh : tier.baseEn;
        return zh ? tier.desc : tier.descEn;
    }

    internal static void RefreshChainText()
    {
        if (chainTier == null || !Registrar.LocInjected) return;
        var pack = LocalizationManager.CurrentPack;
        if (pack != null) pack.PutString(ChainDescriptionKey, Description(chainTier,
            pack.Locale == Locale.zhCN, ChainCasting.Enabled));
    }
    static Dictionary<BlueprintGuid, Item> lookup;
    internal static Tier[] Tiers => data.tiers;
    internal static bool Restricted(BlueprintGuid id) => lookup != null && lookup.TryGetValue(id, out var item) && item.divineWeaponOnly;
    internal static Item Membership(BlueprintGuid id) => lookup[id];
    internal static string[] SetNames(bool zh) => zh ? data.sets : data.setsEn;
    internal static Tier[] SetTiers(int set) => bySet[set];
    internal static readonly HashSet<BlueprintGuid> BaseFacts = new();

    internal static void Load(string root)
    {
        data = JsonConvert.DeserializeObject<Config>(File.ReadAllText(Path.Combine(root, "data", "resonance.json")));
        // Keep the compiled combat hooks synchronized with the table, even if the JSON is reordered.
        data.tiers = data.tiers.OrderBy(t => t.need > (t.s == 0 ? 14 : t.s == 1 ? 10 : 8)).ThenBy(t => t.s).ThenBy(t => t.need).ToArray();
        if (data.tiers.Length != 61 || data.items.Length != 158 || data.items.Any(x => x.p.Length != 10))
            throw new InvalidDataException("Incomplete resonance data");
        bySet = Enumerable.Range(0, 10).Select(i => Tiers.Where(t => t.s == i).ToArray()).ToArray();
        chainTier = Tiers.Single(t => t.s == 0 && t.need == 8 && t.id == ChainCasting.TierId);
        ClearFactTypes();
        PartyBenefits.Load(data.party);
        HeroesEquipmentExpansion.ExpansionMechanics.LoadAshan(data.effects);
        BaseFacts.Clear();
        lookup = data.items.ToDictionary(i => BlueprintGuid.Parse(i.id));
        foreach (var id in data.legacy) BaseFacts.Add(BlueprintGuid.Parse(id));
        foreach (var t in Tiers) { t.guid = BlueprintGuid.Parse(t.id); if (t.s < 2) BaseFacts.Add(t.guid); }
    }
    // Each owner reuses its own scratch space. Scores and gates describe the same loadout.
    internal sealed class Scores
    {
        private readonly HashSet<BlueprintGuid> ids = new();
        private readonly int[] link = new int[10];
        internal readonly int[] Points = new int[10];
        internal readonly bool[] CanUnlockTop = new bool[10];

        internal bool Grants(Tier tier) => Points[tier.s] >= tier.need &&
            (tier.need != Top(tier.s) || CanUnlockTop[tier.s]);

        internal bool ReadGear(UnitEntityData unit, ItemEntity inspected, HashSet<ItemEntity> worn)
        {
            ids.Clear();
            worn?.Clear();
            bool backup = inspected != null;
            var body = unit.Body;
            for (int i = 0; i < 20; i++)
            {
                var item = EquipmentRoster.GetBodySlotItem(body, i);
                if (item == null) continue;
                if (ReferenceEquals(inspected, item)) backup = false;
                if (item.Blueprint == null) continue;
                worn?.Add(item);
                ids.Add(item.Blueprint.AssetGuid);
            }
            if (!backup)
            {
                var main = body?.PrimaryHand?.MaybeWeapon;
                var off = body?.SecondaryHand?.MaybeWeapon;
                Calculate(ids, main?.Blueprint.AssetGuid ?? BlueprintGuid.Empty, off?.Blueprint.AssetGuid ?? BlueprintGuid.Empty,
                    HeroesEquipmentExpansion.ExpansionMechanics.IsDualMelee(main, off), Divine(unit));
            }
            return backup;
        }

        private static int WeaponPoints(Item item, int set, bool divine) =>
            item == null || !item.weapon || (set == 8 && item.divineWeaponOnly && !divine) ? 0 : item.p[set];

        // Only active hands can contribute weapons. Two distinct copies may share a blueprint.
        internal int[] Calculate(HashSet<BlueprintGuid> equipped, BlueprintGuid main, BlueprintGuid off, bool dual, bool divine = false)
        {
            Array.Clear(Points, 0, 10);
            Array.Clear(CanUnlockTop, 0, 10);
            Array.Clear(link, 0, 10);
            int universal = 0;
            foreach (var g in equipped)
            {
                if (!lookup.TryGetValue(g, out var item) || item.weapon) continue;
                if (item.universal) { universal++; continue; }
                for (int s = 0; s < 10; s++)
                {
                    int p = item.p[s];
                    if (p <= 0) continue;
                    if (item.IsCore(s))
                    {
                        Points[s] += p;
                        if (!NeedsWeapon(s)) CanUnlockTop[s] = true;
                    }
                    else link[s] += p;
                }
            }
            lookup.TryGetValue(main, out var primary);
            lookup.TryGetValue(off, out var secondary);
            for (int s = 0; s < 10; s++)
            {
                int a = WeaponPoints(primary, s, divine), b = WeaponPoints(secondary, s, divine);
                int weapon = dual ? Math.Min(4, a + b) : Math.Max(a, b);
                if (NeedsWeapon(s)) CanUnlockTop[s] = weapon > 0;
                Points[s] += weapon + Math.Min(3, link[s]);
                // Universal relics augment existing points, but cannot start a set by themselves.
                if (Points[s] > 0) Points[s] += universal;
            }
            return Points;
        }
    }

    // Cache blueprint definitions only. Ownership and activity are always queried live.
    private static readonly Dictionary<BlueprintGuid, BlueprintUnitFact> factTypes = new();
    internal static void ClearFactTypes() => factTypes.Clear();

    internal static BlueprintUnitFact FactType(BlueprintGuid id)
    {
        if (!factTypes.TryGetValue(id, out var bp) || bp == null)
        {
            bp = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(id);
            if (bp != null) factTypes[id] = bp;
        }
        return bp;
    }

    internal static EntityFact LiveFact(UnitEntityData u, BlueprintGuid id)
    {
        var bp = FactType(id);
        var f = bp == null ? null : u.Descriptor.GetFact(bp);
        return f != null && f.IsActive && !f.IsDisposed ? f : null;
    }
    internal static bool Live(UnitEntityData u, BlueprintGuid id) => LiveFact(u, id) != null;
    internal static bool Has(UnitEntityData u, int tier) => u != null && u.IsPlayerFaction && Live(u, Tiers[tier].guid);
    internal static bool HasPoints(int[] points)
    {
        for (int i = 0; i < points.Length; i++)
            if (points[i] > 0) return true;
        return false;
    }

    internal static string Role(Item item, int s, bool zh)
    {
        if (item.universal) return zh ? "全系通用" : "Universal";
        if (item.weapon)
        {
            if (NeedsWeapon(s)) return zh ? "核心武器" : "Core weapon";
            if (s == 8 && item.divineWeaponOnly)
                return zh ? "共鸣武器（需神术法术书）" : "Weapon (divine spellbook required)";
            return zh ? "共鸣武器" : "Weapon";
        }
        if (!item.IsCore(s)) return zh ? "跨系联动" : "Linked";
        if (item.cores?.Length > 1) return zh ? "核心部件（双核心）" : "Core (dual core)";
        return zh ? "核心部件" : "Core";
    }

    internal static string Rules(bool zh) => zh
        ? "双持两把近战武器时，同系武器点数相加，最多 4 点。持盾等其他情况只取较高值。跨系联动每系最多 3 点。仅最高档需要核心。"
        : "Two melee weapons add up to 4 points per set. With a shield or any other setup, only the higher weapon bonus counts. Linked items add up to 3 points per set. Only the top tier requires a core.";

    internal static string Progress(Scores scores, int s, bool zh)
    {
        int max = Top(s);
        bool weapon = NeedsWeapon(s);
        if (scores == null)
            return weapon
                ? (zh ? $"{max} 点档需手持为本系提供至少 1 点的核心武器" : $"At {max} pts, wield a weapon worth at least 1 point in this set")
                : (zh ? $"{max} 点档需装备本系核心部件" : $"At {max} pts, equip a core item from this set");
        int points = scores.Points[s];
        string state;
        if (!scores.CanUnlockTop[s])
            state = weapon ? (zh ? "最高档锁定，未手持本系核心武器" : "Top tier locked, no core weapon in hand")
                           : (zh ? "最高档锁定，缺少本系核心部件" : "Top tier locked, core item missing");
        else if (points < max)
            state = zh ? $"核心条件已满足，距最高档还差 {max - points} 点" : $"Core ready, {max - points} pts to top tier";
        else state = zh ? "最高档已解锁" : "Top tier unlocked";
        return (zh ? $"当前 {points} / {max} 点" : $"{points} / {max} pts") + " · " + state;
    }

    internal static IEnumerable<string> Preview(Item item, Scores scores, bool backup, bool zh,
        bool chain, Func<Tier, bool> active, UnitEntityData wearer = null)
    {
        string L(string cn, string en) => zh ? cn : en;
        bool worn = scores != null && !backup;
        if (item.universal && (!worn || !HasPoints(scores.Points)))
        {
            yield return "<b><color=#5C2A14>" + L("【通用共鸣】", "[Resonance]") +
                "</color></b>  <color=#6B4E2E>" + L("全系通用 +1 点", "Universal +1 pt") + "</color>";
            yield return worn ? L("尚无其他装备提供共鸣点数。", "No other equipment grants resonance points.")
                : L("置于快捷栏时，已有点数的每个共鸣系额外获得 1 点。", "In a quick slot, adds 1 point to each set with points from other gear.");
            yield break;
        }
        for (int s = 0; s < item.p.Length; s++)
        {
            int points = item.p[s];
            if (points == 0 || (item.universal && scores.Points[s] <= 0)) continue;
            string label = Role(item, s, zh);
            string heading = L($"【套装共鸣 · {data.sets[s]}】", $"[Resonance · {data.setsEn[s]}]");
            string header = $"<b><color=#5C2A14>{heading}</color></b>  <color=#6B4E2E>{label} +{points}" +
                L(" 点", points == 1 ? " pt" : " pts") + "</color>";
            if (backup)
                header += "\n<color=#7A7168>" + L("位于备用武器栏（当前未计分）", "Inactive weapon set (not counted)") + "</color>";
            string color = worn && scores.CanUnlockTop[s] ? "#1F5E2C" : "#6B4E2E";
            header += $"\n<color={color}>{Progress(worn ? scores : null, s, zh)}</color>";
            yield return header;
            foreach (var tier in bySet[s])
            {
                string name = L($"[{tier.need} 点] {tier.title}", $"[{tier.need} pts] {tier.titleEn}");
                string body = L("：", ": ") + Description(tier, zh, chain);
                yield return worn && scores.Grants(tier) && (active != null ? active(tier) : Live(wearer, tier.guid))
                    ? $"<color=#1F5E2C><b>◆ {name}</b></color><color=#26211C>{body}</color>"
                    : $"<color=#7A7168>◇ {name}{body}</color>";
            }
        }
        yield return "<size=85%><color=#6B4E2E>" + Rules(zh) + "</color></size>";
    }

    [HarmonyPatch(typeof(TooltipTemplateItem), "GetBody")]
    static class ItemBody
    {
        [ThreadStatic] private static Scores scratch;

        static void Postfix(TooltipTemplateItem __instance, BlueprintItem ___m_BlueprintItem, ref IEnumerable<ITooltipBrick> __result)
        {
            if (!HeroesEquipmentMod.Main.Enabled || data == null) return;
            var entity = __instance.m_Item;
            var bp = entity?.Blueprint ?? ___m_BlueprintItem;
            if (bp == null || !lookup.TryGetValue(bp.AssetGuid, out var item) || !HasPoints(item.p)) return;
            var u = entity?.Wielder?.Unit ?? entity?.HoldingSlot?.Owner?.Unit;
            bool backup = false;
            Scores work = null;
            try
            {
                if (u != null && entity != null)
                {
                    // Take ownership until Preview is fully rendered, including nested tooltips.
                    work = scratch ?? new Scores();
                    scratch = null;
                    backup = work.ReadGear(u, entity, null);
                }
                bool zh = LocalizationManager.CurrentPack?.Locale == Locale.zhCN;
                var bricks = new List<ITooltipBrick>(8) { new TooltipBrickSeparator(TooltipBrickElementType.Medium) };
                foreach (var line in Preview(item, backup ? null : work, backup, zh, ChainCasting.Enabled, null, u))
                    bricks.Add(new TooltipBrickText(line));
                __result = Append(__result, bricks);
            }
            finally
            {
                if (work != null && ChainCasting.Options.ReusePreviewScores) scratch = work;
            }
        }

        private static IEnumerable<ITooltipBrick> Append(IEnumerable<ITooltipBrick> original, List<ITooltipBrick> added)
        {
            foreach (var brick in original) yield return brick;
            for (int i = 0; i < added.Count; i++) yield return added[i];
        }
    }
}
