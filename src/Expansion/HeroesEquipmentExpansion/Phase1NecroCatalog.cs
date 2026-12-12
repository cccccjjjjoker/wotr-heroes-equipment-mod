using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentExpansion;

internal static class Phase1NecroCatalog
{
    public static readonly BlueprintGuid Lich2 = BlueprintGuid.Parse("e03425714a9357ecb40a10fbae467132");

    public static readonly BlueprintGuid Lich4 = BlueprintGuid.Parse("99540a78675a548bbffa58f87f93c24a");

    public static readonly BlueprintGuid Lich6 = BlueprintGuid.Parse("353a15fa8f4b5c6783bf8d90e3729973");

    public static readonly BlueprintGuid UndeadKing2 = BlueprintGuid.Parse("7481182d395a517bb8dcc1ec2a94172c");

    public static readonly BlueprintGuid UndeadKing3 = BlueprintGuid.Parse("f7b68fca8f705503893af89361d1a619");

    public static readonly BlueprintGuid UndeadKing4 = BlueprintGuid.Parse("2732b39fdc035b8cbb1b965b78123cb2");

    public static readonly BlueprintGuid Cursed2 = BlueprintGuid.Parse("af8a0e39dd1a528e80aa9333406f781c");

    public static readonly BlueprintGuid Cursed3 = BlueprintGuid.Parse("a528bdee5ca6568eacde2ef67694f86f");

    public static readonly HashSet<BlueprintGuid> LichBaseItems = new HashSet<BlueprintGuid>
    {
        BlueprintGuid.Parse("855720d1b83156918e3f560ed940e69e"),
        BlueprintGuid.Parse("6d07a81f1aad57b9baddff682dcd28d7"),
        BlueprintGuid.Parse("3f64cfa872265d9a806793ed9bd15c74"),
        BlueprintGuid.Parse("9b7ba629a7f65b4b82198d2c0cd4d3fa"),
        BlueprintGuid.Parse("49c4d02f305955b28de3cfe59a648074"),
        BlueprintGuid.Parse("ebef14596fff50999ff9fcc6213dedd4")
    };

    public static readonly HashSet<BlueprintGuid> UndeadKingBaseItems = new HashSet<BlueprintGuid>
    {
        BlueprintGuid.Parse("8a8c8694ba605b51931099a16db665a8"),
        BlueprintGuid.Parse("9abd495d54575d2da423ec39613f0770"),
        BlueprintGuid.Parse("ca27cdd3e01552f8b9a56b7f520c88d3"),
        BlueprintGuid.Parse("fcef928f79ce5346a78146590dcbf6b0"),
        BlueprintGuid.Parse("683e61db85a658369cad795c2029727a")
    };

    public static readonly HashSet<BlueprintGuid> CursedArmorBaseItems = new HashSet<BlueprintGuid>
    {
        BlueprintGuid.Parse("1c783155b67a531f845a165b1b19c41d"),
        BlueprintGuid.Parse("d9c2788a8fc4594b80571a63934fb3e4"),
        BlueprintGuid.Parse("ec15818295fe5149b8826824e39d30b3")
    };

    public static readonly HashSet<BlueprintGuid> NecroWeaponItems = new HashSet<BlueprintGuid>
    {
        BlueprintGuid.Parse("9963b70ce3a057a7b8d147e3f2c2ca50"),
        BlueprintGuid.Parse("d96dc5f42ebe5d2b9e76c07ed544fc13"),
        BlueprintGuid.Parse("498aa40e17195aa2bdf2877df9589ff4"),
        BlueprintGuid.Parse("0bcefa933f20511bb4173284cc28aa2a"),
        BlueprintGuid.Parse("65df8a5df9015c2cbaa122e92f899eab")
    };

    public static readonly BlueprintGuid SkullRingGuid = BlueprintGuid.Parse("683e61db85a658369cad795c2029727a");

    public static readonly BlueprintGuid CloakOfDarknessGuid = BlueprintGuid.Parse("2b9ab85e5dbe536b922befde72cffbde");
}
