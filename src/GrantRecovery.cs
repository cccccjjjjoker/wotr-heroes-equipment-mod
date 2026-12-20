using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.FactLogic;

namespace HeroesEquipmentMod;

// Empty AddFacts components keep the old save keys readable. The replacement
// AddProficiencies and AddMechanicsFeature components have independent lifetimes.
internal static class GrantRecovery
{
    internal const string Martial = "203992ef5b35c864390b4e4a1e200629";
    internal const string Easy = "0ad7c2825c8504642b571265757d7037";
    internal const string Slice = "8a6a1920019c45d40b4561f05dcb3240";
    internal const string Pole = "b3f41cd91571ba54e8c3b0c5da4a7071";
    private static readonly Dictionary<string, string[]> Legacy = new()
    {
        ["$AddFacts$af65ac8c-2818-511e-be24-df70fbe79a26"] = new[]{"477082997a2458caa344011e1480c495", Martial, Easy},
        ["$AddFacts$91e6c3ae-255d-5a11-a01b-79b4203bfade"] = new[]{"0fa6c55f8e0f5f9fabb1e95eed0885f4", Slice, Easy},
        ["$AddFacts$bd4bd2cd-7da9-54e2-b7a4-b08525225897"] = new[]{"a862b7da7f575bd6be31afab5906fb7b", Slice},
        ["$AddFacts$cb530641-9b83-5b1d-9cd2-115532d21536"] = new[]{"9b89a1f4cc4d53cc9322e554f177341d", Pole}
    };
    // These original item features are intentionally shared. Leave the last owner
    // responsible for removal when two active parents reference the same child.
    private static readonly Dictionary<string,(string parent,string child)> Shared = new()
    {
        ["$AddFacts$16021b3c-b639-58e4-b1e9-d66c809a803a"] = ("477082997a2458caa344011e1480c495","f61182592cf63ba46a99f56899a19afe"),
        ["$AddFacts$84ddc2e8-213f-5aa0-b206-ecfa2812c1e7"] = ("ea92eb82275550559121498efdc52739","f93deb8fb11e06743b6941626cd6f2e0"),
        ["$AddFacts$eeb32b92-2547-5f3a-9069-8c52ef87976e"] = ("39f4819e3cac5d4bb00efc28fdb25a82","f93deb8fb11e06743b6941626cd6f2e0"),
        ["$AddFacts$d935f3e0-e1fa-59e9-9207-e073c4939cd3"] = ("ee04a044cc9b54d9bf68823d7d29bd9d","f93deb8fb11e06743b6941626cd6f2e0")
    };
    private static readonly System.Reflection.MethodInfo Current = AccessTools.PropertyGetter(
        typeof(EntityFactComponentDelegate<UnitEntityData,AddFactsData>), "Runtime");
    private static readonly System.Reflection.MethodInfo Update = AccessTools.Method(typeof(AddFacts), "UpdateFacts");

    // Both native paths can call RemoveFact. Intercept before either touches AppliedFacts.
    [HarmonyPatch(typeof(AddFacts), "UpdateFacts")]
    private static class BeforeUpdate
    {
        private static bool Prefix(AddFacts __instance)
        {
            Trace(__instance, "before");
            return Migrate(__instance);
        }
#if DEBUG
        private static void Postfix(AddFacts __instance) => Trace(__instance,"after");
#endif
    }

    [System.Diagnostics.Conditional("DEBUG")]
    private static void Trace(AddFacts grant, string stage)
    {
        if (!Legacy.ContainsKey(grant.name ?? "") && !grant.Facts.Any(bp => bp != null &&
            bp.AssetGuid.ToString() is Martial or Easy or Pole or Slice)) return;
        var runtime = (EntityFactComponent)Current.Invoke(grant,null);
        var children = runtime.TryGetData<AddFactsData>(out var data)
            ? string.Join(",",data.AppliedFacts.OfType<Feature>().Select(f =>
                $"{f.UniqueId}/{f.Blueprint.AssetGuid} source={f.Source} rank={f.Rank} active={f.Active} disposed={f.IsDisposed}"))
            : "-";
        Main.ModEntry.Logger.Log($"Grant {stage} {runtime.Fact.UniqueId} {grant.name} children={children} {Environment.StackTrace}");
    }

    [HarmonyPatch(typeof(AddFacts), "Clear")]
    private static class BeforeClear
    {
        private static bool Prefix(AddFacts __instance)
        {
            Trace(__instance,"clear");
            if (__instance.name == null || !Shared.TryGetValue(__instance.name,out var expected)) return Migrate(__instance);
            try
            {
                var runtime = (EntityFactComponent)Current.Invoke(__instance,null);
                var parent = runtime.Fact;
                if (parent?.Blueprint?.AssetGuid.ToString() == expected.parent && parent.Owner is UnitEntityData owner &&
                    runtime.TryGetData<AddFactsData>(out var data))
                    data.AppliedFacts.RemoveAll(child => child?.Blueprint?.AssetGuid.ToString() == expected.child &&
                        (child is Feature f && f.Source.HasValue || OtherParent(owner,parent,child)));
                return true;
            }
            catch (Exception ex) { Main.ModEntry.Logger.Warning("Preserving shared grant: " + ex); return false; }
        }
    }

    private static bool OtherParent(UnitEntityData owner, EntityFact parent, UnitFact child) =>
        owner.Facts.List.Any(other => other != parent && other.IsActive && !other.IsDisposed &&
            other.Components.Any(c => c.TryGetData<AddFactsData>(out var a) && a.AppliedFacts.Contains(child)));


    private static bool Migrate(AddFacts grant)
    {
        if (grant.name == null || !Legacy.TryGetValue(grant.name, out var ids)) return true;
        try
        {
            var runtime = (EntityFactComponent)Current.Invoke(grant, null);
            var parent = runtime.Fact;
            if (parent?.Blueprint?.AssetGuid.ToString() != ids[0]) return true;
            if (!runtime.TryGetData<AddFactsData>(out var data)) return true;
            foreach (var child in data.AppliedFacts.ToArray())
            {
                data.AppliedFacts.Remove(child);
                if (child == null || child.IsDisposed || !child.IsAttached) continue;
                // Lack of a Source alone is not proof. Native class grants often have no source.
                bool exclusive = child is Feature f && f.Rank == 1 && f.Source == null &&
                    child.SourceItem == null && ReferenceEquals(child.SourceFact, parent) &&
                    ids.Skip(1).Contains(child.Blueprint.AssetGuid.ToString()) &&
                    parent.Owner is UnitEntityData owner && child.Owner.Unit == owner &&
                    !OtherParent(owner,parent,child);
                if (exclusive) child.Owner.Unit.RemoveFact(child);
                else if (child is Feature old && old.Source == null && child.SourceItem == null &&
                    parent.Owner is UnitEntityData unit && !OtherParent(unit,parent,child))
                    Game.Instance.Player.SettingsList["HeroesEquipmentMod.035.uncertain." + child.UniqueId] = true;
                Main.ModEntry.Logger.Log($"Legacy grant {parent.UniqueId}/{child.UniqueId} {child.Blueprint.AssetGuid}: " +
                    (exclusive ? "removed exclusive child" : "detached only, shared or unproven origin"));
            }
            return true;
        }
        catch (Exception ex)
        {
            Main.ModEntry.Logger.Warning("Preserving legacy grant: " + ex);
            return false;
        }
    }

    private static bool FromClass(Feature f) => f.SourceClass != null || f.SourceProgression != null;
    private static bool Valid(UnitFact f) => f != null && f.IsActive && f.IsAttached && !f.IsDisposed;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player,object> checkedPlayers = new();

    internal static void Check(Player player)
    {
        if (checkedPlayers.TryGetValue(player,out _)) return;
        checkedPlayers.Add(player,new object());
        foreach (var unit in player.AllCharacters.ToArray())
        {
            if (unit?.Descriptor == null || !unit.IsPlayerFaction) continue;
            try { CheckUnit(unit); }
            catch (Exception ex) { Main.ModEntry.Logger.Warning("Proficiency check: " + ex); }
        }
    }

    private static void CheckUnit(UnitEntityData unit)
    {
        var features = unit.Facts.List.OfType<Feature>().Where(Valid).ToArray();
        var roots = new HashSet<UnitFact>(features.Where(FromClass));
        // Include nested class grants, e.g. a prestige class granting PaladinProficiencies.
        var pending = new Queue<UnitFact>(roots);
        while (pending.Count > 0)
        {
            var parent = pending.Dequeue();
            foreach (var pair in parent.SelectComponentsWithRuntime<AddFacts>())
            {
                var grant = pair.Component;
                if (grant.Disabled || grant.DoNotRestoreMissingFacts || grant.HasDifficultyRequirements || grant.name != null && Legacy.ContainsKey(grant.name)) continue;
                var applied = pair.GetData<AddFactsData>().AppliedFacts;
                foreach (var f in applied)
                    if (Valid(f) && f is Feature && roots.Add(f)) pending.Enqueue(f);
                foreach (var bp in grant.Facts)
                {
                    if (bp == null || bp.AssetGuid.ToString() != Martial ||
                        applied.Any(f => Valid(f) && f.Blueprint == bp)) continue;
                    // Only retry the native class component when its other children are intact.
                    if (applied.Any(f => Valid(f) && !grant.Facts.Any(other => other == f.Blueprint))) continue;
                    if (grant.Facts.Any(other => other != bp && !applied.Any(f => Valid(f) && f.Blueprint == other))) continue;
                    using (pair.RequestEventContext()) Update.Invoke(grant, new object[]{true});
                    var restored = applied.FirstOrDefault(f => Valid(f) && f.Blueprint == bp);
                    Main.ModEntry.Logger.Log($"Class proficiency {unit.UniqueId}/{parent.UniqueId}: {restored?.UniqueId ?? "not restored"}");
                }
            }
        }
    }
}
