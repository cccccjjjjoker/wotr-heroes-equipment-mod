using System;
using HarmonyLib;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.Blueprints.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.FactLogic;
using Kingmaker.UnitLogic.Mechanics;
using Kingmaker.UnitLogic.Parts;

namespace HeroesEquipmentMod;

internal static class SandroCloakBonuses
{
    [HarmonyPatch(typeof(BuffDescriptorImmunity), "IsImmune")]
    private static class PatchBuffImmunityUndeadArcana
    {
        private static void Postfix(BuffDescriptorImmunity __instance, MechanicsContext context, ref bool __result)
        {
            if (__result && __instance != null && context != null)
            {
                BlueprintUnitFact ignoreFeature = __instance.IgnoreFeature;
                if (ignoreFeature != null && !(ignoreFeature.AssetGuid != UndeadMindAffectionGuid) && HasCloak(context.MaybeCaster))
                {
                    __result = false;
                }
            }
        }
    }

    [HarmonyPatch(typeof(UnitPartSpellResistance), "CanApply", new Type[]
    {
        typeof(UnitPartSpellResistance.SpellImmunity),
        typeof(AbilityData),
        typeof(UnitEntityData),
        typeof(SpellDescriptor?),
        typeof(BlueprintAbility)
    })]
    private static class PatchSpellImmunityUndeadArcana
    {
        private static void Postfix(UnitPartSpellResistance.SpellImmunity immunity, UnitEntityData caster, ref bool __result)
        {
            if (__result && immunity != null && !(caster == null))
            {
                BlueprintUnitFact casterIgnoreImmunityFact = immunity.CasterIgnoreImmunityFact;
                if (casterIgnoreImmunityFact != null && !(casterIgnoreImmunityFact.AssetGuid != UndeadMindAffectionGuid) && HasCloak(caster))
                {
                    __result = false;
                }
            }
        }
    }

    private static readonly BlueprintGuid CloakFeatureGuid = BlueprintGuid.Parse("b5ad987e4050541191bfef8199c47af5");

    private static readonly BlueprintGuid UndeadMindAffectionGuid = BlueprintGuid.Parse("7853143d87baea1429bb409b023edb6b");

    private static BlueprintUnitFact _cloakFeature;

    private static bool HasCloak(UnitEntityData unit)
    {
        if (!Main.Enabled || unit == null)
        {
            return false;
        }
        BlueprintUnitFact blueprintUnitFact = _cloakFeature ?? (_cloakFeature = ResourcesLibrary.TryGetBlueprint<BlueprintUnitFact>(CloakFeatureGuid));
        if (blueprintUnitFact != null)
        {
            return unit.HasFact(blueprintUnitFact);
        }
        return false;
    }
}
