using System.Collections.Generic;
using Kingmaker.Blueprints;

namespace HeroesEquipmentMod;

// Separate the cleanup domain from EquipmentIndex's gear masks.
internal sealed class GrantCatalog
{
    internal readonly HashSet<BlueprintGuid> Direct = new();
    internal readonly List<ResonanceDef> Active = new();
    internal readonly Dictionary<BlueprintGuid, ResonanceDef> ByAbility = new();
    internal readonly Dictionary<ResonanceDef, ItemDef> Items = new();

    internal readonly HashSet<BlueprintGuid> Native = new();
    internal readonly Dictionary<BlueprintGuid, ItemDef> Disjunctions = new();
    internal readonly Dictionary<BlueprintGuid, int> ToggleSets = new();

    internal void Load(ModData data)
    {
        Direct.Clear();
        Native.Clear();
        Disjunctions.Clear();
        ToggleSets.Clear();
        ToggleSets.Add(BlueprintGuid.Parse("6b68cd04982f59c3acb2f0f2fa8509e3"), 0); // GraveChain
        ToggleSets.Add(BlueprintGuid.Parse("4644109bfcda5153a40fb44f51d721c7"), 8); // DivineChain
        ToggleSets.Add(BlueprintGuid.Parse("87561d0584fc5618b3afa2781067ba4c"), 2); // ArcaneChain
        ToggleSets.Add(BlueprintGuid.Parse("bf9b6b4450ae58e0ab991969b2bb4990"), 6); // HolyFlame

        Active.Clear();
        ByAbility.Clear();
        Items.Clear();
        PathCharges.Groups.Clear();
        Direct.UnionWith(Resonance.BaseFacts);
        foreach (var t in Resonance.Tiers) Direct.Add(t.guid);
        Direct.Add(SacredArms.Feature);
        Direct.Add(data.Sets.CommanderEnduringT1);
        Direct.Add(data.Sets.CommanderEnduringT2);
        Direct.Add(data.Ashan.CommanderEnduringT1);
        Direct.Add(data.Ashan.CommanderEnduringT2);
        foreach (var item in data.Items)
        {
            if (item.Disjunction != null)
            {
                Direct.Add(item.Disjunction.FactGuid);
                Disjunctions.Add(item.Disjunction.FactGuid, item);
            }
            foreach (var rule in item.Resonances)
            {
                if (rule.Kind == "passive") Native.Add(rule.NativeBlueprintGuid);
                if (rule.Kind == "rage_plus") Direct.Add(rule.FeatureGuid);
                if (rule.Kind != "active" && rule.Kind != "path_resource") continue;
                foreach (var b in rule.Buckets)
                {
                    Direct.Add(b.FeatureGuid);
                    if (rule.Kind != "active") continue;
                    b.AbilityGuid = BlueprintGuid.Parse(b.Ability);
                    b.ResourceGuid = BlueprintGuid.Parse(b.Resource);
                    ByAbility.Add(b.AbilityGuid, rule);
                    PathCharges.Groups.Add(b.ResourceGuid, rule);
                }
                if (rule.Kind != "active") continue;
                Active.Add(rule);
                Items.Add(rule, item);
            }
        }
        Direct.Remove(BlueprintGuid.Empty);
    }
}
