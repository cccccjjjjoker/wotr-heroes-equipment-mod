using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentExpansion;

internal sealed class NecroWildcardConfig
{
    public readonly HashSet<BlueprintGuid> ExpansionWildcardGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> V1WildcardGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> V1NecroWeaponGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> V1NecroStaffGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> V1NecroSwordGuids = new HashSet<BlueprintGuid>();

    public BlueprintGuid Lich2 = Phase1NecroCatalog.Lich2;

    public BlueprintGuid Lich4 = Phase1NecroCatalog.Lich4;

    public BlueprintGuid Lich6 = Phase1NecroCatalog.Lich6;

    public BlueprintGuid UndeadKing2 = Phase1NecroCatalog.UndeadKing2;

    public BlueprintGuid UndeadKing3 = Phase1NecroCatalog.UndeadKing3;

    public BlueprintGuid UndeadKing4 = Phase1NecroCatalog.UndeadKing4;

    public BlueprintGuid Cursed2 = Phase1NecroCatalog.Cursed2;

    public BlueprintGuid Cursed3 = Phase1NecroCatalog.Cursed3;

    public readonly HashSet<BlueprintGuid> LichBaseItems = new HashSet<BlueprintGuid>(Phase1NecroCatalog.LichBaseItems);

    public readonly HashSet<BlueprintGuid> UndeadKingBaseItems = new HashSet<BlueprintGuid>(Phase1NecroCatalog.UndeadKingBaseItems);

    public readonly HashSet<BlueprintGuid> CursedArmorBaseItems = new HashSet<BlueprintGuid>(Phase1NecroCatalog.CursedArmorBaseItems);
}
