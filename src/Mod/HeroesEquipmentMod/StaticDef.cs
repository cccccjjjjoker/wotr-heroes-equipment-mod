using System.Collections.Generic;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;

namespace HeroesEquipmentMod;

internal sealed class StaticDef
{
    public string Feature;

    public string Buff;

    public string Enchant;

    public string Resource;

    public BlueprintGuid FeatureGuid;

    public BlueprintGuid EnchantGuid;

    public readonly List<BlueprintGuid> NativeEnchantGuids = new List<BlueprintGuid>();

    public readonly List<string> Abilities = new List<string>();

    public readonly List<string> AbilityModes = new List<string>();

    public readonly List<string> SpellGuids = new List<string>();

    public IEnumerable<string> PickAbilities(UnitEntityData unit)
    {
        return Abilities;
    }
}
