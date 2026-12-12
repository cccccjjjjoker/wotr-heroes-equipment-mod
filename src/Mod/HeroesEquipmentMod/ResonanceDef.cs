using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentMod;

internal sealed class ResonanceDef
{
    public string Kind = "skipped";

    public string Path;

    public string NativeGuid;

    public string Native;

    public string Reason;

    public string Feature;

    public string Enchant;

    public int RagePlus;

    public BlueprintGuid NativeBlueprintGuid;

    public BlueprintGuid FeatureGuid;

    public BlueprintGuid EnchantGuid;

    public readonly List<BlueprintGuid> NativeEnchantGuids = new List<BlueprintGuid>();

    public readonly List<BucketDef> Buckets = new List<BucketDef>();
}
