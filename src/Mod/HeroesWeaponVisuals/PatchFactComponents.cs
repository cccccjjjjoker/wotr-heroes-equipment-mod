using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker.EntitySystem;

namespace HeroesWeaponVisuals;

[HarmonyPatch]
internal static class PatchFactComponents
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.PropertyGetter(typeof(EntityFact), "ComponentsDictionary");
    }

    private static bool Prefix(EntityFact __instance, ref Dictionary<string, EntityFactComponent> __result)
    {
        List<EntityFactComponent> components = __instance.Components;
        Dictionary<string, EntityFactComponent> dictionary = new Dictionary<string, EntityFactComponent>(components.Count);
        for (int i = 0; i < components.Count; i++)
        {
            EntityFactComponent entityFactComponent = components[i];
            if (entityFactComponent == null)
            {
                continue;
            }
            string text = entityFactComponent.SourceBlueprintComponentName;
            if (text == null)
            {
                text = "$" + entityFactComponent.GetType().Name + "$" + Guid.NewGuid().ToString();
                entityFactComponent.SetSourceBlueprintComponentName(text);
                if (Bootstrap.Log != null && Bootstrap.NamelessComponents < 5)
                {
                    Bootstrap.NamelessComponents++;
                    Bootstrap.Log.Log("[visuals] fact component without a blueprint name repaired: " + __instance.Blueprint?.name + "/" + entityFactComponent.GetType().Name + " -> " + text);
                }
            }
            if (!dictionary.ContainsKey(text))
            {
                dictionary[text] = entityFactComponent;
            }
        }
        __result = dictionary;
        return false;
    }
}
