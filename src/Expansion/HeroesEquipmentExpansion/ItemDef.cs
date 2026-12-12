using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentExpansion;

internal sealed class ItemDef
{
    public string Slug;

    public string Name;

    public string Guid;

    public BlueprintGuid ItemGuid;

    public string Cn;

    public string En;

    public string Shop;

    public string Kind;

    public string Slot;

    public string IconFile;

    public int Cost;

    public int Stock = 1;

    public BlueprintGuid FeatureGuid;

    public BlueprintGuid EnchantGuid;

    public BlueprintGuid ArmorComponentGuid;

    public readonly List<string> SetTags = new List<string>();

    public readonly List<BlueprintGuid> AbilityGuids = new List<BlueprintGuid>();

    public readonly List<BlueprintGuid> AbilityResourceGuids = new List<BlueprintGuid>();

    public bool HasTag(string tag)
    {
        return SetTags.Contains(tag);
    }
}
