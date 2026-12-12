using Kingmaker.Blueprints;

namespace HeroesEquipmentMod;

internal sealed class DynamicAbilityDef
{
    public string Guid;

    public BlueprintGuid ParsedGuid;

    public string Slug;

    public int Stage;

    public string Native;

    public string ClMode;

    public int ClValue;

    public int ClBonus;

    public string DcMode;

    public int DcValue;

    public int DcBonus;

    public int SpellLevel = -1;
}
