using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.Enums;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Parts;

namespace HeroesEquipmentMod
{
    /// <summary>
    /// Cloak of Sandro runtime hooks:
    /// Emulates native UndeadMindAffection (Undead Bloodline Arcana) via immunity bypass hooks
    /// without adding/removing the shared Ranks=1 UndeadMindAffection fact, so unequipping the
    /// cloak can never delete a Sorcerer/Dirge Bard's native bloodline feature.
    /// (Mind-Affecting DC, Necromancy DC, and global +4 Spell Penetration are on cloak-of-sandro_Feature_T1.)
    /// </summary>
    internal static class SandroCloakBonuses
    {
        private static readonly BlueprintGuid CloakFeatureGuid =
            BlueprintGuid.Parse("b5ad987e4050541191bfef8199c47af5"); // cloak-of-sandro_Feature_T1

        private static readonly BlueprintGuid UndeadMindAffectionGuid =
            BlueprintGuid.Parse("7853143d87baea1429bb409b023edb6b"); // CreatureAbilities/Immunities/UndeadMindAffection

        private static BlueprintUnitFact _cloakFeature;

        private static bool HasCloak(UnitEntityData unit)
        {
            if (!Main.Enabled || unit == null)
                return false;
            var feat = _cloakFeature ?? (_cloakFeature = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(CloakFeatureGuid));
            return feat != null && unit.HasFact(feat);
        }

        [HarmonyPatch(typeof(BuffDescriptorImmunity), "IsImmune")]
        private static class PatchBuffImmunityUndeadArcana
        {
            private static void Postfix(BuffDescriptorImmunity __instance, MechanicsContext context, ref bool __result)
            {
                if (!__result || __instance == null || context == null)
                    return;
                var ignore = __instance.IgnoreFeature;
                if (ignore == null || ignore.AssetGuid != UndeadMindAffectionGuid)
                    return;
                if (HasCloak(context.MaybeCaster))
                    __result = false;
            }
        }

        [HarmonyPatch(
            typeof(UnitPartSpellResistance),
            "CanApply",
            new[]
            {
                typeof(UnitPartSpellResistance.SpellImmunity),
                typeof(AbilityData),
                typeof(UnitEntityData),
                typeof(SpellDescriptor?),
                typeof(BlueprintAbility),
            })]
        private static class PatchSpellImmunityUndeadArcana
        {
            private static void Postfix(
                UnitPartSpellResistance.SpellImmunity immunity,
                UnitEntityData caster,
                ref bool __result)
            {
                if (!__result || immunity == null || caster == null)
                    return;
                var ignore = immunity.CasterIgnoreImmunityFact;
                if (ignore == null || ignore.AssetGuid != UndeadMindAffectionGuid)
                    return;
                if (HasCloak(caster))
                    __result = false;
            }
        }
    }
}
