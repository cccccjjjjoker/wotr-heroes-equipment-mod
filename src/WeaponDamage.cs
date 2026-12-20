using Main = HeroesEquipmentMod.Main;
using ItemDef = HeroesEquipmentMod.ItemDef;
using System.Collections.Generic;
using HarmonyLib;
using Kingmaker;
using Kingmaker.EntitySystem;
using Kingmaker.Enums.Damage;
using Kingmaker.Items;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UI.Common;
using Kingmaker.Utility.UnitDescription;
using Energy = Kingmaker.Enums.Damage.DamageEnergyType;
using Form = Kingmaker.Enums.Damage.PhysicalDamageForm;

namespace HeroesEquipmentExpansion;

internal sealed partial class ExpansionMechanics
{
    internal static void AddWeaponDamage(RuleCalculateWeaponStats evt)
    {
        var weapon = evt.Weapon;
        if (weapon == null || _data == null || !_data.ItemsByGuid.TryGetValue(weapon.Blueprint.AssetGuid, out var item))
            return;

        int level = 0;
        if (item.Slug == "titans-gladius")
        {
            var unit = evt.IsDefaultUnit
                ? weapon.Wielder?.Unit ?? Game.Instance.SelectionCharacter?.CurrentSelectedCharacter
                : evt.Initiator;
            level = unit?.Descriptor.Progression.CharacterLevel ?? 0;
        }

        // Slot 0 is the base weapon hit. Additional rows stay in the same damage
        // bundle without inheriting the base weapon's critical multiplier.
        var damage = evt.DamageDescription;
        int first = damage.Count;
        AppendWeaponDamage(damage, item.Slug, level);
        if (damage.Count == first) return;
        var source = WeaponSource(weapon, item);
        for (int i = first; i < damage.Count; i++) damage[i].SourceFact = source;
    }

    private static EntityFact WeaponSource(ItemEntityWeapon weapon, ItemDef item)
    {
        foreach (var enchant in weapon.Enchantments)
            if (enchant.Blueprint.AssetGuid == item.EnchantGuid) return enchant;
        return null;
    }

    [HarmonyPatch(typeof(UIUtilityItem), nameof(UIUtilityItem.MechanicDamageToUI))]
    private static class TitanDamageDisplay
    {
        private static void Postfix(ItemEntityWeapon weaponEntity, List<UnitDescription.UIDamageInfo> __result)
        {
            if (!Main.Enabled || weaponEntity == null || _data == null ||
                !_data.ItemsByGuid.TryGetValue(weaponEntity.Blueprint.AssetGuid, out var item) ||
                item.Slug != "titans-gladius") return;
            FoldTitanBonus(__result, WeaponSource(weaponEntity, item));
        }
    }

    // Both tooltips and the character sheet format a separate flat row as "0+N".
    // Only replace the UI reference. The combat row must retain its own DR bypass and critical rules.
    internal static void FoldTitanBonus(List<UnitDescription.UIDamageInfo> rows, EntityFact source)
    {
        if (source == null || rows == null || rows.Count < 2) return;
        var primary = rows[0].Damage;
        if (primary.TypeDescription.Type != DamageType.Physical || primary.TypeDescription.Physical.Form != Form.Slashing)
            return;
        for (int i = 1; i < rows.Count; i++)
        {
            var flat = rows[i].Damage;
            if (flat.SourceFact != source || flat.TypeDescription.Type != DamageType.Physical ||
                flat.TypeDescription.Physical.Form != Form.Slashing || !flat.IgnoreReduction ||
                flat.ModifiedDiceFormula != DiceFormula.Zero || flat.Bonus <= 0) continue;

            var display = primary.TypeDescription.GetDamageDescriptor(primary.ModifiedDiceFormula);
            display.SourceFact = primary.SourceFact;
            foreach (var modifier in primary.Modifiers) display.AddModifier(modifier);
            display.Bonus = primary.Bonus + flat.Bonus;
            rows[0].Damage = display;
            rows.RemoveAt(i);
            return;
        }
    }

    internal static void AppendWeaponDamage(List<DamageDescription> damage, string slug, int level)
    {
        void EnergyDice(int rolls, Energy type, bool pierce = false) => damage.Add(new DamageDescription
        {
            Dice = new DiceFormula(rolls, DiceType.D6),
            TypeDescription = { Type = DamageType.Energy, Energy = type },
            IgnoreReduction = pierce,
            IgnoreImmunities = pierce
        });

        void PhysicalDice(int rolls, Form form, bool pierce = false, bool precision = false, int bonus = 0) =>
            damage.Add(new DamageDescription
            {
                Dice = rolls == 0 ? DiceFormula.Zero : new DiceFormula(rolls, DiceType.D6),
                Bonus = bonus,
                TypeDescription = { Type = DamageType.Physical, Physical = { Form = form }, Common = { Precision = precision } },
                IgnoreReduction = pierce
            });

        switch (slug)
        {
            case "shroomwood-bow": EnergyDice(3, Energy.Acid, true); break;
            case "emerald-yumi-bow": PhysicalDice(2, Form.Piercing, true); break;
            case "marksman-crossbow": PhysicalDice(1, Form.Piercing, precision: true); break;
            case "pirate-crossbow": PhysicalDice(2, Form.Piercing, precision: true); break;
            case "moonblade":
                damage.Add(new DamageDescription
                {
                    Dice = new DiceFormula(2, DiceType.D6),
                    TypeDescription = { Type = DamageType.Force }
                });
                break;
            case "armageddons-blade": EnergyDice(2, Energy.Fire, true); break;
            case "titan-storm-fauchard": EnergyDice(2, Energy.Electricity, true); break;
            case "titans-gladius":
                EnergyDice(3, Energy.Electricity, true);
                if (level >= 2) PhysicalDice(0, Form.Slashing, true, bonus: level / 2);
                break;
            case "axe-of-mountain-lords": PhysicalDice(2, Form.Bludgeoning, true); break;
            case "blackshard-dead-knight": EnergyDice(3, Energy.Unholy); break;
            case "sword-of-judgement": EnergyDice(2, Energy.Holy); break;
            case "minotaurs-axe": PhysicalDice(4, Form.Slashing, true); break;
            case "crimson-scythe": PhysicalDice(3, Form.Slashing); break;
        }
    }
}
