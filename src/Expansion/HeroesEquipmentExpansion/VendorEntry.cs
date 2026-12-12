using Kingmaker.Blueprints;

namespace HeroesEquipmentExpansion;

internal sealed class VendorEntry
{
    public string Table;

    public string Item;

    public BlueprintGuid ItemGuid;

    public string Name;

    public int Count = 1;

    public int Cost;
}
