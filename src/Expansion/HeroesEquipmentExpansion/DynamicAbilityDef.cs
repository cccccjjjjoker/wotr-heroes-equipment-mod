using Kingmaker.Blueprints;

namespace HeroesEquipmentExpansion;

internal sealed class DynamicAbilityDef
{
    public string Guid;

    public BlueprintGuid ParsedGuid;

    public string Slug;

    public string ClMode = "dyn";

    public int ClValue;

    public int ClBonus;

    public string DcMode = "dyn";

    public int DcValue;

    public int DcBonus;

    public int SpellLevel = -1;
}
