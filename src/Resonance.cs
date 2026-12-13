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
using System.Text;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UI.MVVM._VM.Tooltip.Templates;
using Kingmaker.UI.MVVM._VM.Tooltip.Bricks;
using Owlcat.Runtime.UI.Tooltips;
using Newtonsoft.Json;
using System.Linq;

internal static class Resonance
{
    internal sealed class Item { public string id, name; public bool weapon, universal; public int core; public int[] p; }
    internal sealed class Tier { public string id, title, desc, titleEn, descEn, baseZh, baseEn; public int s, need; public BlueprintGuid guid; }
    sealed class Config { public string[] sets, setsEn, legacy; public Item[] items; public Tier[] tiers; }
    static Config data;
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
    internal static readonly HashSet<BlueprintGuid> BaseFacts = new();

    internal static void Load(string root)
    {
        data = JsonConvert.DeserializeObject<Config>(File.ReadAllText(Path.Combine(root, "data", "resonance.json")));
        // Keep the compiled combat hooks synchronized with the table, even if the JSON is reordered.
        data.tiers = data.tiers.OrderBy(t => t.s).ThenBy(t => t.need).ToArray();
        if (data.tiers.Length != 32 || data.items.Length != 86 || data.items.Any(x => x.p.Length != 7))
            throw new InvalidDataException("Incomplete resonance data");
        chainTier = Tiers.Single(t => t.s == 0 && t.need == 8 && t.id == ChainCasting.TierId);
        BaseFacts.Clear();
        lookup = data.items.ToDictionary(i => BlueprintGuid.Parse(i.id));
        foreach (var id in data.legacy) BaseFacts.Add(BlueprintGuid.Parse(id));
        foreach (var t in Tiers) { t.guid = BlueprintGuid.Parse(t.id); if (t.s < 2) BaseFacts.Add(t.guid); }
    }
    internal static int[] Count(HashSet<BlueprintGuid> equipped)
    {
        var result = new int[7]; var weapon = new int[7]; var link = new int[7]; int unlocked = 0, universal = 0;
        foreach (var g in equipped)
        {
            if (!lookup.TryGetValue(g, out var item)) continue;
            if (item.universal) { universal = 1; continue; }
            if (item.core >= 0 && item.p[item.core] > 0) unlocked |= 1 << item.core;
            for (int s = 0; s < 7; s++)
            {
                int p = item.p[s]; if (item.weapon) weapon[s] = Math.Max(weapon[s], p);
                else if (item.core == s) result[s] += p;
                else link[s] += p;
            }
        }
        for (int s = 0; s < 7; s++) result[s] = (unlocked & (1 << s)) == 0 ? 0 : result[s] + weapon[s] + Math.Min(2, link[s]) + universal;
        return result;
    }
    internal static HashSet<BlueprintGuid> Gear(UnitEntityData unit)
    {
        var ids = new HashSet<BlueprintGuid>();
        for (int i = 0; i < 20; i++) { var b = EquipmentRoster.GetBodySlotItem(unit.Body, i)?.Blueprint; if (b != null) ids.Add(b.AssetGuid); }
        return ids;
    }
    internal static bool Live(UnitEntityData u, BlueprintGuid id)
    {
        var bp = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(id); var f = bp == null ? null : u.Descriptor.GetFact(bp);
        return f != null && f.IsActive && !f.IsDisposed;
    }
    internal static bool Has(UnitEntityData u, int tier) => u != null && u.IsPlayerFaction && Live(u, Tiers[tier].guid);
    [HarmonyPatch(typeof(TooltipTemplateItem), "GetBody")]
    static class ItemBody
    {
        static void Postfix(TooltipTemplateItem __instance, BlueprintItem ___m_BlueprintItem, ref IEnumerable<ITooltipBrick> __result)
        {
            if (!HeroesEquipmentMod.Main.Enabled || data == null) return;
            var entity = __instance.m_Item; var bp = entity?.Blueprint ?? ___m_BlueprintItem;
            if (bp == null || !lookup.TryGetValue(bp.AssetGuid, out var item)) return;
            var u = entity?.Wielder?.Unit ?? entity?.HoldingSlot?.Owner?.Unit;
            var gear = u == null ? null : Gear(u);
            var score = gear == null ? null : Count(gear);
            bool zh = LocalizationManager.CurrentPack?.Locale == Locale.zhCN;
            var text = new StringBuilder();
            for (int s = 0; s < 7; s++)
            {
                if (item.p[s] == 0) continue;
                var role = item.core == s ? (zh ? "（正式）" : " (core)") :
                    item.weapon ? (zh ? "（武器取高）" : " (highest weapon)") :
                    item.universal ? (zh ? "（通用）" : " (universal)") : (zh ? "（联动）" : " (linked)");
                text.Append("\n").Append(zh ? data.sets[s] : data.setsEn[s]).Append("  +").Append(item.p[s]).Append(role);
                if (score == null) continue;
                text.Append("   ").Append(score[s]).Append(zh ? " 点" : " pts");
                int next = 0;
                bool any = false;
                foreach (var t in Tiers)
                {
                    if (t.s != s) continue;
                    if (Live(u, t.guid))
                    {
                        text.Append("\n◆ ").Append(zh ? t.title : t.titleEn).Append("  ")
                            .Append(Description(t, zh, ChainCasting.Enabled));
                        any = true;
                    }
                    else if (next == 0 && t.need > score[s]) next = t.need;
                }
                if (!any) text.Append(zh ? "  未激活" : "  Inactive");
                if (next > 0)
                    text.Append(zh ? $"\n下一档还需 {next - score[s]} 点" : $"\nPoints to next tier: {next - score[s]}");
            }
            if (text.Length == 0) return;
            text.Insert(0, score == null ? (zh ? "共鸣归属 · 装备后查看已激活效果" : "Resonance · Equip to see active effects") :
                gear.Contains(bp.AssetGuid) ? (zh ? "当前穿戴者的共鸣" : "Wearer’s resonance") :
                (zh ? "备用装备 · 不计入当前共鸣" : "Inactive weapon set · No points contributed"));
            if (score == null || item.core < 0)
                text.Append(zh ? "\n每系须有正式成员。联动合计最多2点。" : "\nEach set needs a core item. Linked items grant up to 2 points per set.");
            __result = __result.Concat(new ITooltipBrick[] { new TooltipBrickText(text.ToString()) });
        }
    }
}
