using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HeroesEquipmentMod;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Stats;
using Kingmaker.Enums;
using Kingmaker.Items;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using Mod = Kingmaker.Enums.ModifierDescriptor;
using Unit = Kingmaker.EntitySystem.Entities.UnitEntityData;

namespace HeroesEquipmentExpansion;

internal sealed partial class ExpansionMechanics
{
    private const string RouteKey = "HeroesEquipmentMod.035.route.";
    private static readonly BlueprintGuid Pirate = BlueprintGuid.Parse("6fb9c16c5614537eb7c697fd7a46312e");
    private static readonly BlueprintGuid Kirin = BlueprintGuid.Parse("5ffcee527b595371adcc42df09b5981b");
    private static readonly BlueprintGuid Perfect = BlueprintGuid.Parse("ed5257c5600150888e57c55fc98c9a02");
    private static readonly BlueprintGuid Assassin = BlueprintGuid.Parse("de8b4c90bc205ee7b603e23da1ac6bba");
    private static readonly BlueprintGuid ShadowAxe = BlueprintGuid.Parse("8db148b598e6590dad7bf695a386956c");
    private static readonly BlueprintGuid BullAxe = BlueprintGuid.Parse("79e1cf1b10df51198b276513aec5768a");
    private static readonly BlueprintGuid EasyId = BlueprintGuid.Parse(GrantRecovery.Easy);
    private static readonly BlueprintGuid SliceId = BlueprintGuid.Parse(GrantRecovery.Slice);
    private static readonly BlueprintGuid MartialId = BlueprintGuid.Parse(GrantRecovery.Martial);
    private static readonly BlueprintGuid PoleId = BlueprintGuid.Parse(GrantRecovery.Pole);

    private sealed class Hand
    {
        internal ItemEntityWeapon weapon;
        internal EntityFact source;
        internal bool dex, useDex, nativeDexAttack, proficient, trained, ease, slice, gloves;
    }
    private sealed class Hands
    {
        internal Hand main, off;
        private Unit owner;
        internal void Watch(Unit unit)
        {
            bool needed = main?.dex == true || off?.dex == true;
            if (owner != null && (!needed || owner != unit))
            {
                owner.Stats.Strength.OnChanged -= Changed;
                owner.Stats.Dexterity.OnChanged -= Changed;
                owner = null;
            }
            if (!needed) return;
            if (owner == null)
            {
                owner = unit;
                owner.Stats.Strength.OnChanged += Changed;
                owner.Stats.Dexterity.OnChanged += Changed;
            }
            Changed(null,0);
        }

        // Only update whether replacing Strength would be beneficial. The route
        // recorded in the save never changes when a temporary buff expires.
        private void Changed(ModifiableValue _, int previous)
        {
            bool better = owner.Stats.Dexterity.Bonus > owner.Stats.Strength.Bonus;
            if (main != null) main.useDex = main.dex && better;
            if (off != null) off.useDex = off.dex && better;
        }
    }
    internal static void DropHands(Unit unit)
    {
        if (unit == null || !hands.TryGetValue(unit,out var pair)) return;
        pair.main = pair.off = null;
        pair.Watch(unit);
        hands.Remove(unit);
    }
    private static readonly ConditionalWeakTable<Unit,Hands> hands = new();

    internal static bool ChooseDex(int str, int dex) => dex / 2 > str / 2;
    internal static int PenaltyRefund(int penalty, int relief) => Math.Min(Math.Max(0, -penalty), relief);
    internal static int ExtraOffhand(int strengthBonus) => Math.Max(0, strengthBonus) / 2;

    private static bool Route(Unit u, string key, ItemEntity self)
    {
        var settings = Game.Instance.Player.SettingsList;
        if (settings.TryGetValue(key, out var stored) && stored is bool b) return b;
        int External(ModifiableValue stat)
        {
            int value = stat.ModifiedValue;
            foreach (var m in stat.GetDisplayModifiers())
            {
                if (self != null && (m.ItemSource == self || m.Source?.SourceItem == self))
                    value -= m.ModValue;
                else if (m.Source?.Blueprint is { } bp)
                    for (int i = 24; i < 28; i++)
                        if (bp.AssetGuid == Resonance.Tiers[i].guid) { value -= m.ModValue; break; }
            }
            return value;
        }
        bool result = ChooseDex(External(u.Stats.Strength), External(u.Stats.Dexterity));
        settings[key] = result;
        return result;
    }

    internal static void ForgetWeapon(ItemEntity item)
    {
        if (item?.Blueprint.AssetGuid == Pirate && item.HoldingSlot == null)
            Game.Instance?.Player?.SettingsList?.Remove(RouteKey + item.UniqueId);
    }

    private static bool IsBlade(ItemEntityWeapon w) => w != null && !w.IsShield && w.Blueprint.IsMelee &&
        !w.Blueprint.IsNatural && !w.Blueprint.IsUnarmed;

    internal static bool IsDualMelee(ItemEntityWeapon main, ItemEntityWeapon off) =>
        !ReferenceEquals(main, off) && IsBlade(main) && IsBlade(off);

    internal static void RefreshHands(Unit u)
    {
        if (u?.Body == null || Game.Instance?.Player?.SettingsList == null) return;
        var main = u.Body.PrimaryHand.MaybeWeapon;
        var off = u.Body.SecondaryHand.MaybeWeapon;
        var shadow = Has(u,24) ? Source(u,24) : null;
        var gloves = Gear(u,"gauntlets-of-giant-slayer") ? Origin(u,"gauntlets-of-giant-slayer") : null;
        var titan = Gear(u,"titans-gladius") ? Origin(u,"titans-gladius") : null;
        var pole = Gear(u,"titan-storm-fauchard") ? Origin(u,"titan-storm-fauchard") : null;
        string key = RouteKey + "ambush." + u.UniqueId;
        if (shadow == null) Game.Instance.Player.SettingsList.Remove(key);
        bool agile = shadow != null && Route(u,key,null);
        foreach (var set in u.Body.HandsEquipmentSets)
        {
            void Bind(ItemEntity item)
            {
                if (item?.Blueprint.AssetGuid == Pirate) Route(u,RouteKey + item.UniqueId,item);
            }
            Bind(set?.PrimaryHand?.MaybeItem); Bind(set?.SecondaryHand?.MaybeItem);
        }
        var training = u.Get<UnitPartWeaponTraining>();
        bool dual = IsDualMelee(main, off);
        Hand Build(ItemEntityWeapon w)
        {
            if (w == null) return null;
            var id = w.Blueprint.AssetGuid;
            bool fixedBlade = id == Kirin || id == Perfect || id == Assassin;
            bool scimitar = w.Blueprint.Category == WeaponCategory.Scimitar;
            bool ambush = shadow != null && (scimitar || id == ShadowAxe || id == BullAxe);
            bool pirate = id == Pirate;
            bool dex = scimitar && (pirate ? Route(u,RouteKey + w.UniqueId,w) : fixedBlade || ambush && agile);
            bool power = !dex && (pirate || ambush);
            var h = new Hand { weapon = w, dex = dex, gloves = gloves != null && dual, trained = training?.IsSuitableWeapon(w) == true,
                source = ambush ? shadow : gloves ?? titan ?? pole };
            if (!IsBlade(w) || !(fixedBlade || pirate || ambush || gloves != null || titan != null || pole != null)) return h;
            foreach (var f in u.Facts.List)
            {
                if (f == null || !f.IsActive || f.IsDisposed || f.Blueprint == null) continue;
                if ((fixedBlade || pirate) && f.SourceItem == w) h.source = f;
                var guid = f.Blueprint.AssetGuid;
                if ((guid == SliceId || guid == MartialId || guid == EasyId || guid == PoleId) &&
                    (f.SourceItem != null || f is Feature old && !old.Source.HasValue &&
                        Game.Instance.Player.SettingsList.ContainsKey("HeroesEquipmentMod.035.uncertain." + old.UniqueId))) continue;
                if (guid == SliceId && dual && w == off && (power || gloves != null || titan != null)) h.slice = true;
                if (guid == EasyId && dual && (ambush || gloves != null)) h.ease = true;
                if (guid == MartialId && ambush || guid == PoleId && pole != null && w.Blueprint.Category == WeaponCategory.Fauchard)
                    h.proficient = true;
                if (!dex) continue;
                foreach (var component in f.Components)
                {
                    if (component.SourceBlueprintComponent is WeaponTrainingAttackStatReplacement wr &&
                        wr.ReplacementStat == StatType.Dexterity && h.trained) h.nativeDexAttack = true;
                    if (component.SourceBlueprintComponent is AttackStatReplacement ar && ar.ReplacementStat == StatType.Dexterity &&
                        (ar.CheckWeaponTypes ? ar.WeaponTypes.HasReference(w.Blueprint.Type) :
                        w.Blueprint.Category.HasSubCategory(ar.SubCategory) || ar.SubCategory == WeaponSubCategory.Finessable &&
                        u.Get<UnitPartDamageGrace>()?.HasEntry(w.Blueprint.Category) == true)) h.nativeDexAttack = true;
                }
            }
            if (h.source == null && (fixedBlade || pirate)) foreach (var enchant in w.Enchantments)
                if (enchant != null && !enchant.IsDisposed) { h.source = enchant; break; }
            return h;
        }
        var pair = hands.GetOrCreateValue(u);
        pair.main = Build(main); pair.off = Build(off); pair.Watch(u);
    }

    private static Hand ReadHand(Unit u, ItemEntityWeapon w)
    {
        if (u?.Body == null || w == null || !hands.TryGetValue(u, out var pair)) return null;
        if (pair.main?.weapon == w && u.Body.PrimaryHand.MaybeWeapon == w) return pair.main;
        if (pair.off?.weapon == w && u.Body.SecondaryHand.MaybeWeapon == w) return pair.off;
        return null;
    }

    // Apply after native weapon conversions. Only replace Strength if Dexterity improves it.
    [HarmonyPatch(typeof(RuleCalculateWeaponStats), nameof(RuleCalculateWeaponStats.OnTrigger))]
    private static class HandDamage
    {
        private static void Prefix(RuleCalculateWeaponStats __instance)
        {
            var e = __instance;
            if (!Main.Enabled || ReadHand(e.Initiator,e.Weapon) is not { source: { IsDisposed: false } } h) return;
            int bonus = h.proficient ? 1 : 0;
            if (h.dex && e.DamageBonusStat == StatType.Dexterity && h.nativeDexAttack) bonus += 2;
            if (h.useDex && e.DamageBonusStat == StatType.Strength)
                e.OverrideDamageBonusStat(StatType.Dexterity);
            if (h.slice && e.DamageBonusStat == StatType.Strength) bonus += ExtraOffhand(e.Initiator.Stats.Strength.Bonus);
            if (bonus > 0) e.AddDamageModifier(bonus, h.source, Mod.UntypedStackable);
        }
    }

    [HarmonyPatch(typeof(RuleCalculateAttackBonusWithoutTarget), nameof(RuleCalculateAttackBonusWithoutTarget.OnTrigger))]
    private static class HandAttack
    {
        private static void Prefix(RuleCalculateAttackBonusWithoutTarget __instance)
        {
            var e = __instance;
            if (!Main.Enabled || ReadHand(e.Initiator,e.Weapon) is not { source: { IsDisposed: false } } h) return;
            if (h.useDex && e.AttackBonusStat == StatType.Strength)
                e.AttackBonusStat = StatType.Dexterity;
            int bonus = h.proficient ? 1 : 0;
            int relief = (h.ease ? 1 : 0) + (h.gloves ? 2 : 0);
            if (relief > 0)
                foreach (var mod in e.AllBonuses)
                    if (mod.Value < 0 && mod.Fact?.GetComponent<TwoWeaponFightingAttackPenalty>() != null)
                    { bonus += PenaltyRefund(mod.Value,relief); break; }
            if (bonus > 0) e.AddModifier(bonus,h.source,Mod.UntypedStackable);
        }
    }

    private static void RefreshTraining(EntityFact fact)
    {
        if (!Main.Enabled || fact is not Feature f || f.Owner?.Unit is not Unit u || !hands.TryGetValue(u,out _)) return;
        var id = f.Blueprint.AssetGuid;
        if (id == MartialId || id == SliceId || id == PoleId || id == EasyId ||
            f.GetComponent<AttackStatReplacement>() != null || f.GetComponent<WeaponTrainingAttackStatReplacement>() != null ||
            f.GetComponent<WeaponGroupAttackBonus>() != null || f.GetComponent<WeaponParametersAttackBonus>() != null)
            HeroesEquipmentMod.Driver.QueueHands(u);
    }

    [HarmonyPatch(typeof(EntityFact), nameof(EntityFact.Activate))]
    private static class GainTraining { private static void Postfix(EntityFact __instance) => RefreshTraining(__instance); }
    [HarmonyPatch(typeof(EntityFact), nameof(EntityFact.Deactivate))]
    private static class LoseTraining { private static void Postfix(EntityFact __instance) => RefreshTraining(__instance); }
}
