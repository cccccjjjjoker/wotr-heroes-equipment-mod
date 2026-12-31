using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Items;
using UnityEngine;

namespace HeroesEquipmentMod;

internal static class CodexPanel
{
    internal const int All = -1, Universal = 10, Utility = 11;
    private static readonly string[] Chapters = { "序章", "第一章", "第二章", "第三章", "第四章" };
    private static readonly string[] ChaptersEn = { "Prologue", "Act I", "Act II", "Act III", "Act IV" };

    internal sealed class Row
    {
        internal BlueprintGuid Id;
        internal Resonance.Item Member;
        internal int Chapter;
        internal string Name, Slot, Source, Role;

        internal bool Matches(int set, int chapter, string query)
        {
            if (chapter >= 0 && chapter != Chapter) return false;
            if (set == Universal && !Member.universal || set == Utility && Resonance.HasPoints(Member.p) ||
                set >= 0 && set < Universal && Member.p[set] == 0) return false;
            bool Contains(string text) => text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            return query.Length == 0 || Contains(Name) || Contains(Slot) || Contains(Source) || Contains(Role);
        }
    }

    private static readonly Dictionary<string, (int act, string zh, string en)> Merchants = new()
    {
        ["PrologueVendor"] = (0, "黛拉", "Dyra"),
        ["C1Barkeep"] = (1, "格米尔", "Gemyl Hawkes"),
        ["C1Jorum"] = (1, "乔兰", "Joran Vhane"),
        ["C2Scroll"] = (2, "拉西姆斯", "Rathimus"),
        ["C2Wilcer"] = (2, "怀尔瑟", "Wilcer Garms"),
        ["C3Arsinoe"] = (3, "阿尔西诺伊", "Arsinoe"),
        ["C3Exotic"] = (3, "异种武器商", "Exotic Weapons Provider"),
        ["C4Innkeeper"] = (4, "厄运酒馆 · 卜戛兹", "Bad Luck Tavern · Bhurgaz"),
        ["C4Storyteller"] = (4, "说书人", "Storyteller")
    };
    private static readonly Dictionary<string, (string zh, string en)> Slots = new()
    {
        ["weapon"] = ("武器", "Weapon"), ["shield"] = ("盾牌", "Shield"), ["armor"] = ("护甲", "Armor"),
        ["neck"] = ("项链", "Neck"), ["shoulders"] = ("披风", "Cloak"), ["glasses"] = ("眼部", "Eyes"),
        ["head"] = ("头部", "Head"), ["feet"] = ("靴子", "Feet"), ["gloves"] = ("手套", "Gloves"),
        ["wrist"] = ("护腕", "Wrists"), ["ring"] = ("戒指", "Ring"), ["shirt"] = ("衬衫", "Shirt"),
        ["belt"] = ("腰带", "Belt"), ["usable"] = ("快捷栏", "Quick slot")
    };

    private static readonly List<Row> Chinese = new(), English = new();
    private static readonly Dictionary<BlueprintGuid, string> held = new();
    private static readonly HashSet<BlueprintGuid> backup = new();
    private static readonly Resonance.Scores scores = new();
    private static readonly List<string> progress = new();
    private static bool dirty;
    private static WeakReference<Player> loaded;
    private static bool open, sampled, language, chain;
    private static int selected = All, chapter = All;
    private static string query = "";
    private static string closedZh, closedEn, openZh, openEn;
    private static string[] tabs, chapters, headings, tiers;
    private static Row[] visible;
    private static Vector2 scroll, tierScroll;
    private static GUIStyle tabStyle;

    internal static void Init(ModData main)
    {
        Chinese.Clear();
        English.Clear();
        foreach (var vendor in main.Vendors)
        {
            var item = main.ItemsByGuid[vendor.ItemGuid];
            Add(item.ItemGuid, item.Cn, item.En, item.Slot, vendor.Table);
        }
        closedZh = $"▶ 展开英雄无敌共鸣图鉴与装备出处（{Chinese.Count} 件）";
        closedEn = $"▶ Resonance and equipment sources ({English.Count})";
        openZh = "▼ 收起英雄无敌共鸣图鉴与装备出处";
        openEn = "▼ Collapse resonance and equipment sources";
    }

    private static void Add(BlueprintGuid id, string cn, string en, string slot, string table)
    {
        var item = Resonance.Membership(id);
        var shop = Merchants[table];
        var position = Slots[slot];
        Row Make(bool zh)
        {
            var roles = new List<string>();
            var sets = Resonance.SetNames(zh);
            if (item.universal) roles.Add((zh ? "全系通用 +" : "Universal +") + item.p[0]);
            else for (int s = 0; s < sets.Length; s++)
            {
                if (item.p[s] <= 0) continue;
                string role = Resonance.Role(item, s, zh);
                roles.Add($"{sets[s]} · {role} +{item.p[s]}");
            }
            return new Row {
                Id = id, Member = item, Chapter = shop.act, Name = zh ? cn : en, Slot = zh ? position.zh : position.en,
                Source = (zh ? Chapters[shop.act] : ChaptersEn[shop.act]) + " · " + (zh ? shop.zh : shop.en),
                Role = roles.Count == 0 ? (zh ? "实用散件" : "Utility") : string.Join("\n", roles)
            };
        }
        Chinese.Add(Make(true));
        English.Add(Make(false));
    }

    internal static Row[] Filter(bool zh, int set, int act, string text) =>
        (zh ? Chinese : English).Where(r => r.Matches(set, act, text)).OrderBy(r => r.Chapter).ThenBy(r => r.Source).ToArray();

    internal static void Reset()
    {
        loaded = null;
        sampled = open = false;
        held.Clear();
        backup.Clear();
        progress.Clear();
    }

    internal static void GearChanged()
    {
        if (open) dirty = true;
    }

    internal static void Loaded(Player player)
    {
        Reset();
        loaded = new WeakReference<Player>(player);
    }

    private static void Sample()
    {
        held.Clear();
        backup.Clear();
        progress.Clear();
        dirty = sampled = false;
        if (loaded == null || !loaded.TryGetTarget(out var player) || player != Game.Instance?.Player || player.Inventory == null || player.MainCharacter.Value == null) return;
        void Store(ItemsCollection inventory)
        {
            if (inventory == null) return;
            foreach (var item in inventory.Items)
                if (item?.Blueprint != null && item.Count > 0 && !held.ContainsKey(item.Blueprint.AssetGuid))
                    held.Add(item.Blueprint.AssetGuid, null);
        }
        Store(player.Inventory);
        Store(player.SharedStash);
        Store(player.SecondSharedStash);
        Store(player.ThirdSharedStash);
        foreach (var unit in player.AllCharacters)
        {
            if (unit?.Body == null) continue;
            Store(unit.Inventory);
            if (selected >= 0 && selected < Universal)
            {
                scores.ReadGear(unit, null, null);
                if (scores.Points[selected] > 0 || unit.IsMainCharacter || player.Party.Contains(unit))
                    progress.Add(unit.CharacterName + " · " + Resonance.Progress(scores, selected, language));
            }
            void Equip(ItemEntity item, bool inactive)
            {
                if (item?.Blueprint == null) return;
                var id = item.Blueprint.AssetGuid;
                if (inactive)
                {
                    if (held.TryGetValue(id, out var owner) && owner != null) return;
                    backup.Add(id);
                }
                else backup.Remove(id);
                held[id] = unit.CharacterName;
            }
            for (int i = 0; i < 20; i++) Equip(EquipmentRoster.GetBodySlotItem(unit.Body, i), false);
            foreach (var set in unit.Body.HandsEquipmentSets)
            {
                Equip(set?.PrimaryHand?.MaybeItem, true);
                Equip(set?.SecondaryHand?.MaybeItem, true);
            }
        }
        sampled = true;
    }

    internal static string Status(BlueprintGuid id, bool zh, out Color color)
    {
        color = new Color(.74f, .74f, .74f);
        if (!sampled) return "—";
        if (!held.TryGetValue(id, out var name)) return zh ? "未获取" : "Not owned";
        if (name == null)
        {
            color = new Color(.48f, .79f, 1f);
            return zh ? "背包或仓库" : "Inventory or stash";
        }
        if (backup.Contains(id)) return (zh ? "备用武器栏 · " : "Inactive set · ") + name;
        color = new Color(.48f, .92f, .56f);
        return (zh ? "已穿戴 · " : "Equipped · ") + name;
    }

    private static void Refresh(bool zh)
    {
        language = zh;
        chain = ChainCasting.Enabled;
        tabs = new[] { zh ? "全部" : "All" }.Concat(Resonance.SetNames(zh))
            .Concat(zh ? new[]{"全系通用","实用散件"} : new[]{"Universal","Utility"}).ToArray();
        chapters = new[] { zh ? "全部章节" : "All acts" }.Concat(zh ? Chapters : ChaptersEn).ToArray();
        headings = zh ? new[]{"装备名","槽位","共鸣归属与点数","章节与商人","持有状态"} :
            new[]{"Item","Slot","Resonance","Source","Ownership"};
        tiers = selected >= 0 && selected < Universal ? Resonance.SetTiers(selected).Select(t =>
            $"[{t.need}{(zh ? " 点" : " pts")}] {(zh ? t.title : t.titleEn)} · {Resonance.Description(t, zh, chain)}").ToArray() : Array.Empty<string>();
        visible = Filter(zh, selected, chapter, query.Trim());
        scroll = tierScroll = Vector2.zero;
    }

    internal static void Draw(bool zh)
    {
        if (GUILayout.Button(zh ? (open ? openZh : closedZh) : (open ? openEn : closedEn)))
        {
            open = !open;
            if (open) { Refresh(zh); dirty = true; }
        }
        if (!open) return;
        if (language != zh || chain != ChainCasting.Enabled) { Refresh(zh); dirty = true; }
        int set = GUILayout.SelectionGrid(selected + 1, tabs, 4, tabStyle ??= new GUIStyle(GUI.skin.button) { wordWrap = true, fixedHeight = 0 }) - 1;
        GUILayout.BeginHorizontal();
        GUILayout.Label(zh ? "关键字" : "Search", GUILayout.ExpandWidth(false));
        string text = GUILayout.TextField(query, 48, GUILayout.MinWidth(120));
        if (GUILayout.Button(zh ? "清空" : "Clear", GUILayout.ExpandWidth(false))) text = "";
        bool refresh = GUILayout.Button(zh ? "刷新持有状态" : "Refresh ownership", GUILayout.ExpandWidth(false));
        GUILayout.EndHorizontal();
        int act = GUILayout.Toolbar(chapter + 1, chapters) - 1;
        bool changed = set != selected || act != chapter;
        if (changed || text != query)
        {
            selected = set;
            chapter = act;
            query = text;
            Refresh(zh);
        }
        if (dirty || changed || refresh) Sample();
        GUILayout.Label(Resonance.Rules(zh));
        if (tiers.Length > 0)
        {
            tierScroll = GUILayout.BeginScrollView(tierScroll, GUILayout.Height(150));
            GUILayout.Label(Resonance.Progress(null, selected, zh));
            foreach (string line in progress) GUILayout.Label(line);
            foreach (string tier in tiers) GUILayout.Label(tier);
            GUILayout.EndScrollView();
        }
        GUILayout.Label(zh ? $"共 {visible.Length} 件" : $"{visible.Length} items");
        void Line(string name, string slot, string role, string shop, string status, Color color)
        {
            GUILayout.BeginHorizontal("box");
            GUILayout.Label(name, GUILayout.Width(154));
            GUILayout.Label(slot, GUILayout.Width(82));
            GUILayout.Label(role, GUILayout.Width(230));
            GUILayout.Label(shop, GUILayout.Width(168));
            var previous = GUI.contentColor;
            GUI.contentColor = color;
            GUILayout.Label(status, GUILayout.MinWidth(150));
            GUI.contentColor = previous;
            GUILayout.EndHorizontal();
        }
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(320));
        Line(headings[0], headings[1], headings[2], headings[3], headings[4], GUI.contentColor);
        foreach (var row in visible)
        {
            var status = Status(row.Id, zh, out var color);
            Line(row.Name, row.Slot, row.Role, row.Source, status, color);
        }
        GUILayout.EndScrollView();
    }
}
