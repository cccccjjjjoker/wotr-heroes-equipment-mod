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
    internal sealed class Item { public string id, name; public bool weapon, universal, divineWeaponOnly; public int core; public int[] p; }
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
    // Each owner reuses its own scratch space. Only the final score can escape to a caller.
    internal sealed class Scores
    {
        private readonly HashSet<BlueprintGuid> ids = new();
        private readonly int[] weapon = new int[10], link = new int[10];
        internal readonly int[] Points = new int[10];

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
            if (!backup) Calculate(ids, Divine(unit));
            return backup;
        }

        internal int[] Calculate(HashSet<BlueprintGuid> equipped, bool divine = false)
        {
            Array.Clear(Points, 0, 10);
            Array.Clear(weapon, 0, 10);
            Array.Clear(link, 0, 10);
            int unlocked = 0, universal = 0;
            foreach (var g in equipped)
            {
                if (!lookup.TryGetValue(g, out var item)) continue;
                if (item.universal) { universal++; continue; }
                if (item.core >= 0 && item.p[item.core] > 0) unlocked |= 1 << item.core;
                for (int s = 0; s < 10; s++)
                {
                    if (s == 8 && item.divineWeaponOnly && !divine) continue;
                    int p = item.p[s];
                    if (item.weapon) weapon[s] = Math.Max(weapon[s], p);
                    else if (item.core == s) Points[s] += p;
                    else link[s] += p;
                }
            }
            for (int s = 0; s < 10; s++)
                Points[s] = (unlocked & (1 << s)) == 0 ? 0 : Points[s] + weapon[s] + Math.Min(3, link[s]) + universal;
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
    internal static bool HasPoints(int[] points, int except = -1)
    {
        for (int i = 0; i < points.Length; i++)
            if (i != except && points[i] > 0) return true;
        return false;
    }

    internal static IEnumerable<string> Preview(Item item, int[] scores, bool backup, bool zh,
        bool chain, Func<Tier, bool> active, UnitEntityData wearer = null)
    {
        string L(string cn, string en) => zh ? cn : en;
        bool worn = scores != null && !backup;
        if (item.universal && (!worn || !HasPoints(scores)))
        {
            yield return "<b><color=#5C2A14>" + L("【通用共鸣】", "[Resonance]") +
                "</color></b>  <color=#6B4E2E>" + L("全系通用 +1 点", "Universal +1 pt") + "</color>";
            yield return worn ? L("尚未装备任何共鸣系的核心部件。", "No core item equipped.")
                : L("置于快捷栏时，为每个已激活的共鸣系额外提供 1 点共鸣。", "Place in a quick slot to add 1 point to each active set.");
            yield break;
        }
        for (int s = 0; s < item.p.Length; s++)
        {
            int points = item.p[s];
            if (points == 0 || (item.universal && scores[s] <= 0)) continue;
            string label = item.universal ? L("全系通用", "Universal") :
                item.weapon ? L("共鸣武器（同系取高）", "Weapon (highest counts)") :
                item.core == s ? L("核心部件", "Core") : L("跨系联动", "Linked");
            if (s == 8 && item.divineWeaponOnly)
                label += L("（仅限拥有神术法术书者）", " (requires a divine spellbook)");
            string heading = L($"【套装共鸣 · {data.sets[s]}】", $"[Resonance · {data.setsEn[s]}]");
            string header = $"<b><color=#5C2A14>{heading}</color></b>  <color=#6B4E2E>{label} +{points}" +
                L(" 点", points == 1 ? " pt" : " pts") + "</color>";
            if (backup)
                header += "\n<color=#7A7168>" + L("位于备用武器栏（当前未计分）", "Inactive weapon set (not counted)") + "</color>";
            else if (worn)
            {
                int max = bySet[s][bySet[s].Length - 1].need;
                header += "  <b><color=#1F5E2C>" + L($"当前 {scores[s]} / {max} 点", $"{scores[s]} / {max} pts") + "</color></b>";
            }
            yield return header;
            foreach (var tier in bySet[s])
            {
                string name = L($"[{tier.need} 点] {tier.title}", $"[{tier.need} pts] {tier.titleEn}");
                string body = L("：", ": ") + Description(tier, zh, chain);
                yield return worn && (active != null ? active(tier) : Live(wearer, tier.guid))
                    ? $"<color=#1F5E2C><b>◆ {name}</b></color><color=#26211C>{body}</color>"
                    : $"<color=#7A7168>◇ {name}{body}</color>";
            }
        }
        if (!worn || item.core < 0 || HasPoints(item.p, item.core))
            yield return "<size=85%><color=#7A7168>" +
                L("每系需至少 1 件核心部件。共鸣武器同系取最高值，跨系联动合计至多 +3 点。",
                  "Requires a core item. Only the highest weapon bonus counts. Linked items grant up to +3 pts per set.") +
                "</color></size>";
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
                foreach (var line in Preview(item, backup ? null : work?.Points, backup, zh, ChainCasting.Enabled, null, u))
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
