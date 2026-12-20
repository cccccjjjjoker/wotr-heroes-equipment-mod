using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentMod;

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
    public BlueprintGuid FeatureGuid;
    public BlueprintGuid EnchantGuid;
    public BlueprintGuid ArmorComponentGuid;
    public readonly List<BlueprintGuid> AbilityGuids = new();
    public readonly List<BlueprintGuid> AbilityResourceGuids = new();

    public string Material;

    public string IconFile;

    public int Cost;

    public int Stock = 1;

    public readonly List<TierDef> Tiers = new List<TierDef>();

    public StaticDef Static;

    public ResonanceDef Resonance;

    public readonly List<ResonanceDef> Resonances = new List<ResonanceDef>();

    public DisjunctionDef Disjunction;

    public readonly HashSet<BlueprintGuid> TierEnchantGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> ManagedNativeEnchantGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> ResonanceEnchantGuids = new HashSet<BlueprintGuid>();

    public readonly List<string> SetTags = new List<string>();

    public string WeaponBranch;

    public bool IsStatic
    {
        get
        {
            if (Tiers.Count == 0)
            {
                return Static != null;
            }
            return false;
        }
    }

    public bool HasTag(string tag)
    {
        return SetTags.Contains(tag);
    }
}
