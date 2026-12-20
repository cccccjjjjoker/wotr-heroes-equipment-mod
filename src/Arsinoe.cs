using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.AreaLogic.Etudes;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items;
using Kingmaker.Blueprints.Loot;
using Kingmaker.Designers.EventConditionActionSystem.Actions;
using Kingmaker.Items;
using Kingmaker.UnitLogic.Parts;
using UnityEngine;

namespace HeroesEquipmentMod;

[HarmonyPatch(typeof(AddItemsToCollection), nameof(AddItemsToCollection.RunAction))]
internal static class Arsinoe
{
    private const string Target = "cdd7aa16e900b9146bc6963ca53b8e71";
    private const string Key = "HeroesEquipmentMod.035." + Target;
    private const int Done = 0xffff;
    // Index is the bit in Player.SettingsList. Never reorder or extend this batch.
    private static readonly string[] Batch = {
        "083fbef5375252309ee237ee926fe083", // 阿尔卡斯披风
        "19dcddca213c5f4c90fad8e205561eed", // 先知圣典护腕
        "1ccc97d0f67452dabc42b4a5dfd885bf", // 先知谦卑冠巾
        "27b757d7731f54c5af1e31636a93b757", // 先知护肩披风
        "28ae3c50705d5be887f6752e1d794740", // 马拉萨披风
        "28f6d4a706805f63892ef38ec9e09b31", // 先知法袍
        "29cc668766aa56ea8d95feb49127ec75", // 萨-伊苏斯法杖
        "34eff5e894cd5098baf291935ffa8793", // 德鲁伊星语手环
        "71250f5ba69a50e9b5d7f7512bccd7ec", // 丰饶之角
        "a71b9195f671545ba496f0d664d04900", // 伊拉斯披风
        "dbdd3573e6a351ad924fea6584a48ce4", // 焰金护盾
        "def27ae9de0d574cbe4d9292df4590cc", // 天使之音
        "dff01227759a5c5cba5a9e10d0802012", // 杉提瑞月盘
        "e4cb7420441d5bf2981a5abff5f04981", // 骑士荣耀长枪
        "f5ce666f65005bf889122a8838ff44b9", // 布里希加琥珀
        "fe39ae9f8b705e29802725637e01539e", // 审判之剑
    };
    private static readonly System.Reflection.FieldInfo Persistent = AccessTools.Field(typeof(SharedVendorTables), "m_PersistentTables");
    private static readonly System.Reflection.FieldInfo Live = AccessTools.Field(typeof(SharedVendorTables), "m_Dictionary");
    private static readonly System.Reflection.MethodInfo State = AccessTools.Method(typeof(EtudesSystem), "GetSavedState");
    private static WeakReference<Player> ready;
    private static int preview;
    private static string message;
    private static bool busy;

    internal static void Reset() { ready = null; preview = 0; message = null; }

    private static int Read(Player player)
    {
        if (!player.SettingsList.TryGetValue(Key, out var value)) return 0;
        if (int.TryParse(value?.ToString(), out int mask) && mask >= 0 && mask <= Done) return mask;
        throw new InvalidOperationException("Invalid Arsinoe migration record");
    }

    internal static void Loaded(Player player)
    {
        ready = new WeakReference<Player>(player);
        Run(player, false, false);
    }

    // An observed vanilla merge is proof of delivery. Never rerun the action.
    private static void Postfix(AddItemsToCollection __instance)
    {
        if (!Main.Enabled || __instance.name != "$AddItemsToCollection$bd6643f9-4457-466a-8ef7-760ca3e0faf7" ||
            !__instance.UseBlueprintUnitLoot || __instance.BlueprintLoot?.AssetGuid.ToString() != "d33d4c7396fc1d74c9569bc38e887e86") return;
        Run(Game.Instance?.Player, false, false, true);
    }

    internal static void Draw(bool zh)
    {
        if (!Main.Enabled || ready == null || !ready.TryGetTarget(out var player) || player != Game.Instance?.Player) return;
        GUILayout.Space(10);
        GUILayout.Label(zh ? "第三章 · 阿尔西诺伊旧档补货" : "Act III · Arsinoe stock migration");
        if (player.IsInCombat) return;
        if (GUILayout.Button(zh ? "预览缺失商品" : "Preview missing items")) Run(player, zh, true);
        if (message != null) GUILayout.Label(message);
        if (preview == 0) return;
        GUILayout.Label(zh ? "无法辨别曾丢弃的装备。确认后按原价上架，正常存档后生效记录将保留。" :
            "Discarded items cannot be distinguished. Restock at normal prices and save the game to keep this record.");
        if (GUILayout.Button(zh ? "确认补货一次" : "Confirm one-time restock")) Run(player, zh, true, false, preview);
        if (GUILayout.Button(zh ? "取消" : "Cancel")) { preview = 0; message = null; }
    }

    internal static int Missing(int processed, int found) => Done & ~(processed | found);

    private static void Run(Player p, bool zh, bool show, bool merging = false, int confirm = 0)
    {
        if (busy || p == null) return;
        busy = true;
        try
        {
            preview = 0;
            message = show ? (zh ? "第三章尚未合并，或库存未就绪。" : "Merge or inventory not ready.") : null;
            int processed = Read(p);
            if (processed == Done) { if (show) message = zh ? "本存档已处理。" : "Already processed in this save."; return; }
            var etude = ResourcesLibrary.TryGetBlueprint<BlueprintEtude>(BlueprintGuid.Parse("1631ba4612d84b7fb13ff37adc5dfba3"));
            if (!merging && (etude == null || State.Invoke(p.EtudesSystem, new object[]{etude}).ToString() is not ("Started" or "Completed"))) return;
            var tables = p.SharedVendorTables;
            var target = ResourcesLibrary.TryGetBlueprint<BlueprintSharedVendorTable>(BlueprintGuid.Parse(Target));
            if (target == null || p.Inventory == null || p.SharedStash == null || tables == null) return;
            var live = (Dictionary<BlueprintSharedVendorTable, ItemsCollection>)Live.GetValue(tables);
            bool persisted = false;
            var seen = new HashSet<BlueprintGuid>();
            void Collect(ItemsCollection collection)
            {
                if (collection != null) foreach (var item in collection.Items)
                    if (item?.Blueprint != null && item.Count > 0) seen.Add(item.Blueprint.AssetGuid);
            }
            foreach (var row in (IEnumerable)Persistent.GetValue(tables))
            {
                var type = row.GetType();
                var bp = (BlueprintSharedVendorTable)type.GetField("Table").GetValue(row);
                if (bp == target) persisted = true;
                if (bp != null && live.TryGetValue(bp, out var inventory)) Collect(inventory);
                else foreach (var entry in (List<LootEntry>)type.GetField("Entries").GetValue(row))
                    if (entry.Item != null && entry.Count > 0) seen.Add(entry.Item.AssetGuid);
                // A known fixed stock entry is evidence of previous provisioning even if sold.
                if (type.GetField("KnownItems").GetValue(row) is Dictionary<BlueprintItem,int> known)
                    foreach (var pair in known) if (pair.Value > 0 && pair.Key != null) seen.Add(pair.Key.AssetGuid);
            }
            if (!persisted) return;
            Collect(p.Inventory); Collect(p.SharedStash); Collect(p.SecondSharedStash); Collect(p.ThirdSharedStash);
            foreach (var unit in p.AllCharacters)
            {
                if (unit?.Body == null) continue;
                Collect(unit.Inventory);
                foreach (var slot in unit.Body.EquipmentSlots)
                    if (slot.MaybeItem?.Blueprint != null) seen.Add(slot.MaybeItem.Blueprint.AssetGuid);
                foreach (var set in unit.Body.HandsEquipmentSets)
                {
                    if (set?.PrimaryHand?.MaybeItem != null) seen.Add(set.PrimaryHand.MaybeItem.Blueprint.AssetGuid);
                    if (set?.SecondaryHand?.MaybeItem != null) seen.Add(set.SecondaryHand.MaybeItem.Blueprint.AssetGuid);
                }
            }
            var items = Batch.Select(id => ResourcesLibrary.TryGetBlueprint<BlueprintItem>(BlueprintGuid.Parse(id))).ToArray();
            if (items.Any(i => i == null)) return;
            int found = 0;
            for (int i = 0; i < items.Length; i++) if (seen.Contains(items[i].AssetGuid)) found |= 1 << i;
            int missing = Missing(processed, found);
            if (missing == 0)
            {
                p.SettingsList[Key] = Done;
                if (show) message = zh ? "该批商品均已覆盖。" : "All items accounted for.";
                Main.ModEntry.Logger.Log("Arsinoe 035: added=0 skipped=16 (already supplied) failed=0");
                return;
            }
            if (!show) return;
            if (confirm != missing)
            {
                preview = missing;
                var list = items.Where((_, i) => (missing & (1 << i)) != 0).Select(i => i.Name).ToArray();
                message = (zh ? $"缺失 {list.Length} 件\n" : $"Missing {list.Length}\n") + string.Join(" · ", list);
                return;
            }
            // GetTable can create an empty table if called before persistence. Only materialize a verified row.
            var stock = tables.GetTable(target);
            if (stock == null || !stock.IsVendorTable) return;
            int added = 0, failed = 0;
            p.SettingsList[Key] = processed |= found;
            for (int i = 0; i < items.Length; i++)
            {
                if ((missing & (1 << i)) == 0) continue;
                try
                {
                    if (!stock.Contains(items[i]))
                    {
                        stock.Add(items[i], 1, item => item.Identify());
                        if (!stock.Contains(items[i])) throw new InvalidOperationException("item not in stock");
                        added++;
                    }
                    p.SettingsList[Key] = processed |= 1 << i;
                }
                catch (Exception ex) { failed++; Main.ModEntry.Logger.Warning($"Arsinoe {Batch[i]}: {ex.Message}"); }
            }
            int skipped = items.Length - added - failed;
            message = zh ? $"已补货 {added} 件，跳过 {skipped} 件，失败 {failed} 件。" : $"Added {added}, skipped {skipped}, failed {failed}.";
            Main.ModEntry.Logger.Log($"Arsinoe 035: added={added} skipped={skipped} (present or processed) failed={failed}");
        }
        catch (Exception ex)
        {
            Main.ModEntry.Logger.Warning("Arsinoe migration deferred: " + ex);
            if (show) message = zh ? "补货未完成，请查看 UMM 日志。" : "Migration deferred. See UMM log.";
        }
        finally { busy = false; }
    }
}
