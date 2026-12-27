using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Book = Kingmaker.UnitLogic.Spellbook;

namespace HeroesEquipmentMod;

internal static class SacredArms
{
    internal static readonly BlueprintGuid Feature = BlueprintGuid.Parse("5c7d4b48dadf5cd780c4d820f26b7e37");
    internal static readonly BlueprintGuid Glaive = BlueprintGuid.Parse("4240f204c828578ebf51546a3404c4f0");

    // AbilityData.CalcSpellSource uses IsArcane in this game build. Exclude extracts.
    internal static bool Divine(Book book) => book?.Blueprint is { IsArcane: false, IsAlchemist: false };

    private static IEnumerable<BlueprintGuid> Weapons(UnitEntityData u)
    {
        if (u.Body.PrimaryHand.MaybeWeapon is { } main) yield return main.Blueprint.AssetGuid;
        if (u.Body.SecondaryHand.MaybeWeapon is { } off) yield return off.Blueprint.AssetGuid;
    }

    private static bool Sacred(BlueprintGuid id) => id == Glaive || Resonance.Restricted(id);
    internal static bool FullAttackBonus(UnitEntityData u) =>
        Weapons(u).Any(id => id == Glaive || Resonance.Restricted(id) && Resonance.Divine(u));

    internal static void Sync(UnitEntityData u)
    {
        var settings = Game.Instance.Player.SettingsList;
        foreach (var book in u.Descriptor.Spellbooks)
        {
            if (!Divine(book)) continue;
            // Keep only GUIDs we actually added. Independent known and temporary
            // spells at the same level remain owned by their original source.
            string key = "HeroesEquipmentMod.037.spells." + u.UniqueId + "." + book.Blueprint.AssetGuid;
            var owned = new HashSet<string>();
            if (settings.TryGetValue(key, out var raw) && raw is string saved)
                foreach (string id in saved.Split(',')) if (id.Length == 32) owned.Add(id);
            var desired = new Dictionary<string,int>();
            foreach (var id in Weapons(u))
                if (Resonance.Spells.TryGetValue(Sacred(id) ? "melee" : id.ToString(), out var spells))
                    foreach (var spell in spells)
                        if (spell.Value <= book.MaxSpellLevel) desired[spell.Key] = spell.Value;
            foreach (string id in owned.ToArray())
            {
                var bp = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(BlueprintGuid.Parse(id));
                if (bp == null) continue;
                var known = book.GetKnownSpells(bp).FirstOrDefault(x => x.IsTemporary);
                if (known != null && desired.TryGetValue(id, out int level) && known.SpellLevel == level) continue;
                if (known != null) book.RemoveTemporarySpell(known);
                owned.Remove(id);
            }
            foreach (var spell in desired)
            {
                var bp = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(BlueprintGuid.Parse(spell.Key));
                if (bp == null || book.IsKnown(bp)) continue;
                if (book.AddKnownTemporary(spell.Value, bp)?.IsTemporary == true) owned.Add(spell.Key);
            }
            if (owned.Count == 0) settings.Remove(key);
            else settings[key] = string.Join(",", owned);
        }
    }
}
