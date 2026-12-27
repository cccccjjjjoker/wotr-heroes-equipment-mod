using System;
using System.Collections.Generic;
using Kingmaker.UI.MVVM._VM.ActionBar;
using PriceKey = System.ValueTuple<object, object, Kingmaker.Blueprints.BlueprintGuid,
    Kingmaker.Blueprints.BlueprintGuid, int, Kingmaker.UnitLogic.Abilities.Metamagic, int>;
using System.Linq;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.UI.MVVM._VM.ServiceWindows.Spellbook.Metamagic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.FactLogic;
using UniRx;
using Book = Kingmaker.UnitLogic.Spellbook;

namespace HeroesEquipmentMod;

internal static class ResonanceMagic
{
    private const Metamagic Native = Metamagic.Empower | Metamagic.Extend | Metamagic.Maximize |
        Metamagic.Persistent | Metamagic.Quicken | Metamagic.Reach | Metamagic.Selective |
        Metamagic.Bolstered | Metamagic.Piercing | Metamagic.Intensified;

    internal static bool Top(int level, int maximum) => level > 0 && level == Math.Min(maximum, 10);
    internal static bool Fast(bool spontaneous, bool meta, bool baseFull) => spontaneous && meta && !baseFull;
    internal static int Discount(Metamagic m, int cost, bool preferred) =>
        cost > 0 && !preferred && (m & (Native | Metamagic.Heighten | Metamagic.CompletelyNormal)) == 0 ? cost - 1 : cost;
    internal static int FreePrice(int cost) => Math.Min(0, cost);
    internal static int FreeCost(RuleApplyMetamagic rule)
    {
        int expected = rule.Result.HeightenLevel;
        if (rule.AppliedMetamagics.Contains(Metamagic.CompletelyNormal)) expected -= 1;
        if (rule.BaseLevel + expected < 0) expected = -rule.BaseLevel;
        return expected;
    }

    internal static bool Free(Book book, int level)
    {
        if (book == null || !Top(level, book.MaxSpellLevel)) return false;
        var u = book.Owner.Unit;
        return Resonance.At(u,0,14) || Resonance.At(u,2,12) || Resonance.At(u,6,12) || Resonance.At(u,8,12);
    }

    [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.RequireFullRoundAction), MethodType.Getter)]
    private static class Spontaneous
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(AbilityData __instance, ref bool __result)
        {
            var a = __instance;
            if (!__result || !Main.Enabled || a.Blueprint.Type != AbilityType.Spell || a.SourceItem != null ||
                a.IsArcanist || !Fast(a.IsSpontaneous, a.MetamagicData?.NotEmpty == true, a.Blueprint.IsFullRoundAction)) return;
            if (Resonance.At(a.Caster.Unit,2,2) || Resonance.At(a.Caster.Unit,6,2)) __result = false;
        }
    }

    // The collector rejects level 10 before the mixer even computes its price.
    [HarmonyPatch(typeof(RuleCollectMetamagic), nameof(RuleCollectMetamagic.AddMetamagic))]
    private static class Collect
    {
        static void Postfix(RuleCollectMetamagic __instance, Feature __0, int ___m_SpellLevel)
        {
            var rule = __instance;
            if (!Main.Enabled || rule.Spell == null || !rule.KnownMetamagics.Contains(__0) ||
                rule.SpellMetamagics.Contains(__0) || ___m_SpellLevel < 0 || ___m_SpellLevel > 10) return;
            var m = __0.GetComponent<AddMetamagicFeat>().Metamagic;
            if (m == Metamagic.Heighten || (rule.Spell.AvailableMetamagic & m) != m) return;
            if (Free(rule.Spellbook, ___m_SpellLevel) || (___m_SpellLevel < 10 &&
                Resonance.At(rule.Initiator,0,10) && ___m_SpellLevel + m.DefaultCost() - 1 <= 10))
                rule.SpellMetamagics.Add(__0);
        }
    }

    [HarmonyPatch(typeof(SpellbookMetamagicSelectorVM), "GetCost")]
    private static class Price
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(IReactiveProperty<MetamagicBuilder> ___m_MetamagicBuilder, Metamagic __0, ref int __result)
        {
            var builder = ___m_MetamagicBuilder?.Value;
            if (!Main.Enabled || builder == null || __0 == Metamagic.Heighten) return;
            if (Free(builder.Spellbook,builder.BaseSpellLevel)) __result = FreePrice(__result);
            else if (Resonance.At(builder.Spellbook.Owner.Unit,0,10))
                __result = Discount(__0,__result,__result < __0.DefaultCost());
        }
    }

    [HarmonyPatch(typeof(RuleApplyMetamagic), nameof(RuleApplyMetamagic.OnTrigger))]
    private static class Cost
    {
        static bool Prefix(RuleApplyMetamagic __instance)
        {
            var rule = __instance;
            if (!Main.Enabled || !Free(rule.Spellbook,rule.BaseLevel)) return true;
            foreach (var m in rule.AppliedMetamagics) rule.Result.Add(m);
            rule.Result.HeightenLevel = rule.AppliedMetamagics.Contains(Metamagic.Heighten) ? rule.HeightenLevel : 0;
            rule.Result.SpellLevelCost = FreeCost(rule);
            return false;
        }

        [HarmonyPriority(Priority.Last)]
        static void Postfix(RuleApplyMetamagic __instance)
        {
            var r = __instance;
            if (!Main.Enabled) return;
            if (Free(r.Spellbook,r.BaseLevel))
            {
                r.Result.SpellLevelCost = FreeCost(r);
                return;
            }
            if (r.Result.SpellLevelCost <= 0 || !Resonance.At(r.Initiator,0,10)) return;
            // Use a ceiling so a reduction already applied by another handler is retained once.
            if (!r.AppliedMetamagics.Any(m => (m & (Native | Metamagic.Heighten | Metamagic.CompletelyNormal)) == 0)) return;
            int cap = r.Result.HeightenLevel;
            foreach (var m in r.AppliedMetamagics.Distinct())
            {
                if (m == Metamagic.Heighten) continue;
                int cost = m.DefaultCost();
                cap += (m & Native) != 0 ? Math.Max(0,cost-1) : Discount(m,cost,false);
            }
            r.Result.SpellLevelCost = Math.Max(r.Result.HeightenLevel, Math.Min(cap,r.Result.SpellLevelCost));
        }
    }

    private static string CustomKey(Book book, AbilityData a, int level) =>
        $"HeroesEquipmentMod.037.top.{book.Owner.Unit.UniqueId}.{book.Blueprint.AssetGuid}.{a.Blueprint.AssetGuid}.{level}.{(long)a.MetamagicData.MetamagicMask}";

    // Scope fallback checks to builds saved with our free metamagic.
    [HarmonyPatch(typeof(Book), nameof(Book.AddCustomSpell))]
    private static class RecordCustom
    {
        static void Postfix(Book __instance, AbilityData __0)
        {
            InvalidatePrices();
            if (!Main.Enabled || __0.MetamagicData is not { NotEmpty:true } meta ||
                __0.SpellLevelInSpellbook is not int level || Kingmaker.Game.Instance?.Player?.SettingsList is not { } settings) return;
            var key = CustomKey(__instance,__0,level);
            if (meta.SpellLevelCost == 0 && Free(__instance,level)) settings[key] = true;
            else settings.Remove(key);
        }
    }

    [HarmonyPatch(typeof(Book), nameof(Book.RemoveCustomSpell))]
    private static class ForgetCustom
    {
        static void Postfix() => InvalidatePrices();
    }

    // Only the action bar's periodic redraw can reuse a quote. A click, command or rule
    // outside this scope always recalculates, even within the same frame.
    [ThreadStatic] static int redraw;
    [ThreadStatic] internal static int Executing;

    [HarmonyPatch(typeof(ActionBarVM), "OnLateUpdateHandler")]
    private static class RefreshBar
    {
        static void Prefix(out int __state) { __state = redraw; redraw++; }
        static void Finalizer(int __state) => redraw = __state;
    }

    internal sealed class PriceCache
    {
        readonly Dictionary<PriceKey, (int Stamp, int Cost)> entries = new();
        internal void Clear() => entries.Clear();

        internal bool TryRead(PriceKey key, bool free, bool ui, int now, out int cost)
        {
            cost = 0;
            if (free)
            {
                entries.Remove(key);
                return true;
            }
            if (!ui || !entries.TryGetValue(key, out var quote) ||
                unchecked((uint)(now - quote.Stamp)) >= 500u) return false;
            cost = quote.Cost;
            return true;
        }

        internal void Store(PriceKey key, int now, int cost)
        {
            if (entries.Count >= 128) entries.Clear();
            entries[key] = (now, cost);
        }
    }

    static readonly PriceCache prices = new();
    internal static void InvalidatePrices() => prices.Clear();

    static bool HasCustom(Book book, AbilityData a, int level, Metamagic mask)
    {
        foreach (var x in book.GetCustomSpells(level))
            if (x.Blueprint == a.Blueprint && x.MetamagicData?.MetamagicMask == mask) return true;
        return false;
    }

    // Retain saved custom entries and their slot indices. Revalidate zero-cost
    // versions when their top-level entitlement is gone, including after reload.
    [HarmonyPatch(typeof(AbilityData), nameof(AbilityData.IsAvailableForCast), MethodType.Getter)]
    private static class Revalidate
    {
        [ThreadStatic] private static bool checking;
        static void Postfix(AbilityData __instance, ref bool __result)
        {
            var a = __instance;
            if (CastDiagnostics.Enabled && !checking) CastDiagnostics.Before(a, __result);
            if (!__result || checking || !Main.Enabled || a.MetamagicData is not { NotEmpty:true, SpellLevelCost:0 } meta ||
                a.Spellbook is not { } book || a.IsChildSpell || a.SourceItem != null ||
                a.SpellLevelInSpellbook is not int level || !a.Caster.Unit.IsPlayerFaction) return;

            PriceKey key = (book.Owner.Unit, book, book.Blueprint.AssetGuid, a.Blueprint.AssetGuid,
                level, meta.MetamagicMask, meta.HeightenLevel);
            bool ui = redraw > 0 && Executing == 0;
            bool free = Free(book, level);
            int now = ui ? Environment.TickCount : 0;
            if (prices.TryRead(key, free, ui, now, out var cost))
            {
                if (free) return;
                if (CastDiagnostics.Enabled) CastDiagnostics.Quote(a, cost);
                if (cost > 0) __result = false;
                return;
            }
            if (Kingmaker.Game.Instance?.Player?.SettingsList?.ContainsKey(CustomKey(book,a,level)) != true ||
                !HasCustom(book, a, level, meta.MetamagicMask)) return;
            checking = true;
            try
            {
                var list = new List<Metamagic>();
                var mask = meta.MetamagicMask;
                while (mask != 0)
                {
                    var next = mask & unchecked(mask - 1);
                    list.Add(mask ^ next);
                    mask = next;
                }
                cost = Rulebook.Trigger(new RuleApplyMetamagic(book,a.Blueprint,list,level,meta.HeightenLevel)).Result.SpellLevelCost;
                if (ui) prices.Store(key, now, cost);
                if (CastDiagnostics.Enabled) CastDiagnostics.Quote(a, cost);
                if (cost > 0) __result = false;
            }
            finally { checking = false; }
        }
    }
}

