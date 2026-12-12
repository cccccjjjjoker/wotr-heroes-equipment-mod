using System;
using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentExpansion;

internal sealed class SetDef
{
    public string Id;

    public string Name;

    public int WeaponPoolCap = 1;

    public bool RequireBaseMember = true;

    public readonly HashSet<BlueprintGuid> MemberItemGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<BlueprintGuid> ExtraMemberGuids = new HashSet<BlueprintGuid>();

    public readonly HashSet<string> MemberSlugs = new HashSet<string>(StringComparer.Ordinal);

    public readonly HashSet<BlueprintGuid> WeaponPoolGuids = new HashSet<BlueprintGuid>();

    public readonly List<SetTierDef> Tiers = new List<SetTierDef>();
}
