using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Buffs;
using Kingmaker.Utility;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Buffs.Blueprints;

namespace HeroesEquipmentMod;

internal static class PartyBenefits
{
    private static readonly List<(BlueprintGuid[] source, BlueprintGuid effect)> pairs = new();
    private static readonly HashSet<UnitEntityData> previous = new();
    private static readonly HashSet<UnitEntityData> current = new();

    internal static void Load(Dictionary<string, string> grants)
    {
        previous.Clear();
        pairs.Clear();
        foreach (var group in grants.GroupBy(p => p.Value))
            pairs.Add((group.Select(p => BlueprintGuid.Parse(p.Key)).ToArray(), BlueprintGuid.Parse(group.Key)));
    }

    internal static void SyncPartyWide()
    {
        var player = Game.Instance?.Player;
        if (player?.PartyAndPets == null) return;
        current.Clear();
        foreach (var u in player.PartyAndPets)
            if (u?.Descriptor != null && !u.State.IsDead) current.Add(u);

        // Include reserve members on reconciliation so saved effects cannot outlive the party.
        previous.UnionWith(current);
        if (player.AllCharacters != null) previous.UnionWith(player.AllCharacters);
        foreach (var unit in previous)
            if (unit?.Descriptor != null) HeroesEquipmentExpansion.ExpansionMechanics.SyncCompanion(unit, current.Contains(unit));

        foreach (var (source, effect) in pairs)
        {
            var bp = Resonance.FactType(effect) as BlueprintBuff;
            if (bp == null) continue;
            UnitEntityData caster = null;
            foreach (var u in current)
            {
                foreach (var id in source)
                    if (Resonance.Live(u, id)) { caster = u; break; }
                if (caster != null) break;
            }
            foreach (var u in previous)
            {
                if (u?.Descriptor == null) continue;
                var old = u.Buffs.GetBuff(bp);
                if (caster == null || !current.Contains(u)) old?.Remove();
                else if (old == null) u.Descriptor.AddBuff(bp, caster, null);
            }
        }
        previous.Clear();
        previous.UnionWith(current);
    }
}
